using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 投影社区搜索与下载由 Zygote 投影服务访问网络，当前全部为假数据。
public partial class LabProjectionCommunityTool : UserControl
{
    public sealed class CommunityResult
    {
        public string Name { get; init; } = "";
        public string FileBadge { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public string Description { get; init; } = "";
    }

    public sealed class CommunityFile
    {
        public string Name { get; init; } = "";
        public string SizeText { get; init; } = "";
    }

    private readonly TextBox _searchBox;
    private readonly Button _searchButton;
    private readonly Button _refreshButton;
    private readonly ProgressBar _progress;
    private readonly TextBlock _statusText;
    private readonly TextBlock _resultCount;
    private readonly ListBox _resultList;
    private readonly StackPanel _emptyPanel;
    private readonly Border _detailCard;
    private readonly TextBlock _detailTitle;
    private readonly TextBlock _detailDescription;
    private readonly ItemsControl _fileList;
    private readonly TextBox _githubApiBox;
    private readonly TextBox _githubTokenBox;
    private readonly TextBox _customSourcesBox;
    private readonly TextBlock _sourceSaveStatus;
    private readonly ObservableCollection<CommunityResult> _results = [];

    public LabProjectionCommunityTool()
    {
        AvaloniaXamlLoader.Load(this);
        _searchBox = this.FindControl<TextBox>("SearchBox")!;
        _searchButton = this.FindControl<Button>("SearchButton")!;
        _refreshButton = this.FindControl<Button>("RefreshButton")!;
        _progress = this.FindControl<ProgressBar>("Progress")!;
        _statusText = this.FindControl<TextBlock>("StatusText")!;
        _resultCount = this.FindControl<TextBlock>("ResultCount")!;
        _resultList = this.FindControl<ListBox>("ResultList")!;
        _emptyPanel = this.FindControl<StackPanel>("EmptyPanel")!;
        _detailCard = this.FindControl<Border>("DetailCard")!;
        _detailTitle = this.FindControl<TextBlock>("DetailTitle")!;
        _detailDescription = this.FindControl<TextBlock>("DetailDescription")!;
        _fileList = this.FindControl<ItemsControl>("FileList")!;
        _githubApiBox = this.FindControl<TextBox>("GithubApiBox")!;
        _githubTokenBox = this.FindControl<TextBox>("GithubTokenBox")!;
        _customSourcesBox = this.FindControl<TextBox>("CustomSourcesBox")!;
        _sourceSaveStatus = this.FindControl<TextBlock>("SourceSaveStatus")!;
        _resultList.ItemsSource = _results;
        _emptyPanel.IsVisible = true;
        _statusText.Text = "TODO：投影社区搜索尚未接入后端（假数据）。";
        _githubApiBox.Text = "https://api.github.com（假数据）";
        Loaded += (_, _) => PopulateFakeResults();
    }

    private void PopulateFakeResults(string? keyword = null)
    {
        _results.Clear();
        var results = new List<CommunityResult>
        {
            new() { Name = "刷石机合集", FileBadge = ".litematic", Subtitle = "假数据 · 1.20+", Description = "TODO：真实投影社区检索尚未接入。" },
            new() { Name = "世吞设计", FileBadge = ".schem", Subtitle = "假数据 · 1.21", Description = "TODO：真实投影社区检索尚未接入。" },
        };
        foreach (var result in results)
        {
            if (!string.IsNullOrWhiteSpace(keyword) && !result.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)) continue;
            _results.Add(result);
        }
        _emptyPanel.IsVisible = _results.Count == 0;
        _resultCount.Text = $"{_results.Count} 条（假数据）";
        _statusText.Text = keyword is null
            ? "TODO：投影社区搜索尚未接入后端（假数据）。"
            : $"TODO：搜索“{keyword}”尚未接入后端（假数据）。";
    }

    private void Search_Click(object? sender, RoutedEventArgs e) => PopulateFakeResults(_searchBox.Text?.Trim());

    private void Search_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        PopulateFakeResults(_searchBox.Text?.Trim());
        e.Handled = true;
    }

    private void Refresh_Click(object? sender, RoutedEventArgs e)
    {
        PopulateFakeResults(_searchBox.Text?.Trim());
        Toast.Show("TODO：刷新投影社区缓存尚未接入后端（假数据）。");
    }

    private void Result_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_resultList.SelectedItem is not CommunityResult result)
        {
            _detailCard.IsVisible = false;
            return;
        }
        _detailCard.IsVisible = true;
        _detailTitle.Text = result.Name;
        _detailDescription.Text = result.Description;
        _fileList.ItemsSource = new[]
        {
            new CommunityFile { Name = $"{result.Name}{result.FileBadge}", SizeText = "128 KB（假数据）" },
        };
    }

    private void Download_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not CommunityFile file) return;
        Toast.Show($"TODO：下载投影文件 {file.Name} 尚未接入后端。");
    }

    private void OpenDirectory_Click(object? sender, RoutedEventArgs e) => ShellHelper.OpenDirectory("schematics");

    private void SaveSources_Click(object? sender, RoutedEventArgs e)
    {
        _sourceSaveStatus.Text = "TODO：保存投影源设置尚未接入后端（假数据）。";
        Toast.Show(_sourceSaveStatus.Text);
    }
}
