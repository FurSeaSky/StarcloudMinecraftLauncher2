using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views.Dialogs;

// TODO(frontend): 内容下载（Modrinth/CurseForge 搜索、版本与前置解析、下载）由 Zygote 内容下载服务经前端 IPC 提供，当前为假数据。
public partial class ContentDownloadDialog : ThemedDialog
{
    private sealed class ContentResult
    {
        public string Title { get; init; } = "";
        public string Author { get; init; } = "";
        public string Description { get; init; } = "";
        public string Downloads { get; init; } = "";
        public string Updated { get; init; } = "";
        public string Loaders { get; init; } = "";
        public string Version { get; init; } = "";
    }

    private readonly TextBlock _dlTarget;
    private readonly Button _downloadBack;
    private readonly Grid _dlSearchPanel;
    private readonly Button _dlSourceModrinth;
    private readonly Button _dlSourceCurseForge;
    private readonly TextBox _dlSearch;
    private readonly Border _dlInfoBar;
    private readonly TextBlock _dlInfoBarText;
    private readonly Button _dlRetry;
    private readonly Grid _dlProgressPanel;
    private readonly Button _dlCancel;
    private readonly StackPanel _downloadDetail;
    private readonly TextBlock _dlTitle;
    private readonly TextBlock _dlAuthor;
    private readonly TextBlock _dlDownloads;
    private readonly TextBlock _dlUpdated;
    private readonly TextBlock _dlLoaders;
    private readonly TextBlock _dlDesc;
    private readonly StackPanel _dlDepsSection;
    private readonly StackPanel _dlDepsList;
    private readonly StackPanel _dlVersionChips;
    private readonly StackPanel _dlVersionList;
    private readonly StackPanel _downloadResults;
    private readonly Button _dlMore;
    private readonly TextBlock _dlEmpty;
    private readonly Panel _depPrompt;
    private readonly StackPanel _depPromptList;
    private readonly Button _depPromptAuto;
    private string _source = "modrinth";
    private ContentResult? _selected;

    public ContentDownloadDialog()
    {
        AvaloniaXamlLoader.Load(this);
        _dlTarget = this.FindControl<TextBlock>("DlTarget")!;
        _downloadBack = this.FindControl<Button>("DownloadBack")!;
        _dlSearchPanel = this.FindControl<Grid>("DlSearchPanel")!;
        _dlSourceModrinth = this.FindControl<Button>("DlSourceModrinth")!;
        _dlSourceCurseForge = this.FindControl<Button>("DlSourceCurseForge")!;
        _dlSearch = this.FindControl<TextBox>("DlSearch")!;
        _dlInfoBar = this.FindControl<Border>("DlInfoBar")!;
        _dlInfoBarText = this.FindControl<TextBlock>("DlInfoBarText")!;
        _dlRetry = this.FindControl<Button>("DlRetry")!;
        _dlProgressPanel = this.FindControl<Grid>("DlProgressPanel")!;
        _dlCancel = this.FindControl<Button>("DlCancel")!;
        _downloadDetail = this.FindControl<StackPanel>("DownloadDetail")!;
        _dlTitle = this.FindControl<TextBlock>("DlTitle")!;
        _dlAuthor = this.FindControl<TextBlock>("DlAuthor")!;
        _dlDownloads = this.FindControl<TextBlock>("DlDownloads")!;
        _dlUpdated = this.FindControl<TextBlock>("DlUpdated")!;
        _dlLoaders = this.FindControl<TextBlock>("DlLoaders")!;
        _dlDesc = this.FindControl<TextBlock>("DlDesc")!;
        _dlDepsSection = this.FindControl<StackPanel>("DlDepsSection")!;
        _dlDepsList = this.FindControl<StackPanel>("DlDepsList")!;
        _dlVersionChips = this.FindControl<StackPanel>("DlVersionChips")!;
        _dlVersionList = this.FindControl<StackPanel>("DlVersionList")!;
        _downloadResults = this.FindControl<StackPanel>("DownloadResults")!;
        _dlMore = this.FindControl<Button>("DlMore")!;
        _dlEmpty = this.FindControl<TextBlock>("DlEmpty")!;
        _depPrompt = this.FindControl<Panel>("DepPrompt")!;
        _depPromptList = this.FindControl<StackPanel>("DepPromptList")!;
        _depPromptAuto = this.FindControl<Button>("DepPromptAuto")!;
        Title = "下载内容";
        CloseButtonText = "关闭";
        _dlTarget.Text = "TODO：选择下载目标版本后在此搜索资源（假数据）。";
        UpdateSourceChips();
        Loaded += (_, _) => RunSearch();
    }

    private void UpdateSourceChips()
    {
        _dlSearch.PlaceholderText = _source == "modrinth" ? "在 Modrinth 搜索资源" : "在 CurseForge 搜索资源";
        _dlSourceModrinth.Classes.Set("accent", _source == "modrinth");
        _dlSourceCurseForge.Classes.Set("accent", _source == "curseforge");
    }

    private void RunSearch()
    {
        _downloadResults.Children.Clear();
        _dlEmpty.IsVisible = false;
        var query = _dlSearch.Text?.Trim() ?? "";
        var results = new List<ContentResult>
        {
            new() { Title = query.Length > 0 ? $"{query}（假数据）" : "示例模组（假数据）", Author = "假数据作者", Description = "TODO：内容下载搜索尚未接入后端，这里显示假数据。", Downloads = "12,345 次下载", Updated = "2026-12-01", Loaders = "Fabric · Forge", Version = "1.0.0（假数据）" },
            new() { Title = "另一个示例资源（假数据）", Author = "假数据作者", Description = "TODO：内容下载搜索尚未接入后端，这里显示假数据。", Downloads = "1,024 次下载", Updated = "2026-11-20", Loaders = "Quilt", Version = "2.3.1（假数据）" },
        };
        foreach (var result in results)
        {
            var button = new Button
            {
                Classes = { "project" },
                Content = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = result.Title, FontSize = 14, FontWeight = Avalonia.Media.FontWeight.Medium },
                        new TextBlock { Text = $"{result.Description} · {result.Loaders}", FontSize = 12 },
                    },
                },
            };
            button.Click += (_, _) => ShowDetail(result);
            _downloadResults.Children.Add(button);
        }
        _dlMore.IsVisible = true;
        _dlInfoBar.IsVisible = true;
        _dlInfoBarText.Text = $"TODO：{_source} 搜索尚未接入后端（假数据）。";
        _dlRetry.IsVisible = true;
    }

    private void ShowDetail(ContentResult result)
    {
        _selected = result;
        _downloadDetail.IsVisible = true;
        _dlSearchPanel.IsVisible = false;
        _downloadBack.IsVisible = true;
        _dlTitle.Text = result.Title;
        _dlAuthor.Text = $"作者：{result.Author}";
        _dlDownloads.Text = result.Downloads;
        _dlUpdated.Text = $"更新：{result.Updated}";
        _dlLoaders.Text = result.Loaders;
        _dlDesc.Text = result.Description;
        _dlDepsSection.IsVisible = true;
        _dlDepsList.Children.Clear();
        _dlDepsList.Children.Add(new TextBlock { Text = "TODO：前置资源解析尚未接入后端（假数据）。", FontSize = 12 });
        _dlVersionChips.Children.Clear();
        _dlVersionChips.Children.Add(new Button { Content = "1.20.1", Classes = { "chip", "accent" } });
        _dlVersionList.Children.Clear();
        _dlVersionList.Children.Add(new Button
        {
            Content = $"{result.Version} · 下载（假数据）",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
        });
        _dlVersionList.Children.Add(new TextBlock { Text = "TODO：下载内容尚未接入后端。", FontSize = 12 });
    }

    private void DownloadBack_Click(object? sender, RoutedEventArgs e)
    {
        _downloadDetail.IsVisible = false;
        _dlSearchPanel.IsVisible = true;
        _downloadBack.IsVisible = false;
        _selected = null;
    }

    private void DlSource_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is string source) _source = source;
        UpdateSourceChips();
        RunSearch();
    }

    private void DlSearch_Click(object? sender, RoutedEventArgs e) => RunSearch();

    private void DlSearch_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        RunSearch();
        e.Handled = true;
    }

    private void DlMore_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：加载更多搜索结果尚未接入后端（假数据）。");

    private void DlRetry_Click(object? sender, RoutedEventArgs e) => RunSearch();

    private void DlCancel_Click(object? sender, RoutedEventArgs e)
    {
        _dlProgressPanel.IsVisible = false;
        Toast.Show("TODO：取消内容下载尚未接入后端。");
    }

    private void DlModrinth_Click(object? sender, RoutedEventArgs e) =>
        ShellHelper.OpenUri("https://modrinth.com/");

    private void DlWiki_Click(object? sender, RoutedEventArgs e) =>
        ShellHelper.OpenUri("https://mcmod.cn/");

    private void DlCopy_Click(object? sender, RoutedEventArgs e) =>
        _ = ShellHelper.CopyTextAsync(this, _selected?.Title ?? "");

    private void DepPromptAuto_Click(object? sender, RoutedEventArgs e)
    {
        _depPrompt.IsVisible = false;
        Toast.Show("TODO：自动安装前置模组尚未接入后端（假数据）。");
    }

    private void DepPromptSkip_Click(object? sender, RoutedEventArgs e)
    {
        _depPrompt.IsVisible = false;
        Toast.Show("TODO：跳过前置模组安装尚未接入后端（假数据）。");
    }

    private void DepPromptCancel_Click(object? sender, RoutedEventArgs e) =>
        _depPrompt.IsVisible = false;
}
