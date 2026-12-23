using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 投影读取、元数据写入与格式转换由 Zygote 投影服务提供，当前为假数据。
public partial class LabProjectionTool : UserControl
{
    public sealed class ProjectionFileItem
    {
        public string WorkshopLabel { get; init; } = "";
        public string FilePath { get; init; } = "";
        public string Name { get; init; } = "";
        public string Author { get; init; } = "";
        public string Description { get; init; } = "";
    }

    public sealed class BlockStat
    {
        public string Block { get; init; } = "";
        public string CountText { get; init; } = "";
    }

    private readonly Grid _toolRoot;
    private readonly TextBlock _labStatus;
    private readonly Border _confirmPanel;
    private readonly TextBlock _confirmText;
    private readonly TextBlock _projectionDirectory;
    private readonly ListBox _projectionList;
    private readonly StackPanel _projectionEmpty;
    private readonly Border _projectionDetailCard;
    private readonly TextBlock _projectionTitle;
    private readonly TextBox _nameBox;
    private readonly TextBox _authorBox;
    private readonly TextBox _descriptionBox;
    private readonly TextBlock _projectionMetadata;
    private readonly Button _saveMetadataButton;
    private readonly Button _convertNbtButton;
    private readonly Button _convertLitematicButton;
    private readonly Button _convertSchemButton;
    private readonly Button _deleteButton;
    private readonly TextBlock _previewStatus;
    private readonly ItemsControl _blockStatistics;
    private readonly ObservableCollection<ProjectionFileItem> _items = [];
    private Action<bool>? _pendingAction;

    public event Action<bool>? SpaceLayoutChanged;

    public LabProjectionTool()
    {
        AvaloniaXamlLoader.Load(this);
        _toolRoot = this.FindControl<Grid>("ToolRoot")!;
        _labStatus = this.FindControl<TextBlock>("LabStatus")!;
        _confirmPanel = this.FindControl<Border>("ConfirmPanel")!;
        _confirmText = this.FindControl<TextBlock>("ConfirmText")!;
        _projectionDirectory = this.FindControl<TextBlock>("ProjectionDirectory")!;
        _projectionList = this.FindControl<ListBox>("ProjectionList")!;
        _projectionEmpty = this.FindControl<StackPanel>("ProjectionEmpty")!;
        _projectionDetailCard = this.FindControl<Border>("ProjectionDetailCard")!;
        _projectionTitle = this.FindControl<TextBlock>("ProjectionTitle")!;
        _nameBox = this.FindControl<TextBox>("NameBox")!;
        _authorBox = this.FindControl<TextBox>("AuthorBox")!;
        _descriptionBox = this.FindControl<TextBox>("DescriptionBox")!;
        _projectionMetadata = this.FindControl<TextBlock>("ProjectionMetadata")!;
        _saveMetadataButton = this.FindControl<Button>("SaveMetadataButton")!;
        _convertNbtButton = this.FindControl<Button>("ConvertNbtButton")!;
        _convertLitematicButton = this.FindControl<Button>("ConvertLitematicButton")!;
        _convertSchemButton = this.FindControl<Button>("ConvertSchemButton")!;
        _deleteButton = this.FindControl<Button>("DeleteButton")!;
        _previewStatus = this.FindControl<TextBlock>("PreviewStatus")!;
        _blockStatistics = this.FindControl<ItemsControl>("BlockStatistics")!;
        _projectionList.ItemsSource = _items;
        _projectionDirectory.Text = "schematics（假数据）";
        _labStatus.Text = "TODO：投影工坊尚未接入后端（假数据）。";
        _labStatus.IsVisible = true;
        _items.Add(new ProjectionFileItem { WorkshopLabel = "刷石机.litematic", FilePath = "schematics/刷石机.litematic", Name = "刷石机", Author = "假数据作者", Description = "假数据投影" });
        _items.Add(new ProjectionFileItem { WorkshopLabel = "世吞.schem", FilePath = "schematics/世吞.schem", Name = "世吞", Author = "", Description = "" });
        UpdateEmptyState(null);
        _previewStatus.Text = "TODO：投影 3D 预览与方块统计尚未接入后端（假数据）。";
    }

    private void UpdateEmptyState(ProjectionFileItem? selected)
    {
        _projectionEmpty.IsVisible = _items.Count == 0;
        _projectionDetailCard.IsVisible = selected is not null;
        foreach (var button in new[] { _saveMetadataButton, _convertNbtButton, _convertLitematicButton, _convertSchemButton, _deleteButton })
            button.IsEnabled = selected is not null;
    }

    private void ShowConfirm(string message, Action<bool> action)
    {
        _confirmText.Text = message;
        _pendingAction = action;
        _confirmPanel.IsVisible = true;
    }

    private void Refresh_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：刷新投影列表尚未接入后端（假数据）。");

    private void OpenProjection_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：选择投影文件尚未接入后端。");

    private void OpenDirectory_Click(object? sender, RoutedEventArgs e) => ShellHelper.OpenDirectory("schematics");

    private void Projection_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var selected = _projectionList.SelectedItem as ProjectionFileItem;
        UpdateEmptyState(selected);
        if (selected is null) return;
        _projectionTitle.Text = selected.Name;
        _nameBox.Text = selected.Name;
        _authorBox.Text = selected.Author;
        _descriptionBox.Text = selected.Description;
        _projectionMetadata.Text = $"文件：{selected.FilePath}（假数据元数据）";
        _blockStatistics.ItemsSource = new[]
        {
            new BlockStat { Block = "石头", CountText = "1024（假数据）" },
            new BlockStat { Block = "水", CountText = "64（假数据）" },
        };
    }

    private void SaveMetadata_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show($"TODO：保存投影 {_nameBox.Text} 的元数据尚未接入后端。");

    private void ConvertNbt_Click(object? sender, RoutedEventArgs e) => AskConvert("结构 .nbt");
    private void ConvertLitematic_Click(object? sender, RoutedEventArgs e) => AskConvert(".litematic");
    private void ConvertSchem_Click(object? sender, RoutedEventArgs e) => AskConvert(".schem");

    private void AskConvert(string format)
    {
        var selected = _projectionList.SelectedItem as ProjectionFileItem;
        if (selected is null) return;
        ShowConfirm($"TODO：将 {selected.WorkshopLabel} 另存为 {format} 尚未接入后端。",
            confirmed => Toast.Show(confirmed
                ? $"TODO：转换到 {format} 尚未接入后端。"
                : "已取消转换（假数据）。"));
    }

    private void Delete_Click(object? sender, RoutedEventArgs e)
    {
        var selected = _projectionList.SelectedItem as ProjectionFileItem;
        if (selected is null) return;
        ShowConfirm($"TODO：删除投影 {selected.WorkshopLabel} 尚未接入后端。",
            confirmed => Toast.Show(confirmed ? "TODO：删除投影尚未接入后端。" : "已取消删除（假数据）。"));
    }

    private void Reveal_Click(object? sender, RoutedEventArgs e)
    {
        var selected = _projectionList.SelectedItem as ProjectionFileItem;
        ShellHelper.OpenDirectory(selected?.FilePath ?? "schematics");
    }

    private void Confirm_Click(object? sender, RoutedEventArgs e)
    {
        _confirmPanel.IsVisible = false;
        var action = _pendingAction;
        _pendingAction = null;
        action?.Invoke(true);
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        _confirmPanel.IsVisible = false;
        var action = _pendingAction;
        _pendingAction = null;
        action?.Invoke(false);
    }
}
