using System.Text.Json;
using Starcloud.Frontend.Abstractions.Contracts;
using Starcloud.Frontend.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.UI.FrontendPlugin;
using Starcloud.Plugin.UI.Ipc;

namespace Starcloud.Frontend.Tests;

public sealed class UiHostSupervisorTests
{
    [Fact]
    public async Task Supervisor_restarts_host_after_crash_until_limit()
    {
        var factory = new FakeProcessFactory();
        var supervisor = new UiHostSupervisor(
            new UiHostLaunchOptions { ExecutablePath = "fake-ui-host", MaxRestarts = 2, RestartDelay = TimeSpan.Zero },
            new FrontendIpcBridge("starcloud.ui", new StubCaller()),
            "/tmp/data",
            factory,
            (_, _) => Task.CompletedTask);

        await supervisor.StartAsync();
        Assert.True(supervisor.IsRunning);
        Assert.Single(factory.Processes);

        factory.Processes[0].Crash(139);
        await WaitUntil(() => factory.Processes.Count == 2 && supervisor.IsRunning);
        Assert.Equal(1, supervisor.RestartCount);

        factory.Processes[1].Crash(139);
        await WaitUntil(() => factory.Processes.Count == 3 && supervisor.IsRunning);
        Assert.Equal(2, supervisor.RestartCount);

        factory.Processes[2].Crash(1);
        await WaitUntil(() => !supervisor.IsRunning);
        Assert.Equal(3, factory.Processes.Count);
        Assert.Equal(3, supervisor.Exits.Count);
        Assert.Equal(1, supervisor.Exits[^1].ExitCode);

        await supervisor.DisposeAsync();
    }

    [Fact]
    public async Task Supervisor_forwards_host_request_through_bridge()
    {
        var caller = new StubCaller();
        var factory = new FakeProcessFactory();
        var bridge = new FrontendIpcBridge("starcloud.ui", caller);
        await using var supervisor = new UiHostSupervisor(
            new UiHostLaunchOptions { ExecutablePath = "fake-ui-host", RestartDelay = TimeSpan.Zero },
            bridge, "/tmp/data", factory, (_, _) => Task.CompletedTask);

        await supervisor.StartAsync();
        var process = factory.Processes[0];
        var request = new FrontendMessage(FrontendIpcProtocol.MessageRequest, "1", "ui-host", "starcloud.ui", "c-42",
            FrontendPayloads.ToElement(new FrontendRequest("starcloud.core", "launch", null, TimeSpan.FromSeconds(5))));
        await WriteFrameAsync(process.FromHost, request);

        var responseFrame = await ReadFrameAsync(process.ToHost);
        Assert.Equal("response", responseFrame.Type);
        Assert.Equal("c-42", responseFrame.CorrelationId);
        Assert.Equal("starcloud.core", caller.Last?.Contract);
        Assert.Equal("launch", caller.Last?.Operation);
        Assert.True(responseFrame.Payload?.GetProperty("Success").GetBoolean());
    }

    [Fact]
    public async Task Supervisor_stop_terminates_host()
    {
        var factory = new FakeProcessFactory();
        var supervisor = new UiHostSupervisor(
            new UiHostLaunchOptions { ExecutablePath = "fake-ui-host", RestartDelay = TimeSpan.Zero },
            new FrontendIpcBridge("starcloud.ui", new StubCaller()), "/tmp/data", factory, (_, _) => Task.CompletedTask);
        await supervisor.StartAsync();
        await supervisor.StopAsync();
        Assert.False(supervisor.IsRunning);
        Assert.True(factory.Processes[0].HasExited);
        Assert.Equal(0, supervisor.RestartCount);
        await supervisor.DisposeAsync();
    }

    [Fact]
    public async Task Plugin_start_registers_supervisor_and_uses_factory()
    {
        var factory = new FakeProcessFactory();
        var plugin = new UiHostPlugin(new UiHostLaunchOptions { ExecutablePath = "fake-ui-host", RestartDelay = TimeSpan.Zero }, factory, (_, _) => Task.CompletedTask);
        var services = new FakeServices();
        var hub = new FakeHub();
        services.Register<ICommunicationHub>(hub);
        var context = new FakeContext(services);
        await plugin.InitializeAsync(context);
        await plugin.StartAsync();
        Assert.True(plugin.Supervisor!.IsRunning);
        Assert.Single(factory.Processes);
        var supervisor = plugin.Supervisor!;
        await plugin.StopAsync();
        Assert.False(supervisor.IsRunning);
    }

    private static async Task WriteFrameAsync(Stream stream, FrontendMessage message)
    {
        var channel = new StreamFrontendChannel(stream, ownsStream: false);
        await channel.SendAsync(message);
    }

    private static async Task<FrontendMessage> ReadFrameAsync(Stream stream)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await using var enumerator = new StreamFrontendChannel(stream, ownsStream: false).ReadAllAsync(cts.Token).GetAsyncEnumerator(cts.Token);
        Assert.True(await enumerator.MoveNextAsync());
        return enumerator.Current;
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("条件未在预期时间内满足");
            }
            await Task.Delay(10);
        }
    }

    private sealed class StubCaller : IServiceCaller
    {
        public ServiceCallRequest? Last { get; private set; }

        public Task<ServiceCallResponse> CallAsync(ServiceCallRequest request, CancellationToken cancellationToken = default)
        {
            Last = request;
            return Task.FromResult(new ServiceCallResponse(true, FrontendPayloads.ToElement(new { ok = true }), null));
        }
    }

    private sealed class FakeProcessFactory : IUiHostProcessFactory
    {
        public List<FakeProcess> Processes { get; } = [];

        public IUiHostProcess Start(UiHostLaunchOptions options, string dataRoot)
        {
            var process = new FakeProcess();
            Processes.Add(process);
            return process;
        }
    }

    private sealed class FakeProcess : IUiHostProcess
    {
        private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly BlockingBufferStream _toHost = new();
        private readonly BlockingBufferStream _fromHost = new();

        public int Id => 1;
        public bool HasExited { get; private set; }
        public int ExitCode { get; private set; }
        public Stream StandardOutput => _fromHost;
        public Stream StandardInput => _toHost;
        public BlockingBufferStream ToHost => _toHost;
        public BlockingBufferStream FromHost => _fromHost;

        public void Crash(int exitCode)
        {
            ExitCode = exitCode;
            HasExited = true;
            _exit.TrySetResult();
        }

        public Task WaitForExitAsync(CancellationToken cancellationToken = default) =>
            _exit.Task.WaitAsync(cancellationToken);

        public Task KillAsync()
        {
            Crash(137);
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>In-memory duplex buffer that parks reads until data arrives (like a pipe).</summary>
    private sealed class BlockingBufferStream : Stream
    {
        private readonly Queue<byte> _buffer = new();
        private readonly SemaphoreSlim _available = new(0);
        private readonly object _gate = new();

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override void Write(byte[] buffer, int offset, int count) => WriteAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                foreach (var b in buffer.Span)
                {
                    _buffer.Enqueue(b);
                }
            }
            _available.Release(buffer.Length);
            return ValueTask.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (buffer.Length == 0) return 0;
            await _available.WaitAsync(cancellationToken);
            lock (_gate)
            {
                var n = 0;
                while (n < buffer.Length && _buffer.Count > 0)
                {
                    buffer.Span[n++] = _buffer.Dequeue();
                }
                return n;
            }
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    private sealed class FakeServices : Starcloud.Plugin.Abstractions.Lifecycle.IServiceRegistry
    {
        private readonly List<Starcloud.Plugin.Abstractions.Lifecycle.ServiceRegistration> _items = [];

        public void Register<TContract>(TContract instance, int priority = 0) where TContract : class =>
            _items.Add(new(typeof(TContract), "test", priority, instance));

        public void Register(Type contract, object instance, string providerId, int priority = 0) =>
            _items.Add(new(contract, providerId, priority, instance));

        public bool TryGet<TContract>(out TContract? instance) where TContract : class
        {
            instance = _items.LastOrDefault(i => i.Contract == typeof(TContract))?.Instance as TContract;
            return instance is not null;
        }

        public TContract Get<TContract>() where TContract : class => TryGet<TContract>(out var value) ? value! : throw new InvalidOperationException();

        public IReadOnlyList<TContract> GetAll<TContract>() where TContract : class =>
            _items.Where(i => i.Contract == typeof(TContract)).Select(i => (TContract)i.Instance).ToArray();

        public IReadOnlyList<Starcloud.Plugin.Abstractions.Lifecycle.ServiceRegistration> Snapshot => _items;
    }

    private sealed class FakeHub : ICommunicationHub
    {
        public IServiceCallDispatcher Dispatcher => throw new NotSupportedException();
        public IReadOnlyList<RegisteredServiceOperation> Operations => [];
        public void RegisterOperation(RegisteredServiceOperation operation) { }
        public void UnregisterByPlugin(string pluginId) { }
        public Task<ServiceCallResponse> CallAsync(ServiceCallRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ServiceCallResponse(true, null, null));
    }

    private sealed class FakeContext : Starcloud.Plugin.Abstractions.Lifecycle.IPluginContext
    {
        public FakeContext(Starcloud.Plugin.Abstractions.Lifecycle.IServiceRegistry services) => Services = services;
        public Starcloud.Plugin.Abstractions.Manifest.PluginManifest Manifest { get; } = new()
        {
            Id = "starcloud.ui", Name = "Starcloud UI", Version = "0.4.0",
            RuntimeType = Starcloud.Plugin.Abstractions.Manifest.PluginRuntimeType.Frontend, RuntimeEntry = "",
        };
        public Starcloud.Plugin.Abstractions.Lifecycle.IServiceRegistry Services { get; }
        public Starcloud.Plugin.Abstractions.Lifecycle.IEventBus Events { get; } = new FakeEvents();
        public Starcloud.Plugin.Abstractions.Lifecycle.IPluginLogger Log { get; } = new FakeLogger();
        public Starcloud.Plugin.Abstractions.Lifecycle.IPluginPaths Paths { get; } = new FakePaths();
        public IReadOnlyCollection<string> Permissions => ["launcher:events"];
    }

    private sealed class FakeEvents : Starcloud.Plugin.Abstractions.Lifecycle.IEventBus
    {
        public void Publish<TEvent>(TEvent payload) where TEvent : notnull { }
        public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull => new NoopDisposable();
        public int SubscriberCount<TEvent>() where TEvent : notnull => 0;
        private sealed class NoopDisposable : IDisposable { public void Dispose() { } }
    }

    private sealed class FakeLogger : Starcloud.Plugin.Abstractions.Lifecycle.IPluginLogger
    {
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? exception = null) { }
    }

    private sealed class FakePaths : Starcloud.Plugin.Abstractions.Lifecycle.IPluginPaths
    {
        public string Data => "/tmp/ui-plugin-data";
        public string Cache => "/tmp/ui-plugin-cache";
    }
}
