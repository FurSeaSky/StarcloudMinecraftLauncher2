using ServiceZygote.Bootstrap;
using ServiceZygote.Runtime;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Runtime;

namespace Starcloud.Zygote.Tests;

public sealed class ZygoteHostTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starcloud-zygote-host-tests", Guid.NewGuid().ToString("N"));

    public ZygoteHostTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private void WritePlugin(string dir, string json)
    {
        var path = Path.Combine(_root, "plugins", dir);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "plugin.json"), json);
    }

    [Fact]
    public async Task InitializesValidatesResolvesAndStartsInDependencyOrder()
    {
        WritePlugin("core", """
        { "id": "core", "name": "Core", "version": "1.0.0", "runtime": { "type": "dotnet", "entry": "core" } }
        """);
        WritePlugin("app", """
        { "id": "app", "name": "App", "version": "1.0.0", "runtime": { "type": "dotnet", "entry": "app" },
          "dependencies": { "required": [ { "id": "core", "versionRange": "^1.0.0" } ] } }
        """);
        WritePlugin("broken", """{ "id": "Bad Id", "name": "", "version": "x", "runtime": { "type": "dotnet", "entry": "" } }""");
        WritePlugin("badjson", "{ nope");

        var events = new List<string>();
        var runtimes = new RuntimeRegistry();
        runtimes.Register(new ScriptedAdapter(PluginRuntimeType.DotNet, id => new PluginStub(id, events)));
        var options = new ZygoteOptions
        {
            PluginDirectories = [Path.Combine(_root, "plugins")],
            DataRoot = Path.Combine(_root, "data"),
            RuntimeRegistry = runtimes,
        };

        var host = new ZygoteHost(options);
        var result = await host.StartAsync();

        Assert.Equal(["core", "app"], result.Plan.Order.Select(p => p.Manifest.Id));
        Assert.Equal(2, result.InvalidPlugins.Count);
        Assert.Contains(result.InvalidPlugins, i => i.State == PluginState.ManifestInvalid);
        Assert.Equal("init:core", events[0]);
        Assert.Equal("start:core", events[1]);
        Assert.Equal("init:app", events[2]);
        Assert.Equal("start:app", events[3]);
        Assert.Contains("激活顺序（2）：", result.Report);
        Assert.Equal(PluginState.Running, host.Snapshot().Last().State);

        await host.StopAllAsync();
        Assert.Equal("stop:app", events[4]);
        Assert.Equal("stop:core", events[5]);
    }

    [Fact]
    public async Task StartSkipsPluginsWithUnmetDependenciesAndReportsThem()
    {
        WritePlugin("needs-missing", """
        { "id": "needs-missing", "name": "Needs", "version": "1.0.0", "runtime": { "type": "dotnet", "entry": "x" },
          "dependencies": { "required": [ { "id": "missing", "versionRange": "*" } ] } }
        """);
        var events = new List<string>();
        var runtimes = new RuntimeRegistry();
        runtimes.Register(new ScriptedAdapter(PluginRuntimeType.DotNet, id => new PluginStub(id, events)));
        var host = new ZygoteHost(new ZygoteOptions
        {
            PluginDirectories = [Path.Combine(_root, "plugins")],
            DataRoot = Path.Combine(_root, "data"),
            RuntimeRegistry = runtimes,
        });

        var result = await host.StartAsync();
        Assert.Empty(result.Plan.Order);
        Assert.Contains(result.Plan.Blocked, b => b.PluginId == "needs-missing" && b.State == PluginState.DependencyMissing);
        Assert.Empty(events);
    }

    private sealed class ScriptedAdapter(PluginRuntimeType runtimeType, Func<string, IPlugin> factory) : IPluginRuntimeAdapter
    {
        public PluginRuntimeType RuntimeType { get; } = runtimeType;

        public Task<IRuntimePluginHandle> LoadAsync(PluginDescriptor descriptor, CancellationToken cancellationToken = default) =>
            Task.FromResult<IRuntimePluginHandle>(new InProcessRuntimePluginHandle(descriptor, factory(descriptor.Manifest.Id)));
    }

    private sealed class PluginStub(string id, List<string> events) : PluginBase
    {
        public override Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken = default)
        {
            events.Add("init:" + id);
            return base.InitializeAsync(context, cancellationToken);
        }

        public override Task StartAsync(CancellationToken cancellationToken = default)
        {
            events.Add("start:" + id);
            return Task.CompletedTask;
        }

        public override Task StopAsync(CancellationToken cancellationToken = default)
        {
            events.Add("stop:" + id);
            return Task.CompletedTask;
        }
    }
}
