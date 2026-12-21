using System.Diagnostics;
using ServiceZygote.Communication;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Runtime;

namespace ServiceZygote.Lifecycle;

public sealed class PluginLifecycleManager
{
    private readonly IPluginRuntimeRegistry _runtimes;
    private readonly ServiceRegistry _services;
    private readonly EventBus _events;
    private readonly string _dataRoot;
    private readonly Action<string, string>? _log;
    private readonly Dictionary<string, ActivePlugin> _active = new(StringComparer.Ordinal);
    private readonly List<PluginStatus> _statuses = [];

    public PluginLifecycleManager(IPluginRuntimeRegistry runtimes, ServiceRegistry services, EventBus events, string dataRoot, Action<string, string>? log = null)
    {
        _log = log;
        _runtimes = runtimes;
        _services = services;
        _events = events;
        _dataRoot = dataRoot;
    }

    public async Task<PluginStatus> StartPluginAsync(PluginDescriptor descriptor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var id = descriptor.Manifest.Id;
        if (!_runtimes.TryResolve(descriptor.Manifest.RuntimeType, out var adapter) || adapter is null)
        {
            return Record(descriptor, PluginState.RuntimeUnavailable, $"没有可用的运行时适配器：{descriptor.Manifest.RuntimeType}");
        }

        IRuntimePluginHandle? handle = null;
        PluginContext? context = null;
        var currentStage = LifecycleStage.Load;
        var stopwatch = Stopwatch.StartNew();
        try
        {
            handle = await adapter.LoadAsync(descriptor, cancellationToken).ConfigureAwait(false);
            currentStage = LifecycleStage.Initialize;
            context = new PluginContext(descriptor, _services, _events, _dataRoot, _log);
            await handle.InitializeAsync(context, cancellationToken).ConfigureAwait(false);
            currentStage = LifecycleStage.Start;
            await handle.StartAsync(cancellationToken).ConfigureAwait(false);
            _active[id] = new ActivePlugin(descriptor, handle, context);
            stopwatch.Stop();
            return Record(descriptor, PluginState.Running, null, stopwatch.Elapsed.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (context is not null)
            {
                context.BeginShutdown();
            }
            if (handle is not null)
            {
                try { await handle.StopAsync(CancellationToken.None).ConfigureAwait(false); } catch { /* 清理失败不覆盖原始错误 */ }
                try { await handle.DisposeAsync().ConfigureAwait(false); } catch { /* 清理失败不覆盖原始错误 */ }
            }
            _services.UnregisterByProvider(id);
            var failedState = currentStage switch
            {
                LifecycleStage.Load => PluginState.LoadFailed,
                LifecycleStage.Initialize => PluginState.InitializeFailed,
                _ => PluginState.StartFailed,
            };
            return Record(descriptor, failedState, ex.Message, stopwatch.Elapsed.TotalMilliseconds);
        }
    }

    public async Task StopPluginAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        if (!_active.Remove(pluginId, out var active))
        {
            return;
        }

        active.Context.BeginShutdown();
        try
        {
            await active.Handle.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await active.Handle.DisposeAsync().ConfigureAwait(false);
            _services.UnregisterByProvider(pluginId);
            Record(active.Descriptor, PluginState.Stopped, null);
        }
    }

    public IReadOnlyList<PluginStatus> Snapshot() => _statuses.ToArray();

    private PluginStatus Record(PluginDescriptor descriptor, PluginState state, string? error, double activationMs = 0)
    {
        var status = new PluginStatus(descriptor, state, error, activationMs);
        var existing = _statuses.FindIndex(s => string.Equals(s.Descriptor.Manifest.Id, descriptor.Manifest.Id, StringComparison.Ordinal));
        if (existing >= 0)
        {
            _statuses[existing] = status;
        }
        else
        {
            _statuses.Add(status);
        }
        return status;
    }

    private sealed record ActivePlugin(PluginDescriptor Descriptor, IRuntimePluginHandle Handle, PluginContext Context);

    private enum LifecycleStage
    {
        Load,
        Initialize,
        Start,
    }
}
