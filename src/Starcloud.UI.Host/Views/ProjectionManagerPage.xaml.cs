using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Stellaria.Controls.Controls;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 投影扫描、复制、移动与删除由 Zygote 投影服务经前端 IPC 提供，当前为假数据。
public partial class ProjectionManagerPage : UserControl
{
    private readonly ProjectionManagerModel _model = new();
    private readonly List<ProjectionItem> _all = [];
    private readonly TextBox _searchBox;
    private readonly ComboBox _locationFilter;
    private readonly ComboBox _formatFilter;
    private readonly StellariaList _projectionList;
    private readonly TextBlock _emptyText;
    private readonly Border _selectionHint;
    private readonly ComboBox _targetCombo;
    private readonly TextBlock _targetPath;
    private readonly Button _copyButton;
    private readonly Button _moveButton;
    private readonly Button _revealButton;
    private readonly Button _openTargetButton;
    private readonly Button _deleteButton;
    private readonly TextBlock _statusText;
    private readonly ObservableCollection<ProjectionItem> _filtered = [];

    public ProjectionManagerPage()
    {
        AvaloniaXamlLoader.Load(this);
        _searchBox = this.FindControl<TextBox>("SearchBox")!;
        _locationFilter = this.FindControl<ComboBox>("LocationFilter")!;
        _formatFilter = this.FindControl<ComboBox>("FormatFilter")!;
        _projectionList = this.FindControl<StellariaList>("ProjectionList")!;
        _emptyText = this.FindControl<TextBlock>("EmptyText")!;
        _selectionHint = this.FindControl<Border>("SelectionHint")!;
        _targetCombo = this.FindControl<ComboBox>("TargetCombo")!;
        _targetPath = this.FindControl<TextBlock>("TargetPath")!;
        _copyButton = this.FindControl<Button>("CopyButton")!;
        _moveButton = this.FindControl<Button>("MoveButton")!;
        _revealButton = this.FindControl<Button>("RevealButton")!;
        _openTargetButton = this.FindControl<Button>("OpenTargetButton")!;
        _deleteButton = this.FindControl<Button>("DeleteButton")!;
        _statusText = this.FindControl<TextBlock>("StatusText")!;
        _all.AddRange(_model.Items);
        _projectionList.ItemsSource = _filtered;
        _targetCombo.ItemsSource = _model.Targets;
        _targetCombo.SelectedItem = _model.SelectedTarget;
                Loaded += (_, _) => ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = _searchBox.Text?.Trim() ?? "";
        var location = (_locationFilter.SelectedItem as ComboBoxItem)?.Tag as string ?? "all";
        var format = (_formatFilter.SelectedItem as ComboBoxItem)?.Tag as string ?? "all";
        _filtered.Clear();
        foreach (var item in _all)
        {
            // TODO(frontend): 来源与格式应来自投影元数据，假数据按名称后缀推断。
            if (location == "global" && item.LocationText != "全局目录") continue;
            if (location == "instances" && item.LocationText != "实例隔离") continue;
            if (format != "all" && !item.Name.EndsWith(format, StringComparison.OrdinalIgnoreCase)) continue;
            if (query.Length > 0 && !item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !item.FilePath.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            _filtered.Add(item);
        }
        _emptyText.IsVisible = _filtered.Count == 0;
    }

    private void RefreshButtons()
    {
        var hasSelection = _model.SelectedItem is not null;
        _selectionHint.IsVisible = !hasSelection;
        _copyButton.IsEnabled = hasSelection;
        _moveButton.IsEnabled = hasSelection;
        _revealButton.IsEnabled = hasSelection;
        _deleteButton.IsEnabled = hasSelection;
        _openTargetButton.IsEnabled = _targetCombo.SelectedItem is not null;
        _targetPath.Text = _targetCombo.SelectedItem is string target
            ? $"目标目录：{target}/schematics（假数据）"
            : "";
    }

    private void OnProjectionSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _model.SelectedItem = _projectionList.SelectedItem as ProjectionItem;
        RefreshButtons();
    }

    private void Refresh_Click(object? sender, RoutedEventArgs e)
    {
        ApplyFilter();
        _statusText.Text = "TODO：刷新投影列表尚未接入后端（假数据）。";
    }

    private void Filter_Changed(object? sender, TextChangedEventArgs e) => ApplyFilter();

    private void Filter_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_filtered.Count == 0 && _all.Count == 0) return;
        ApplyFilter();
    }

    private void Projection_SelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        OnProjectionSelectionChanged(sender, e);

    private void Target_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _model.SelectedTarget = _targetCombo.SelectedItem as string ?? "";
        RefreshButtons();
    }

    private void Copy_Click(object? sender, RoutedEventArgs e) => Report("复制");
    private void Move_Click(object? sender, RoutedEventArgs e) => Report("移动");
    private void Delete_Click(object? sender, RoutedEventArgs e) => Report("删除");

    private void Reveal_Click(object? sender, RoutedEventArgs e)
    {
        if (_model.SelectedItem is null) return;
        ShellHelper.OpenDirectory(_model.SelectedItem.FilePath);
    }

    private void OpenTarget_Click(object? sender, RoutedEventArgs e)
    {
        if (_targetCombo.SelectedItem is not string target) return;
        ShellHelper.OpenDirectory($"schematics/{target}");
    }

    private void Report(string action)
    {
        if (_model.SelectedItem is null) return;
        _statusText.Text = $"TODO：{action}投影 {_model.SelectedItem.Name} 尚未接入后端。";
        Toast.Show(_statusText.Text);
    }
}
