using Avalonia;
using Starcloud.UI.Host.IpcClient;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // 由 UI 插件以 `--frontend-ipc` 启动时通过 stdio 建立前端 IPC 通道；TODO(frontend): 页面数据接入 IPC。
        if (args.Contains("--frontend-ipc", StringComparer.Ordinal))
        {
            var client = new FrontendIpcClient(Console.OpenStandardInput(), Console.OpenStandardOutput());
            _ = client.StartAsync();
            try
            {
                var handshake = client.HandshakeAsync().GetAwaiter().GetResult();
                System.Diagnostics.Trace.TraceInformation($"前端 IPC 已连接：protocol={handshake.Protocol} plugin={handshake.PluginId}");
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.TraceError($"前端 IPC 握手失败：{error.Message}");
            }
            AppServices.Instance.AttachFrontendClient(client);
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
