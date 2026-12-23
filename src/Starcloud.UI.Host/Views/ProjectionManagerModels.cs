using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 投影列表与转换由 Zygote 投影服务提供，当前为假数据。
public sealed class ProjectionItem
{
    public string Name { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string FilePath { get; init; } = "";
    public string LocationText { get; init; } = "";
}

public sealed partial class ProjectionManagerModel : ObservableObject
{
    public ObservableCollection<ProjectionItem> Items { get; } =
    [
        new() { Name = "刷石机.litematic", Subtitle = "投影 · 1.20.1", FilePath = "schematics/刷石机.litematic", LocationText = "全局目录" },
        new() { Name = "世吞.schem", Subtitle = "投影 · 1.21.4", FilePath = "schematics/世吞.schem", LocationText = "实例隔离" },
    ];
    public ObservableCollection<string> Targets { get; } = ["全局投影目录", "1.20.1 实例", "1.21.4 实例"];
    [ObservableProperty] private string _statusText = "TODO：投影管理尚未接入后端（假数据）。";
    [ObservableProperty] private string _selectedTarget = "全局投影目录";
    [ObservableProperty] private ProjectionItem? _selectedItem;
    public bool HasSelection => SelectedItem is not null;
    partial void OnSelectedItemChanged(ProjectionItem? value) => OnPropertyChanged(nameof(HasSelection));
}
