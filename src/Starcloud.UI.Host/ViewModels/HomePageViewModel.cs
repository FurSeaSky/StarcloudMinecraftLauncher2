using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.ViewModels;

// TODO(frontend): 首页数据由 Zygote 版本/账户服务经前端 IPC 提供；当前全部为假数据。
public sealed partial class HomePageViewModel : ObservableObject
{
    public ObservableCollection<LocalVersionItem> HomeVersions { get; } = [];
    public ObservableCollection<string> ModeAccounts { get; } = [];
    public ObservableCollection<string> AccountModes { get; } = ["正版", "外置", "离线"];

    [ObservableProperty] private LocalVersionItem? _homeSelection;
    [ObservableProperty] private LocalVersionItem? _selectedVersion;
    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private bool _isLaunching;
    [ObservableProperty] private double _launchProgressValue;
    [ObservableProperty] private bool _hasLaunchPercent;
    [ObservableProperty] private string _launchProgressText = "0%";
    [ObservableProperty] private string _launchTitle = "启动游戏";
    [ObservableProperty] private string _launchVersionText = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _hasPendingDeletion;
    [ObservableProperty] private string _deletionDescription = "";
    [ObservableProperty] private int _accountModeIndex;
    [ObservableProperty] private string _accountModeLabel = "正版";
    [ObservableProperty] private string? _selectedAccount;
    [ObservableProperty] private bool _canEdit = true;
    [ObservableProperty] private bool _hasAccount;
    [ObservableProperty] private bool _hasAccountHead;
    [ObservableProperty] private string _accountInitial = "?";
    [ObservableProperty] private IImage? _accountHead;
    [ObservableProperty] private string _accountName = "";
    [ObservableProperty] private string _accountHint = "";
    [ObservableProperty] private string _username = "";

    public string HomeTitle => "我的游戏";
    public string HomeCountText => $"{HomeVersions.Count} 个版本";
    public bool HomeIsEmpty => HomeVersions.Count == 0;
    public string HomeEmptyTitle => "还没有已安装的版本";
    public bool HasMultipleAccounts => ModeAccounts.Count > 1;

    public UiCommand LaunchCommand { get; }
    public UiCommand RefreshCommand { get; }
    public UiCommand CancelLaunchCommand { get; }
    public UiCommand CancelDeleteCommand { get; }
    public UiCommand ConfirmDeleteCommand { get; }

    public HomePageViewModel()
    {
        RefreshCommand = new UiCommand(Refresh, () => !IsRefreshing);
        LaunchCommand = new UiCommand(Launch, () => !IsLaunching && SelectedVersion is not null);
        CancelLaunchCommand = new UiCommand(() => { IsLaunching = false; StatusText = "已取消启动（假数据）"; }, () => IsLaunching);
        CancelDeleteCommand = new UiCommand(() => { HasPendingDeletion = false; });
        ConfirmDeleteCommand = new UiCommand(ConfirmDelete, () => HasPendingDeletion);
        Refresh();
    }

    public void Refresh()
    {
        HomeVersions.Clear();
        foreach (var item in FakeData.Versions) HomeVersions.Add(item);
        if (HomeSelection is null && HomeVersions.Count > 0) HomeSelection = HomeVersions[0];
        SelectedVersion ??= HomeSelection;
        LaunchVersionText = SelectedVersion?.Id ?? "未选择版本";
        OnPropertyChanged(nameof(HomeCountText));
        OnPropertyChanged(nameof(HomeIsEmpty));
        OnPropertyChanged(nameof(HomeEmptyTitle));
    }

    public void SetAccount(ShellAccountViewModel profile)
    {
        HasAccount = profile.HasSession;
        AccountInitial = profile.Initial;
        AccountHead = profile.Avatar;
        HasAccountHead = profile.HasAvatar;
        AccountName = HasAccount ? "Starcloud 账户（假数据）" : "未选择账户";
        AccountHint = HasAccount ? "点击切换或管理账户" : "前往账户页添加账户";
        Username = AccountName;
    }

    private void Launch()
    {
        if (SelectedVersion is null) return;
        IsLaunching = true;
        LaunchProgressValue = 35;
        HasLaunchPercent = true;
        LaunchProgressText = "35%（假数据）";
        StatusText = "正在准备启动（假数据）";
        LaunchTitle = "正在启动";
        LaunchVersionText = SelectedVersion.Id;
        LaunchCommand.RaiseCanExecuteChanged();
    }

    private void ConfirmDelete()
    {
        if (SelectedVersion is null) { HasPendingDeletion = false; return; }
        // TODO(frontend): 真实删除经 Zygote 版本服务执行。
        var id = SelectedVersion.Id;
        HomeVersions.Remove(SelectedVersion);
        SelectedVersion = HomeVersions.FirstOrDefault();
        HasPendingDeletion = false;
        AppServices.Instance.ReportError($"TODO：删除版本 {id} 尚未接入后端。");
    }

    partial void OnSelectedVersionChanged(LocalVersionItem? value)
    {
        LaunchVersionText = value?.Id ?? "未选择版本";
        OnPropertyChanged(nameof(HomeIsEmpty));
        LaunchCommand.RaiseCanExecuteChanged();
    }

    partial void OnIsLaunchingChanged(bool value)
    {
        LaunchCommand.RaiseCanExecuteChanged();
        CancelLaunchCommand.RaiseCanExecuteChanged();
    }

    partial void OnAccountModeIndexChanged(int value)
    {
        AccountModeLabel = value >= 0 && value < AccountModes.Count ? AccountModes[value] : "正版";
    }
}
