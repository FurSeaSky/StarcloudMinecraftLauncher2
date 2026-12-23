using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 跨端插件列表与操走由 Zygote 跨端插件宿主经前端 IPC 提供，当前为假数据。
public partial class PortablePluginsPanel : UserControl
{
    private readonly PortablePluginsPanelModel _model = new();

    public PortablePluginsPanel()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _model;
    }

    private void Install_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：安装跨端插件（.scplug）尚未接入后端。");

    private void Uninstall_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not PortablePluginRow row) return;
        _model.Plugins.Remove(row);
        Toast.Show($"TODO：卸载跨端插件 {row.Title} 尚未接入后端。");
    }

    private void WidgetAction_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not PortableWidgetRow widget) return;
        Toast.Show($"TODO：跨端插件动作“{widget.Text}”尚未接入后端。");
    }

    private void WidgetLink_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not PortableWidgetRow widget) return;
        Toast.Show($"TODO：跨端插件链接“{widget.Text}”尚未接入后端。");
    }
}
