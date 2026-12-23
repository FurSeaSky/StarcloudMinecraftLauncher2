using Avalonia.Controls;
using Avalonia.Styling;

namespace Starcloud.UI.Host.Services;

// TODO(frontend): 接入 Zygote 下发的真实设置后，按 BackgroundMode=file 解析壁纸路径。
public sealed class AppearanceService
{
    public static string? ResolveBackgroundPath(LauncherSettings settings)
    {
        var path = settings.BackgroundMode == "file" ? settings.ResolvedBackgroundPath() : null;
        return path is not null && File.Exists(path) ? path : null;
    }

    public void ApplyTheme(string theme, TopLevel? root)
    {
        if (root is null) return;
        root.RequestedThemeVariant = theme switch
        {
            "light" => ThemeVariant.Light,
            "dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }
}
