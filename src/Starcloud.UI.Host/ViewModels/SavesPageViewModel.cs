using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.ViewModels;

// TODO(frontend): 存档列表、备份与分享由 Zygote 存档服务经前端 IPC 提供；当前为假数据。
public sealed class SaveWorldItem
{
    public string Name { get; init; } = "";
    public string FolderName { get; init; } = "";
    public string VersionLabel { get; init; } = "";
    public string LastPlayedText { get; init; } = "";
    public string SizeText { get; init; } = "";
    public string WorldPath { get; init; } = "";
    public bool Isolated { get; init; }
    public IImage? Icon { get; init; }
    public bool HasIcon => Icon is not null;
}

public sealed class SaveVersionFilter
{
    public string Label { get; init; } = "";
}

public sealed partial class SavesPageViewModel : ObservableObject
{
    private readonly List<SaveWorldItem> _all =
    [
        new() { Name = "新世界", FolderName = "New World", VersionLabel = "1.20.1", LastPlayedText = "2026-12-20 21:30", SizeText = "18 MB", WorldPath = "saves/New World" },
        new() { Name = "创造测试", FolderName = "Creative Test", VersionLabel = "1.21.4", LastPlayedText = "2026-12-18 19:02", SizeText = "42 MB", WorldPath = "saves/Creative Test", Isolated = true },
    ];

    public ObservableCollection<SaveWorldItem> FilteredSaves { get; } = [];
    public ObservableCollection<SaveVersionFilter> VersionFilters { get; } = [];

    [ObservableProperty] private SaveWorldItem? _selectedSave;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private SaveVersionFilter? _selectedFilter;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasStatus;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _canEdit = true;

    public bool CanAct => SelectedSave is not null;
    public bool IsEmpty => FilteredSaves.Count == 0;
    public string EmptyTitle => "没有存档";
    public string EmptyHint => "启动游戏创建世界后，存档会显示在这里。";

    public UiCommand LaunchCommand { get; }
    public UiCommand RefreshCommand { get; }
    public UiCommand DismissStatusCommand { get; }

    public SavesPageViewModel()
    {
        LaunchCommand = new UiCommand(Launch, () => CanAct);
        RefreshCommand = new UiCommand(Refresh, () => !IsBusy);
        DismissStatusCommand = new UiCommand(() => HasStatus = false);
        VersionFilters.Add(new SaveVersionFilter { Label = "全部版本" });
        VersionFilters.Add(new SaveVersionFilter { Label = "1.20.1" });
        VersionFilters.Add(new SaveVersionFilter { Label = "1.21.4" });
        SelectedFilter = VersionFilters[0];
        Refresh();
    }

    public void Refresh()
    {
        FilteredSaves.Clear();
        foreach (var item in _all)
        {
            if (!string.IsNullOrWhiteSpace(SearchText) && !item.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)) continue;
            if (SelectedFilter is { Label: not "全部版本" } filter && filter.Label != item.VersionLabel) continue;
            FilteredSaves.Add(item);
        }
        if (!FilteredSaves.Contains(SelectedSave)) SelectedSave = FilteredSaves.FirstOrDefault();
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanAct));
        LaunchCommand.RaiseCanExecuteChanged();
    }

    private void Launch()
    {
        if (SelectedSave is null) return;
        // TODO(frontend): 启动指定存档经 Zygote 启动服务执行。
        StatusText = $"TODO：启动存档 {SelectedSave.Name} 尚未接入后端。";
        HasStatus = true;
    }

    partial void OnSearchTextChanged(string value) => Refresh();
    partial void OnSelectedFilterChanged(SaveVersionFilter? value) => Refresh();
    partial void OnSelectedSaveChanged(SaveWorldItem? value) { OnPropertyChanged(nameof(CanAct)); LaunchCommand.RaiseCanExecuteChanged(); }
}
