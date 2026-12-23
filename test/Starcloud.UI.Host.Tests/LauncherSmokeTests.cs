using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Views;
using Starcloud.UI.Host.Views.Dialogs;

namespace Starcloud.UI.Host.Tests;

public sealed class LauncherSmokeTests
{
    [AvaloniaFact]
    public async Task Every_shell_route_loads_its_page_and_can_return_home()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            await AppServices.Instance.InitializeAsync();
            foreach (var route in new[] { "Home", "Versions", "Download", "Saves", "Friends", "Lab", "Projections", "Running", "Accounts", "Plugins", "Nova", "Logs", "Settings", "Tasks" })
            {
                window.NavigateToPage(route);
                window.UpdateLayout();
                await Task.Delay(40);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(route, window.CurrentPage);
                Assert.IsAssignableFrom<UserControl>(window.FindControl<ContentControl>("PageHost")!.Content);
            }
            window.NavigateToPage("Home");
            Assert.Equal("Home", window.CurrentPage);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Every_page_constructs_without_throwing()
    {
        Assert.NotNull(new HomePage());
        Assert.NotNull(new VersionsPage());
        Assert.NotNull(new DownloadPage());
        Assert.NotNull(new SavesPage());
        Assert.NotNull(new FriendsPage());
        Assert.NotNull(new TaskCenterPage());
        Assert.NotNull(new LabPage());
        Assert.NotNull(new ProjectionManagerPage());
        Assert.NotNull(new RunningStatusPage());
        Assert.NotNull(new AccountsPage());
        Assert.NotNull(new AccountAddPage());
        Assert.NotNull(new AccountDetailPage());
        Assert.NotNull(new PluginsPage());
        Assert.NotNull(new NovaPage());
        Assert.NotNull(new LogsPage());
        Assert.NotNull(new SettingsPage());
        Assert.NotNull(new ServicesPage());
        Assert.NotNull(new PortablePluginsPanel());
        Assert.NotNull(new PluginNavPage("插件页", "starcloud.ui · 插件页面"));
    }

    [AvaloniaFact]
    public void Every_lab_tool_constructs_without_throwing()
    {
        Assert.NotNull(new LabCommandTool());
        Assert.NotNull(new LabProjectionCommunityTool());
        Assert.NotNull(new LabProjectionTool());
        Assert.NotNull(new LabTextTool());
    }

    [AvaloniaFact]
    public void Every_dialog_constructs_without_throwing()
    {
        Assert.NotNull(new ContentDownloadDialog());
        Assert.NotNull(new MsLoginWindow());
        Assert.NotNull(new ToolboxWindow());
    }
}
