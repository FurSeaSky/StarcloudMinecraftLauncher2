using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Stellaria.Controls.Controls;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.ViewModels;
using Starcloud.UI.Host.Views.Controls;

namespace Starcloud.UI.Host.Views;

public partial class HomePage : UserControl
{
    private readonly HomePageViewModel _viewModel = new();
    private readonly CardGridPanel _cards;
    private readonly Grid _versionHeader;
    private readonly Grid _versionListArea;
    private readonly Control _compactVersionArea;
    private readonly Border _accountPill;
    private readonly Grid _accountContent;
    private readonly Grid _launchingPanel;
    private readonly ListBox _accountModeBar;
    private readonly ScrollViewer _pluginHomeCardsHost;
    private readonly WrapPanel _pluginHomeCards;

    public HomePage()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _viewModel;
        _cards = this.FindControl<CardGridPanel>("HomeCards")!;
        _versionHeader = this.FindControl<Grid>("VersionHeader")!;
        _versionListArea = this.FindControl<Grid>("VersionListArea")!;
        _compactVersionArea = this.FindControl<Control>("CompactVersionArea")!;
        _accountPill = this.FindControl<Border>("AccountModePill")!;
        _accountContent = this.FindControl<Grid>("AccountContent")!;
        _launchingPanel = this.FindControl<Grid>("LaunchingPanel")!;
        _accountModeBar = this.FindControl<ListBox>("AccountModeBar")!;
        _pluginHomeCardsHost = this.FindControl<ScrollViewer>("PluginHomeCardsHost")!;
        _pluginHomeCards = this.FindControl<WrapPanel>("PluginHomeCards")!;
        // TODO(frontend): 插件首页卡片由 Zygote 的 contributes.homeCards 提供，当前为空。
        _pluginHomeCardsHost.IsVisible = false;
        _accountModeBar.SelectionChanged += (_, _) => UpdateAccountModePill();
        Loaded += (_, _) => ApplyCollapsedState();
    }

    private void ApplyCollapsedState()
    {
        var versionsCollapsed = AppServices.Instance.Settings.HomeVersionsCollapsed;
        _versionListArea.IsVisible = !versionsCollapsed;
        _compactVersionArea.IsVisible = versionsCollapsed;
        _versionHeader.Opacity = versionsCollapsed ? 0.55 : 1;
        _accountContent.IsVisible = !_viewModel.IsLaunching;
        _launchingPanel.IsVisible = _viewModel.IsLaunching;
        UpdateAccountModePill();
    }

    private void UpdateAccountModePill()
    {
        // 选中滑块只做定位；实际平移动画由 Stellaria 控制库处理，这里保持与选中项同宽。
        var host = _accountModeBar.Bounds.Width;
        if (host <= 0 || _accountModeBar.ItemCount == 0)
        {
            _accountPill.IsVisible = false;
            return;
        }
        var itemWidth = host / _accountModeBar.ItemCount;
        var index = Math.Clamp(_accountModeBar.SelectedIndex, 0, _accountModeBar.ItemCount - 1);
        _accountPill.Width = Math.Max(0, itemWidth - 2);
        _accountPill.IsVisible = true;
        if (_accountPill.RenderTransform is TranslateTransform transform)
            transform.X = index * itemWidth + 1;
    }

    private void CollapseVersions_Click(object? sender, RoutedEventArgs e)
    {
        AppServices.Instance.Settings.HomeVersionsCollapsed = !AppServices.Instance.Settings.HomeVersionsCollapsed;
        AppServices.Instance.RaiseSettingsChanged();
        ApplyCollapsedState();
    }

    private void CollapseAccount_Click(object? sender, RoutedEventArgs e)
    {
        AppServices.Instance.Settings.HomeAccountCollapsed = !AppServices.Instance.Settings.HomeAccountCollapsed;
        AppServices.Instance.RaiseSettingsChanged();
        AppServices.Instance.ReportError("TODO：账户卡片折叠尚未接入后端。");
    }

    private void HomeLayout_Click(object? sender, RoutedEventArgs e)
    {
        _cards.IsEditing = !_cards.IsEditing;
        Toast.Show(_cards.IsEditing ? "TODO：主页布局编辑尚未接入后端（假数据：已切换编辑状态）。" : "已退出布局编辑（假数据）。");
    }

    private void Accounts_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Accounts");

    private void Download_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Download");

    private void SwitchAccount_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Accounts");

    private void Version_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel.HomeSelection is { } item) AppServices.Instance.RequestNavigation("version-detail", item.Id);
        e.Handled = true;
    }
}
