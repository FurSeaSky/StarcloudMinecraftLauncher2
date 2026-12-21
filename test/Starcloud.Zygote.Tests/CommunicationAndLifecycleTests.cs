using System.Text.Json;
using ServiceZygote.Communication;
using ServiceZygote.Lifecycle;
using ServiceZygote.Runtime;
using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Runtime;

namespace Starcloud.Zygote.Tests;

public interface IGreeting
{
    string Hello();
}

public sealed class Greeting : IGreeting
{
    public string Hello() => "hi";
}

public sealed class RecordingPlugin : IPlugin
{
    public List<string> Events { get; } = [];
    public IPluginContext? Context { get; private set; }
    public Exception? ThrowOnInitialize { get; set; }
    public Exception? ThrowOnStart { get; set; }

    public Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken = default)
    {
        Context = context;
        Events.Add("init");
        if (ThrowOnInitialize is not null)
        {
            throw ThrowOnInitialize;
        }
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        Events.Add("start");
        if (ThrowOnStart is not null)
        {
            throw ThrowOnStart;
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        Events.Add("stop");
        return Task.CompletedTask;
    }
}

public sealed class ServiceRegistryTests
{
    [Fact]
    public void RegistersRetrievesAndRemovesByProvider()
    {
        var registry = new ServiceRegistry();
        registry.Register(typeof(IGreeting), new Greeting(), "p1");
        Assert.True(registry.TryGet<IGreeting>(out var got));
        Assert.IsType<Greeting>(got);
        registry.UnregisterByProvider("p1");
        Assert.False(registry.TryGet<IGreeting>(out _));
    }

    [Fact]
    public void RejectsNonInterfaceContract()
    {
        var registry = new ServiceRegistry();
        Assert.Throws<InvalidOperationException>(() => registry.Register(typeof(Greeting), new Greeting(), "p1"));
    }

    [Fact]
    public void GetAllOrdersByPriorityDescending()
    {
        var registry = new ServiceRegistry();
        registry.Register(typeof(IGreeting), new Greeting(), "low", priority: 1);
        registry.Register(typeof(IGreeting), new Greeting(), "high", priority: 5);
        var all = registry.GetAll<IGreeting>();
        Assert.Equal(2, all.Count);
        Assert.Equal(2, registry.Snapshot.Count);
        Assert.Contains(registry.Snapshot, r => r.ProviderId == "high" && r.Priority == 5);
        Assert.Contains(registry.Snapshot, r => r.ProviderId == "low" && r.Priority == 1);
    }
}

public sealed class EventBusTests
{
    public sealed record Ping(int Value);

    [Fact]
    public void PublishesToSubscribersAndCounts()
    {
        var bus = new EventBus();
        var seen = new List<int>();
        using var sub = bus.Subscribe<Ping>(p => seen.Add(p.Value));
        Assert.Equal(1, bus.SubscriberCount<Ping>());
        bus.Publish(new Ping(7));
        Assert.Equal([7], seen);
    }

    [Fact]
    public void UnsubscribeStopsDeliveryAndIsolatesErrors()
    {
        var bus = new EventBus();
        var seen = new List<int>();
        var sub = bus.Subscribe<Ping>(_ => throw new InvalidOperationException("boom"));
        using var ok = bus.Subscribe<Ping>(p => seen.Add(p.Value));
        bus.Publish(new Ping(1));
        sub.Dispose();
        Assert.Equal(0, bus.SubscriberCount<Ping>() - 1);
        bus.Publish(new Ping(2));
        Assert.Equal([1, 2], seen);
    }
}

public sealed class InMemoryRuntimeAdapterTests
{
    private static PluginDescriptor Descriptor(string id) => new(
        new PluginManifest { Id = id, Name = id, Version = "1.0.0", RuntimeType = PluginRuntimeType.DotNet, RuntimeEntry = id + ".dll" },
        "/plugins/" + id,
        "/plugins/" + id + "/" + id + ".dll");

    [Fact]
    public void RegisterAndResolveRuntimeAdapters()
    {
        var registry = new RuntimeRegistry();
        var adapter = new DelegateRuntimeAdapter(PluginRuntimeType.DotNet, (_, _) => Task.FromResult<IPlugin>(new RecordingPlugin()));
        registry.Register(adapter);
        Assert.True(registry.TryResolve(PluginRuntimeType.DotNet, out var resolved));
        Assert.Same(adapter, resolved);
        Assert.False(registry.TryResolve(PluginRuntimeType.Python, out _));
        Assert.Single(registry.Adapters);
    }

    [Fact]
    public async Task LifecycleRunsLoadInitializeStartStopInOrder()
    {
        var plugin = new RecordingPlugin();
        var registry = new RuntimeRegistry();
        registry.Register(new DelegateRuntimeAdapter(PluginRuntimeType.DotNet, (_, _) => Task.FromResult<IPlugin>(plugin)));
        var manager = new PluginLifecycleManager(registry, new ServiceRegistry(), new EventBus(), Path.Combine(Path.GetTempPath(), "starcloud-zygote-tests", Guid.NewGuid().ToString("N")));
        var descriptor = Descriptor("p1");
        var status = await manager.StartPluginAsync(descriptor);
        Assert.Equal(PluginState.Running, status.State);
        Assert.Null(status.Error);
        Assert.Equal(["init", "start"], plugin.Events);
        Assert.NotNull(plugin.Context);
        Assert.Equal("p1", plugin.Context!.Manifest.Id);
        await manager.StopPluginAsync("p1");
        Assert.Equal(["init", "start", "stop"], plugin.Events);
        Assert.Equal(PluginState.Stopped, manager.Snapshot().Single().State);
    }

    [Fact]
    public async Task MissingRuntimeMapsToRuntimeUnavailable()
    {
        var manager = new PluginLifecycleManager(new RuntimeRegistry(), new ServiceRegistry(), new EventBus(), Path.Combine(Path.GetTempPath(), "starcloud-zygote-tests", Guid.NewGuid().ToString("N")));
        var status = await manager.StartPluginAsync(Descriptor("p1"));
        Assert.Equal(PluginState.RuntimeUnavailable, status.State);
        Assert.NotNull(status.Error);
    }

    [Fact]
    public async Task InitializeFailureMapsToInitializeFailedAndRemovesServices()
    {
        var plugin = new RecordingPlugin { ThrowOnInitialize = new InvalidOperationException("init-boom") };
        var registry = new RuntimeRegistry();
        registry.Register(new DelegateRuntimeAdapter(PluginRuntimeType.DotNet, (_, _) => Task.FromResult<IPlugin>(plugin)));
        var services = new ServiceRegistry();
        var manager = new PluginLifecycleManager(registry, services, new EventBus(), Path.Combine(Path.GetTempPath(), "starcloud-zygote-tests", Guid.NewGuid().ToString("N")));
        var status = await manager.StartPluginAsync(Descriptor("p1"));
        Assert.Equal(PluginState.InitializeFailed, status.State);
        Assert.Contains("init-boom", status.Error!);
        Assert.Empty(services.Snapshot);
    }

    [Fact]
    public async Task StartFailureMapsToStartFailed()
    {
        var plugin = new RecordingPlugin { ThrowOnStart = new InvalidOperationException("start-boom") };
        var registry = new RuntimeRegistry();
        registry.Register(new DelegateRuntimeAdapter(PluginRuntimeType.DotNet, (_, _) => Task.FromResult<IPlugin>(plugin)));
        var manager = new PluginLifecycleManager(registry, new ServiceRegistry(), new EventBus(), Path.Combine(Path.GetTempPath(), "starcloud-zygote-tests", Guid.NewGuid().ToString("N")));
        var status = await manager.StartPluginAsync(Descriptor("p1"));
        Assert.Equal(PluginState.StartFailed, status.State);
        Assert.Contains("start-boom", status.Error!);
    }

    [Fact]
    public void IpcCodecRoundTripsAndRejectsOversizedOrBadProtocol()
    {
        var codec = new JsonIpcMessageCodec(IpcLimits.Default);
        var msg = new IpcMessage("status", "1", "zygote", "ui", "c1", JsonSerializer.SerializeToElement(new { ok = true }));
        var bytes = codec.Encode(msg);
        var decoded = codec.Decode(bytes);
        Assert.Equal(msg.Type, decoded.Type);
        Assert.Equal(msg.Source, decoded.Source);
        Assert.Equal("c1", decoded.CorrelationId);
        Assert.Equal("1", decoded.ProtocolVersion);

        var wrongVersion = msg with { ProtocolVersion = "99" };
        Assert.Throws<InvalidOperationException>(() => codec.Decode(codec.Encode(wrongVersion)));

        var tiny = new JsonIpcMessageCodec(new IpcLimits(MaxMessageBytes: 16));
        Assert.Throws<InvalidOperationException>(() => tiny.Decode(bytes));
    }

    [Fact]
    public async Task CommunicationHubDispatchesServiceCallWithTimeoutAndUnknownOperation()
    {
        var hub = new CommunicationHub();
        var calls = 0;
        hub.RegisterOperation(new RegisteredServiceOperation("p1", "IGreeting", "Hello", (payload, ct) =>
        {
            calls++;
            return Task.FromResult<JsonElement?>(JsonSerializer.SerializeToElement("hi"));
        }));
        var ok = await hub.CallAsync(new ServiceCallRequest("IGreeting", "Hello", "caller", null, TimeSpan.FromSeconds(1)));
        Assert.True(ok.Success);
        Assert.Equal("\"hi\"", ok.Result!.Value.GetRawText());
        Assert.Equal(1, calls);

        var missing = await hub.CallAsync(new ServiceCallRequest("IGreeting", "Nope", "caller", null, TimeSpan.FromSeconds(1)));
        Assert.False(missing.Success);
        Assert.NotNull(missing.Error);

        hub.RegisterOperation(new RegisteredServiceOperation("p2", "Slow", "Op", async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return null;
        }));
        var timedOut = await hub.CallAsync(new ServiceCallRequest("Slow", "Op", "caller", null, TimeSpan.FromMilliseconds(20)));
        Assert.False(timedOut.Success);
        Assert.Equal("timeout", timedOut.ErrorCode);

        hub.RegisterOperation(new RegisteredServiceOperation("p2", "Boom", "Op", (_, _) => throw new InvalidOperationException("kaboom")));
        var failed = await hub.CallAsync(new ServiceCallRequest("Boom", "Op", "caller", null, TimeSpan.FromSeconds(1)));
        Assert.False(failed.Success);
        Assert.Contains("kaboom", failed.Error!);
    }
}
