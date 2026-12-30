using Starcloud.Plugin.Abstractions.Lifecycle;

namespace Starcloud.Plugin.BasePlugin;

public abstract class BasePlugin : IPlugin
{
    private IPluginContext? _context;

    public PluginRuntimeState State { get; private set; } = PluginRuntimeState.Created;

    protected IPluginContext Context =>
        _context ?? throw new InvalidOperationException("插件尚未初始化。");

    protected IPluginLogger Logger => Context.Log;

    public async Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (State != PluginRuntimeState.Created)
        {
            throw new InvalidOperationException($"插件 {context.Manifest.Id} 当前状态为 {State}，不能重复初始化。");
        }

        _context = context;
        Logger.Debug("开始初始化插件。");
        try
        {
            await OnInitializeAsync(context, cancellationToken).ConfigureAwait(false);
            State = PluginRuntimeState.Initialized;
            Logger.Info("插件初始化完成。");
        }
        catch (Exception ex)
        {
            State = PluginRuntimeState.Faulted;
            Logger.Error("插件初始化失败。", ex);
            throw;
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (State != PluginRuntimeState.Initialized)
        {
            throw new InvalidOperationException($"插件 {Context.Manifest.Id} 当前状态为 {State}，不能启动。");
        }

        Logger.Debug("开始启动插件。");
        try
        {
            await OnStartAsync(cancellationToken).ConfigureAwait(false);
            State = PluginRuntimeState.Started;
            Logger.Info("插件启动完成。");
        }
        catch (Exception ex)
        {
            State = PluginRuntimeState.Faulted;
            Logger.Error("插件启动失败。", ex);
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (State == PluginRuntimeState.Stopped)
        {
            return;
        }

        if (_context is null)
        {
            throw new InvalidOperationException("插件尚未初始化，无法停止。");
        }

        Logger.Debug("开始停止插件。");
        State = PluginRuntimeState.Stopping;
        try
        {
            await OnStopAsync(cancellationToken).ConfigureAwait(false);
            State = PluginRuntimeState.Stopped;
            Logger.Info("插件已停止。");
        }
        catch (Exception ex)
        {
            State = PluginRuntimeState.Faulted;
            Logger.Error("插件停止失败。", ex);
            throw;
        }
    }

    protected virtual Task OnInitializeAsync(IPluginContext context, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    protected virtual Task OnStartAsync(CancellationToken cancellationToken) =>
        Task.CompletedTask;

    protected virtual Task OnStopAsync(CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
