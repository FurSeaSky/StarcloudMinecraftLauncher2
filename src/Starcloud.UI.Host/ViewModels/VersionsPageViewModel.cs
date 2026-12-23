using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.ViewModels;

// TODO(frontend): 版本目录与已安装版本由 Zygote 版本服务经前端 IPC 提供；当前为假数据。
public sealed class VersionDirectoryItem
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    public bool IsCurrent { get; set; }
}

public sealed partial class VersionsPageViewModel : ObservableObject
{
    public ObservableCollection<VersionDirectoryItem> Directories { get; } = [];
    public ObservableCollection<LocalVersionItem> FilteredVersions { get; } = [];

    [ObservableProperty] private VersionDirectoryItem? _selectedDirectory;
    [ObservableProperty] private LocalVersionItem? _versionsSelection;
    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private bool _hasPendingDeletion;
    [ObservableProperty] private string _deletionDescription = "";

    public bool VersionsIsEmpty => FilteredVersions.Count == 0;
    public string VersionsEmptyTitle => "这里还没有版本";
    public string VersionsEmptyHint => "前往下载页安装 Minecraft 版本，或添加已有的 .minecraft 文件夹。";

    public UiCommand CancelDeleteCommand { get; }
    public UiCommand ConfirmDeleteCommand { get; }

    public VersionsPageViewModel()
    {
        CancelDeleteCommand = new UiCommand(() => HasPendingDeletion = false);
        ConfirmDeleteCommand = new UiCommand(ConfirmDelete, () => HasPendingDeletion);
        Directories.Add(new VersionDirectoryItem { Name = ".minecraft（默认）", Path = ".minecraft", IsCurrent = true });
        SelectedDirectory = Directories[0];
        Refresh();
    }

    public void Refresh()
    {
        FilteredVersions.Clear();
        foreach (var item in FakeData.Versions) FilteredVersions.Add(item);
        OnPropertyChanged(nameof(VersionsIsEmpty));
        OnPropertyChanged(nameof(VersionsEmptyTitle));
        OnPropertyChanged(nameof(VersionsEmptyHint));
        if (VersionsSelection is null && FilteredVersions.Count > 0) VersionsSelection = FilteredVersions[0];
    }

    private void ConfirmDelete()
    {
        if (VersionsSelection is null) { HasPendingDeletion = false; return; }
        // TODO(frontend): 真实删除经 Zygote 版本服务执行。
        var id = VersionsSelection.Id;
        FilteredVersions.Remove(VersionsSelection);
        VersionsSelection = FilteredVersions.FirstOrDefault();
        HasPendingDeletion = false;
        OnPropertyChanged(nameof(VersionsIsEmpty));
        AppServices.Instance.ReportError($"TODO：删除版本 {id} 尚未接入后端。");
    }

    partial void OnSelectedDirectoryChanged(VersionDirectoryItem? value)
    {
        if (value is null) return;
        foreach (var item in Directories) item.IsCurrent = item == value;
        // TODO(frontend): 多目录切换时重新读取该目录版本。
    }
}
