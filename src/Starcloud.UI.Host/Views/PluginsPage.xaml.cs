using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 插件列表、详情、启停与市场均由 Zygote 插件中心经前端 IPC 提供，当前使用 PluginsPageModel 假数据。
public partial class PluginsPage : UserControl
{
    private PluginsPageModel _model = new();

    public PluginsPage()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _model;
    }

    private void Refresh_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：刷新插件列表尚未接入后端（假数据）。");

    private void Install_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：选择本地插件目录安装尚未接入后端。");

    private void OpenMarket_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：插件市场尚未接入后端（假数据）。");

    private void Scope_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show($"TODO：切换范围 {(sender as Button)?.Tag} 尚未接入后端（假数据）。");

    private void ResetFilters_Click(object? sender, RoutedEventArgs e)
    {
        _model.SearchText = "";
        Toast.Show("TODO：筛选条件仅作用于假数据。");
    }

    private void DismissDisclaimer_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：关闭插件提示尚未持久化（假数据）。");

    private void Row_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：打开插件详情尚未接入后端（假数据）。");

    private void Details_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：查看插件详情尚未接入后端（假数据）。");

    private void PluginToggle_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：启用/停用插件尚未接入后端（假数据）。");

    private void Uninstall_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：卸载插件尚未接入后端（假数据）。");

    private void ViewPanel_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：打开插件面板尚未接入后端。");

    private void CloseMarket_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：关闭插件市场（假数据）。");

    private void ManageMarketSources_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：管理插件市场仓库尚未接入后端。");

    private void RefreshMarket_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：刷新插件市场尚未接入后端（假数据）。");

    private void MarketScope_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show($"TODO：切换市场范围 {(sender as Button)?.Tag} 尚未接入后端（假数据）。");

    private void ResetMarketFilters_Click(object? sender, RoutedEventArgs e) =>
        _model.MarketSearchText = "";

    private void InstallMarket_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：从市场安装插件尚未接入后端（假数据）。");

    private void MarketManage_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：管理已安装的市场插件尚未接入后端（假数据）。");

    private void CloseDetail_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：返回插件列表（假数据）。");

    private void DetailToggle_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：启用/停用插件尚未接入后端（假数据）。");
}
