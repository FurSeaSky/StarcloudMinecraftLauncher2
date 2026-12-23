using Starcloud.Frontend.Abstractions.Ipc;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.IpcClient;

namespace Starcloud.UI.Host.Services;

// TODO(frontend): 接入 Zygote 前端 IPC 后，这里改为通过 IFrontendClient 请求真实状态与命令。
public sealed class AppServices
{
    public static AppServices Instance { get; } = new();

    public LauncherSettings Settings { get; } = new();

    public event Action<string, string?>? NavigationRequested;

    public event Action? SettingsChanged;

    public IFrontendClient? FrontendClient { get; private set; }

    public void AttachFrontendClient(IFrontendClient client) => FrontendClient = client;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task ShutdownAsync()
    {
        if (FrontendClient is IAsyncDisposable disposable) await disposable.DisposeAsync().ConfigureAwait(false);
        FrontendClient = null;
    }

    public void RequestNavigation(string pageName, string? context = null) =>
        NavigationRequested?.Invoke(pageName, context);

    public void ReportError(string message) => Toast.Show(message, ToastKind.Error, TimeSpan.FromSeconds(6));

    public void RaiseSettingsChanged() => SettingsChanged?.Invoke();

    // TODO(frontend): 启动流程改由 Zygote 启动服务执行，当前仅模拟启动提示。
    public void LaunchVersionAsync(Starcloud.UI.Host.ViewModels.LocalVersionItem version)
    {
        Toast.Show($"TODO：启动版本 {version.Id} 尚未接入后端。");
        _ = version;
    }
}
