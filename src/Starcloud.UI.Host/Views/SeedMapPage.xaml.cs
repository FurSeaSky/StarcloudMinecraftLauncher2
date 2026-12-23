using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 种子地图渲染需要投影/地图引擎与网络资源，当前无法假数据实现，仅保留界面与占位错误。
public partial class SeedMapPage : UserControl
{
    private readonly ComboBox _versionBox;
    private readonly ComboBox _dimBox;
    private readonly Border _errorPanel;
    private readonly TextBlock _errorText;
    private readonly Border _hudPanel;
    private readonly TextBlock _hudText;
    private readonly ContentControl _mapHost;
    private readonly NativeWebView _web;

    public SeedMapPage()
    {
        AvaloniaXamlLoader.Load(this);
        _versionBox = this.FindControl<ComboBox>("VersionBox")!;
        _dimBox = this.FindControl<ComboBox>("DimBox")!;
        _errorPanel = this.FindControl<Border>("ErrorPanel")!;
        _errorText = this.FindControl<TextBlock>("ErrorText")!;
        _hudPanel = this.FindControl<Border>("HudPanel")!;
        _hudText = this.FindControl<TextBlock>("HudText")!;
        _mapHost = this.FindControl<ContentControl>("MapHost")!;
        _web = this.FindControl<NativeWebView>("Web")!;
        _versionBox.ItemsSource = new[] { "1.20.1（假数据）", "1.21.4（假数据）" };
        _versionBox.SelectedIndex = 0;
        _dimBox.ItemsSource = new[] { "主世界", "下界", "末地" };
        _dimBox.SelectedIndex = 0;
        ShowUnavailable();
    }

    private void ShowUnavailable()
    {
        _errorPanel.IsVisible = true;
        _hudPanel.IsVisible = false;
        _web.IsVisible = false;
        _errorText.Text = "种子地图需要后端地图引擎与版本资源，当前前端宿主尚未接入。\nTODO：种子地图渲染尚未接入后端。";
        throw new NoImplException("种子地图渲染");
    }

    private void Legacy_Click(object? sender, RoutedEventArgs e)
    {
        // 兼容 WebView 路径同样依赖后端，显式抛出以标记未实现区域。
        throw new NoImplException("种子地图 WebView 回退渲染");
    }
}
