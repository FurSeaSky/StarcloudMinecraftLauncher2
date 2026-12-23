using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using StellariaList = Stellaria.Controls.Controls.StellariaList;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.ViewModels;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 下载源、加载器构建与安装流程由 Zygote 下载服务经前端 IPC 提供，当前为假数据。
public partial class DownloadPage : UserControl
{
    private readonly DownloadBrowserViewModel _viewModel = new();
    private readonly Grid _detailPanel;
    private readonly TextBlock _detailTitle;
    private readonly TextBlock _detailMeta;
    private readonly TextBlock _detailStateText;
    private readonly Button _startDownloadButton;
    private readonly StellariaList _vanillaList;
    private readonly StellariaList _communityList;
    private DownloadEntry? _selectedEntry;

    private sealed record LoaderGroup(
        string Kind, string Title, Avalonia.Controls.Expander Expander, TextBlock Status, Button Recommended,
        TextBlock RecommendedVersion, TextBlock RecommendedNote, Border RecommendedBadge,
        TextBlock RecommendedBadgeText, TextBlock CountText, ListBox BuildList, TextBlock EmptyText);

    private readonly Dictionary<string, LoaderGroup> _loaderGroups = [];

    public DownloadPage()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _viewModel;
        _detailPanel = this.FindControl<Grid>("DetailPanel")!;
        _detailTitle = this.FindControl<TextBlock>("DetailTitle")!;
        _detailMeta = this.FindControl<TextBlock>("DetailMeta")!;
        _detailStateText = this.FindControl<TextBlock>("DetailStateText")!;
        _startDownloadButton = this.FindControl<Button>("StartDownloadButton")!;
        _vanillaList = this.FindControl<StellariaList>("VanillaList")!;
        _communityList = this.FindControl<StellariaList>("CommunityList")!;
        foreach (var (kind, title, prefix) in new[]
                 {
                     ("forge", "Forge", "Forge"), ("neoforge", "NeoForge", "NeoForge"),
                     ("fabric", "Fabric", "Fabric"), ("quilt", "Quilt", "Quilt"),
                     ("legacyfabric", "Legacy Fabric", "LegacyFabric"),
                 })
        {
            _loaderGroups[kind] = new LoaderGroup(
                kind, title,
                this.FindControl<Avalonia.Controls.Expander>(prefix + "Expander")!,
                this.FindControl<TextBlock>(prefix + "Status")!,
                this.FindControl<Button>(prefix + "Recommended")!,
                this.FindControl<TextBlock>(prefix + "RecommendedVersion")!,
                this.FindControl<TextBlock>(prefix + "RecommendedNote")!,
                this.FindControl<Border>(prefix + "RecommendedBadge")!,
                this.FindControl<TextBlock>(prefix + "RecommendedBadgeText")!,
                this.FindControl<TextBlock>(prefix + "CountText")!,
                this.FindControl<ListBox>(prefix + "BuildList")!,
                this.FindControl<TextBlock>(prefix + "EmptyText")!);
        }
        Loaded += (_, _) => _ = _viewModel.ChangeCategoryAsync("vanilla");
    }

    private async void Category_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string category) return;
        await _viewModel.ChangeCategoryAsync(category);
    }

    private async void Refresh_Click(object? sender, RoutedEventArgs e) => await _viewModel.LoadAsync(true);

    private void Reset_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.Query = "";
        _viewModel.GameVersion = "";
        _viewModel.LoaderIndex = 0;
        _viewModel.SourceIndex = 0;
        _viewModel.SortIndex = 0;
        _ = _viewModel.LoadAsync(false);
    }

    private async void Search_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        await _viewModel.LoadAsync(false);
        e.Handled = true;
    }

    private async void More_Click(object? sender, RoutedEventArgs e) => await _viewModel.LoadMoreAsync();

    private void Entry_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not DownloadEntry entry) return;
        _selectedEntry = entry;
        _detailTitle.Text = entry.Title;
        _detailMeta.Text = entry.Metadata;
        _detailPanel.IsVisible = true;
        _detailStateText.Text = "TODO：加载器构建与下载流程尚未接入后端（假数据）。";
        if (entry.IsVanilla)
        {
            foreach (var group in _loaderGroups.Values)
            {
                group.Status.Text = "TODO：加载器构建尚未接入后端（假数据）。";
                group.RecommendedVersion.Text = "（假数据）1.0.0";
                group.RecommendedNote.Text = "假数据";
                group.CountText.Text = "全部版本 (0)";
                group.BuildList.ItemsSource = new[] { new LoaderBuildRow(group.Kind, "1.0.0", "假数据", true) };
                group.EmptyText.IsVisible = false;
            }
        }
    }

    private void DetailBack_Click(object? sender, RoutedEventArgs e) => _detailPanel.IsVisible = false;

    private void LatestRelease_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.Query = _viewModel.LatestRelease;
        _ = _viewModel.LoadAsync(false);
    }

    private void LatestSnapshot_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.Query = _viewModel.LatestSnapshot;
        _ = _viewModel.LoadAsync(false);
    }

    private void LoaderBuild_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is LoaderBuildRow row) _detailStateText.Text = $"TODO：安装 {_selectedEntry?.Title} + {row.Kind} {row.Version} 尚未接入后端。";
    }

    private void LoaderRecommended_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is string kind && _loaderGroups.TryGetValue(kind, out var group))
            _detailStateText.Text = $"TODO：安装 {_selectedEntry?.Title} + {group.Title} 推荐版本尚未接入后端。";
    }

    private void StartDownload_Click(object? sender, RoutedEventArgs e) =>
        AppServices.Instance.ReportError("TODO：开始下载尚未接入后端。");
}
