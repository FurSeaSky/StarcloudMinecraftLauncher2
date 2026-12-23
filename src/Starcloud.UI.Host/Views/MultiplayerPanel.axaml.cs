using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using CommunityToolkit.Mvvm.ComponentModel;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 联机运行时由 Zygote 联机服务与设备互联提供，当前全部为假数据。
public sealed partial class MultiplayerPanelModel : ObservableObject
{
    public ObservableCollection<string> Providers { get; } = ["自动", "Terracotta", "局域网直连"];
    public ObservableCollection<string> Relays { get; } = ["自动中继", "强制直连"];
    public ObservableCollection<string> Logs { get; } = ["[假数据] 联机服务尚未接入。"];

    [ObservableProperty] private string _selectedProvider = "自动";
    [ObservableProperty] private string _coreText = "内核：未安装（假数据）";
    [ObservableProperty] private bool _canInstall = true;
    [ObservableProperty] private bool _isRedstone;
    [ObservableProperty] private string _selectedRelay = "自动中继";
    [ObservableProperty] private string _portText = "端口：未监听";
    [ObservableProperty] private bool _supportsJoin = true;
    [ObservableProperty] private bool _canJoin = true;
    [ObservableProperty] private bool _canHost = true;
    [ObservableProperty] private bool _canStop;
    [ObservableProperty] private string _phaseText = "未启动";
    [ObservableProperty] private bool _hasEndpoint;
    [ObservableProperty] private string _endpoint = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _hasStatus;
}

public partial class MultiplayerPanel : UserControl
{
    private readonly MultiplayerPanelModel _model = new();

    public MultiplayerPanel()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _model;
    }

    private void InstallCore_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：安装联机内核尚未接入后端。");

    private void RefreshRelays_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：刷新中继列表尚未接入后端。");

    private void Join_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：加入房间尚未接入后端。");

    private void Host_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：创建房间尚未接入后端。");

    private void Stop_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：停止联机尚未接入后端。");

    private void CopyEndpoint_Click(object? sender, RoutedEventArgs e) => _ = ShellHelper.CopyTextAsync(this, _model.Endpoint);

    private void RefreshLogs_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：刷新联机日志尚未接入后端。");
}
