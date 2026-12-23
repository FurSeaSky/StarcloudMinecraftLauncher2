using Avalonia.Controls;
using Starcloud.UI.Host.Views;

namespace Starcloud.UI.Host.Shell;

public sealed record ShellPageDefinition(string Tag, string Title, Func<Control> CreatePage, int Order, string? Glyph = null, string? IconUri = null, bool Footer = false, bool Separator = false, bool InNav = true);

public static class BuiltinShellPlugin
{
    public const string PluginId = "starcloud.shell";

    public static readonly ShellPageDefinition[] PageDefinitions =
    [
        new("Home", "首页", () => new HomePage(), 10, "\uEC77"),
        new("Versions", "版本", () => new VersionsPage(), 20, "\uEA94"),
        new("Download", "下载", () => new DownloadPage(), 30, "\uE90C"),
        new("Saves", "存档", () => new SavesPage(), 40, "\uEA90"),
        new("Friends", "好友", () => new FriendsPage(), 45, "\uEB91"),
        new("Tasks", "任务中心", () => new TaskCenterPage(), 55, "\uEC89", InNav: false),
        new("Lab", "实验室", () => new LabPage(), 60, IconUri: "ms-appx:///Assets/Brand/lab-nav.svg"),
        new("Projections", "投影管理", () => new ProjectionManagerPage(), 70, IconUri: "ms-appx:///Assets/Brand/projection-nav.svg"),
        new("Running", "运行状态", () => new RunningStatusPage(), 80, "\uEC3B"),
        new("separator", "", () => new Panel(), 90, Separator: true),
        new("Accounts", "账户", () => new AccountsPage(), 100, "\uEB8F"),
        new("Plugins", "插件", () => new PluginsPage(), 110, "\uEABC"),
        new("Nova", "Nova", () => new NovaPage(), 120, IconUri: "ms-appx:///Assets/Brand/starcloud-mark-small.svg"),
        new("Logs", "启动器日志", () => new LogsPage(), 200, "\uEC64", Footer: true),
        new("Settings", "设置", () => new SettingsPage(), 210, "\uEC04", Footer: true),
    ];
}
