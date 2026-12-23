using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): Nova 账户、配额、模型设置、签到与权限均需经前端 IPC 接入 Zygote Nova 服务，当前为假数据。
public partial class NovaPage : UserControl
{
    private readonly TextBlock _pageStatus;
    private readonly StackPanel _settingsBody;
    private readonly Grid _loginForm;
    private readonly Grid _accountInfo;
    private readonly TextBlock _accountAvatarText;
    private readonly TextBlock _userSub;
    private readonly StackPanel _quotaBody;
    private readonly TextBlock _quotaUsedText;
    private readonly TextBlock _quotaRemainingText;
    private readonly ProgressBar _quotaBar;
    private readonly TextBlock _quotaResetText;
    private readonly TextBlock _quotaHintText;
    private readonly ToggleSwitch _gatewaySwitch;
    private readonly StackPanel _profileList;
    private readonly StackPanel _profileEmptyText;
    private readonly Button _llmAddOpenBtn;
    private readonly Border _llmAddPanel;
    private readonly ComboBox _llmPresetBox;
    private readonly TextBox _llmBaseUrlBox;
    private readonly TextBox _profileNameBox;
    private readonly TextBox _llmKeyBox;
    private readonly ComboBox _llmModelSuggestions;
    private readonly TextBox _llmModelBox;
    private readonly TextBlock _llmTestHint;
    private readonly TextBlock _llmSaveHint;
    private readonly TextBlock _memoryStatsText;
    private readonly SelectableTextBlock _memoryReportText;
    private readonly TextBlock _recordingPermissionText;
    private readonly TextBlock _checkinPageStatus;
    private readonly TextBlock _computerPermissionText;
    private readonly TextBlock _gamePermissionText;
    private bool _signedIn;

    public NovaPage()
    {
        AvaloniaXamlLoader.Load(this);
        _pageStatus = this.FindControl<TextBlock>("PageStatus")!;
        _settingsBody = this.FindControl<StackPanel>("SettingsBody")!;
        _loginForm = this.FindControl<Grid>("LoginForm")!;
        _accountInfo = this.FindControl<Grid>("AccountInfo")!;
        _accountAvatarText = this.FindControl<TextBlock>("AccountAvatarText")!;
        _userSub = this.FindControl<TextBlock>("UserSub")!;
        _quotaBody = this.FindControl<StackPanel>("QuotaBody")!;
        _quotaUsedText = this.FindControl<TextBlock>("QuotaUsedText")!;
        _quotaRemainingText = this.FindControl<TextBlock>("QuotaRemainingText")!;
        _quotaBar = this.FindControl<ProgressBar>("QuotaBar")!;
        _quotaResetText = this.FindControl<TextBlock>("QuotaResetText")!;
        _quotaHintText = this.FindControl<TextBlock>("QuotaHintText")!;
        _gatewaySwitch = this.FindControl<ToggleSwitch>("GatewaySwitch")!;
        _profileList = this.FindControl<StackPanel>("ProfileList")!;
        _profileEmptyText = this.FindControl<StackPanel>("ProfileEmptyText")!;
        _llmAddOpenBtn = this.FindControl<Button>("LlmAddOpenBtn")!;
        _llmAddPanel = this.FindControl<Border>("LlmAddPanel")!;
        _llmPresetBox = this.FindControl<ComboBox>("LlmPresetBox")!;
        _llmBaseUrlBox = this.FindControl<TextBox>("LlmBaseUrlBox")!;
        _profileNameBox = this.FindControl<TextBox>("ProfileNameBox")!;
        _llmKeyBox = this.FindControl<TextBox>("LlmKeyBox")!;
        _llmModelSuggestions = this.FindControl<ComboBox>("LlmModelSuggestions")!;
        _llmModelBox = this.FindControl<TextBox>("LlmModelBox")!;
        _llmTestHint = this.FindControl<TextBlock>("LlmTestHint")!;
        _llmSaveHint = this.FindControl<TextBlock>("LlmSaveHint")!;
        _memoryStatsText = this.FindControl<TextBlock>("MemoryStatsText")!;
        _memoryReportText = this.FindControl<SelectableTextBlock>("MemoryReportText")!;
        _recordingPermissionText = this.FindControl<TextBlock>("RecordingPermissionText")!;
        _checkinPageStatus = this.FindControl<TextBlock>("CheckinPageStatus")!;
        _computerPermissionText = this.FindControl<TextBlock>("ComputerPermissionText")!;
        _gamePermissionText = this.FindControl<TextBlock>("GamePermissionText")!;
        _llmPresetBox.ItemsSource = new[] { "自定义（OpenAI 兼容）", "DeepSeek", "OpenAI" };
        _llmPresetBox.SelectedIndex = 0;
        _llmModelSuggestions.ItemsSource = new[] { "模型列表需测试连接后获取（假数据）" };
        _llmModelSuggestions.SelectedIndex = -1;
        _recordingPermissionText.Text = "录屏许可：未接入（假数据）。";
        _memoryStatsText.Text = "游戏记录记忆：TODO（假数据）。";
        _memoryReportText.Text = "TODO：本机回顾由 Nova 服务生成，当前为假数据。";
        _computerPermissionText.Text = "操控电脑许可：未授予（假数据）。";
        _gamePermissionText.Text = "接管游戏许可：未授予（假数据）。";
        _checkinPageStatus.Text = "点击刷新查询签到状态（假数据）。";
        _settingsBody.IsEnabled = true;
        RefreshAccountState();
    }

    private void RefreshAccountState()
    {
        _loginForm.IsVisible = !_signedIn;
        _accountInfo.IsVisible = _signedIn;
        _quotaBody.IsVisible = _signedIn;
        _accountAvatarText.Text = _signedIn ? "S" : "";
        _userSub.Text = _signedIn ? "Starcloud ID：假数据用户" : "";
        _quotaUsedText.Text = _signedIn ? "本周已用 320 / 1000 token（假数据）" : "";
        _quotaRemainingText.Text = _signedIn ? "剩余 680" : "";
        _quotaBar.Value = _signedIn ? 32 : 0;
        _quotaResetText.Text = _signedIn ? "重置时间：周一 00:00（假数据）" : "";
        _quotaHintText.Text = _signedIn ? "云端模型额度（假数据）。" : "登录 Starcloud ID 后可用云端模型。";
        _pageStatus.IsVisible = true;
        _pageStatus.Text = "TODO：Nova 账户与设置尚未接入后端（假数据）。";
    }

    private void Login_Click(object? sender, RoutedEventArgs e)
    {
        _signedIn = true;
        RefreshAccountState();
        Toast.Show("TODO：Nova 登录尚未接入后端（假数据）。");
    }

    private void Logout_Click(object? sender, RoutedEventArgs e)
    {
        _signedIn = false;
        RefreshAccountState();
    }

    private void QuotaRefresh_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：刷新云端额度尚未接入后端（假数据）。");

    private void Gateway_Toggled(object? sender, RoutedEventArgs e) =>
        Toast.Show(_gatewaySwitch.IsChecked == true ? "TODO：开启云端模型尚未接入后端。" : "TODO：关闭云端模型尚未接入后端。");

    private void MemoryRefresh_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：刷新游戏记录记忆尚未接入后端（假数据）。");

    private void CheckinRefresh_Click(object? sender, RoutedEventArgs e)
    {
        _checkinPageStatus.Text = "签到状态：今日未签到（假数据）。";
        Toast.Show("TODO：查询签到状态尚未接入后端（假数据）。");
    }

    private void Checkin_Click(object? sender, RoutedEventArgs e)
    {
        _checkinPageStatus.Text = "签到成功（假数据）。";
        Toast.Show("TODO：每日签到尚未接入后端（假数据）。");
    }

    private void LlmAddOpen_Click(object? sender, RoutedEventArgs e) => _llmAddPanel.IsVisible = true;

    private void LlmAddCancel_Click(object? sender, RoutedEventArgs e) => _llmAddPanel.IsVisible = false;

    private void LlmPreset_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_llmPresetBox.SelectedIndex < 0) return;
        _llmBaseUrlBox.Text = _llmPresetBox.SelectedIndex switch
        {
            1 => "https://api.deepseek.com/v1",
            2 => "https://api.openai.com/v1",
            _ => "",
        };
        _profileNameBox.Text = _llmPresetBox.SelectedItem?.ToString() ?? "";
    }

    private void LlmModel_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_llmModelSuggestions.SelectedItem is string model) _llmModelBox.Text = model;
    }

    private void LlmTest_Click(object? sender, RoutedEventArgs e)
    {
        _llmTestHint.IsVisible = true;
        _llmTestHint.Text = "TODO：测试连接尚未接入后端（假数据：未实际请求 /models）。";
    }

    private void LlmAdd_Click(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_llmBaseUrlBox.Text) || string.IsNullOrWhiteSpace(_llmModelBox.Text))
        {
            _llmSaveHint.IsVisible = true;
            _llmSaveHint.Text = "请填写接入地址与模型名（假数据校验）。";
            return;
        }
        _llmAddPanel.IsVisible = false;
        _llmSaveHint.IsVisible = true;
        _llmSaveHint.Text = $"TODO：保存模型配置 {_profileNameBox.Text} 尚未接入后端（假数据）。";
        _profileEmptyText.IsVisible = false;
    }
}
