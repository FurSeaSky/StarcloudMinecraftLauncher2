using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace Starcloud.UI.Host.Views.Dialogs;

// TODO(frontend): 主页布局编辑工具箱的面板内容由前端布局服务提供，当前为空占位。
public partial class ToolboxWindow : Window
{
    private readonly ContentControl _panelHost;

    public ToolboxWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _panelHost = this.FindControl<ContentControl>("PanelHost")!;
        _panelHost.Content = new TextBlock { Text = "TODO：布局编辑工具箱内容尚未接入。" };
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        e.Handled = true;
    }
}
