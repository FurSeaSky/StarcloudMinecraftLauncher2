using Starcloud.Frontend.Abstractions.Contracts;
using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.UI.Ipc;

namespace Starcloud.Plugin.UI.FrontendPlugin;

/// <summary>Frontend plugin: owns the UI Host process, its IPC channel and Zygote request forwarding.</summary>
public sealed class UiHostPlugin : PluginBase, IAsyncDisposable
{
    private readonly UiHostLaunchOptions? _options;
    private readonly IUiHostProcessFactory? _processFactory;
    private readonly Func<TimeSpan, CancellationToken, Task>? _delay;
    private FrontendIpcBridge? _bridge;
    private UiHostSupervisor? _supervisor;

    public UiHostPlugin() : this(null)
    {
    }

    public UiHostPlugin(UiHostLaunchOptions? options, IUiHostProcessFactory? processFactory = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _options = options;
        _processFactory = processFactory;
        _delay = delay;
    }

    public IUiHostSupervisor? Supervisor => _supervisor;

    public override Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken = default)
    {
        base.InitializeAsync(context, cancellationToken);
        if (!Context.Services.TryGet<ICommunicationHub>(out var hub) || hub is null)
        {
            throw new InvalidOperationException("通信中心尚未注册");
        }
        _bridge = new FrontendIpcBridge(Context.Manifest.Id, hub);
        Context.Log.Info("前端插件已初始化");
        return Task.CompletedTask;
    }

    public override async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_bridge is null)
        {
            throw new InvalidOperationException("前端插件尚未初始化");
        }
        var options = _options ?? throw new InvalidOperationException("尚未配置 UI Host 启动路径：UiHostLaunchOptions");
        _supervisor = new UiHostSupervisor(options, _bridge, Context.Paths.Data, _processFactory, _delay);
        _supervisor.HostExited += OnHostExited;
        Context.Services.Register<IUiHostSupervisor>(_supervisor, priority: 10);
        await _supervisor.StartAsync(cancellationToken).ConfigureAwait(false);
        Context.Log.Info($"UI Host 已启动：{options.ExecutablePath}");
    }

    private void OnHostExited(UiHostExitInfo exit)
    {
        Context.Log.Warn($"UI Host 已退出：code={exit.ExitCode}，已重启 {_supervisor?.RestartCount ?? 0} 次");
    }

    public override async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_supervisor is not null)
        {
            _supervisor.HostExited -= OnHostExited;
            await _supervisor.DisposeAsync().ConfigureAwait(false);
            _supervisor = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }
}
