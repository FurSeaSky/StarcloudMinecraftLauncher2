using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Plugin.Abstractions.Runtime;

public interface IPluginRuntimeAdapter
{
    PluginRuntimeType RuntimeType { get; }
    Task<IRuntimePluginHandle> LoadAsync(PluginDescriptor descriptor, CancellationToken cancellationToken = default);
}

public interface IRuntimePluginHandle : IAsyncDisposable
{
    PluginDescriptor Descriptor { get; }
    Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken = default);
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}

public interface IPluginRuntimeRegistry
{
    void Register(IPluginRuntimeAdapter adapter);
    bool TryResolve(PluginRuntimeType runtimeType, out IPluginRuntimeAdapter? adapter);
    IReadOnlyList<IPluginRuntimeAdapter> Adapters { get; }
}

public interface IExternalRuntimeHost : IAsyncDisposable
{
    PluginRuntimeType RuntimeType { get; }
    bool IsRunning { get; }
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task SendAsync(IpcMessage message, CancellationToken cancellationToken = default);
    IAsyncEnumerable<IpcMessage> ReadAllAsync(CancellationToken cancellationToken = default);
}
