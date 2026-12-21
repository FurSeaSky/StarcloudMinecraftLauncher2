using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Runtime;

namespace ServiceZygote.Runtime;

public sealed class RuntimeRegistry : IPluginRuntimeRegistry
{
    private readonly Dictionary<PluginRuntimeType, IPluginRuntimeAdapter> _adapters = [];

    public IReadOnlyList<IPluginRuntimeAdapter> Adapters => _adapters.Values.ToArray();

    public void Register(IPluginRuntimeAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        _adapters[adapter.RuntimeType] = adapter;
    }

    public bool TryResolve(PluginRuntimeType runtimeType, out IPluginRuntimeAdapter? adapter) =>
        _adapters.TryGetValue(runtimeType, out adapter);
}

public sealed class DelegateRuntimeAdapter(
    PluginRuntimeType runtimeType,
    Func<PluginDescriptor, CancellationToken, Task<IPlugin>> factory) : IPluginRuntimeAdapter
{
    public PluginRuntimeType RuntimeType { get; } = runtimeType;

    public async Task<IRuntimePluginHandle> LoadAsync(PluginDescriptor descriptor, CancellationToken cancellationToken = default)
    {
        var plugin = await factory(descriptor, cancellationToken).ConfigureAwait(false);
        return new InProcessRuntimePluginHandle(descriptor, plugin);
    }
}

public sealed class InProcessRuntimePluginHandle(
    PluginDescriptor descriptor,
    IPlugin plugin,
    System.Runtime.Loader.AssemblyLoadContext? loadContext = null) : IRuntimePluginHandle
{
    public PluginDescriptor Descriptor { get; } = descriptor;

    public Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken = default) =>
        plugin.InitializeAsync(context, cancellationToken);

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        plugin.StartAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken = default) =>
        plugin.StopAsync(cancellationToken);

    public ValueTask DisposeAsync()
    {
        if (loadContext is not null)
        {
            loadContext.Unload();
        }
        return ValueTask.CompletedTask;
    }
}
