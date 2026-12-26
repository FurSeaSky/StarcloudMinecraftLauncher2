using Avalonia;


namespace Starcloud.Plugin.UI.Front;

public class PluginEntry
{
    public string[] PluginGetArgs()
    {
        return [""];
    }
    
    [STAThread]
    public int PluginMain()
    {
        return BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(
                PluginGetArgs(),
                Avalonia.Controls.ShutdownMode.OnExplicitShutdown
            );
    }
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect();
    }
}