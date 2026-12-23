using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 账户登录与添加由 Zygote 账户服务提供，当前仅校验输入并提示尚未接入。
public partial class AccountAddPage : UserControl
{
    private readonly ListBox _kindList;
    private readonly Border _msPanel;
    private readonly Border _externalPanel;
    private readonly Border _offlinePanel;
    private readonly Button _msLoginBtn;
    private readonly StackPanel _deviceCodePanel;
    private readonly SelectableTextBlock _deviceCodeText;
    private readonly SelectableTextBlock _verificationUriText;
    private readonly TextBlock _msStatus;
    private readonly TextBox _extUrlBox;
    private readonly TextBox _extNameBox;
    private readonly TextBox _extPwdBox;
    private readonly Button _extLoginBtn;
    private readonly Button _extCancelBtn;
    private readonly TextBlock _extStatus;
    private readonly TextBox _offlineNameBox;
    private readonly TextBlock _offlineTip;
    private readonly Button _offlineAddBtn;

    private const string FakeDeviceCode = "ABCD-EFGH";
    private const string FakeVerificationUri = "https://www.microsoft.com/link";

    public AccountAddPage()
    {
        AvaloniaXamlLoader.Load(this);
        _kindList = this.FindControl<ListBox>("KindList")!;
        _msPanel = this.FindControl<Border>("MsPanel")!;
        _externalPanel = this.FindControl<Border>("ExternalPanel")!;
        _offlinePanel = this.FindControl<Border>("OfflinePanel")!;
        _msLoginBtn = this.FindControl<Button>("MsLoginBtn")!;
        _deviceCodePanel = this.FindControl<StackPanel>("DeviceCodePanel")!;
        _deviceCodeText = this.FindControl<SelectableTextBlock>("DeviceCodeText")!;
        _verificationUriText = this.FindControl<SelectableTextBlock>("VerificationUriText")!;
        _msStatus = this.FindControl<TextBlock>("MsStatus")!;
        _extUrlBox = this.FindControl<TextBox>("ExtUrlBox")!;
        _extNameBox = this.FindControl<TextBox>("ExtNameBox")!;
        _extPwdBox = this.FindControl<TextBox>("ExtPwdBox")!;
        _extLoginBtn = this.FindControl<Button>("ExtLoginBtn")!;
        _extCancelBtn = this.FindControl<Button>("ExtCancelBtn")!;
        _extStatus = this.FindControl<TextBlock>("ExtStatus")!;
        _offlineNameBox = this.FindControl<TextBox>("OfflineNameBox")!;
        _offlineTip = this.FindControl<TextBlock>("OfflineTip")!;
        _offlineAddBtn = this.FindControl<Button>("OfflineAddBtn")!;
        _kindList.SelectedIndex = 0;
        Loaded += (_, _) => RefreshOfflineState();
    }

    private void Back_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Accounts");

    private void Kind_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        var tag = (_kindList.SelectedItem as ListBoxItem)?.Tag as string ?? "microsoft";
        _msPanel.IsVisible = tag == "microsoft";
        _externalPanel.IsVisible = tag == "external";
        _offlinePanel.IsVisible = tag == "offline";
        _deviceCodePanel.IsVisible = false;
        _msStatus.Text = "";
    }

    private void MsLogin_Click(object? sender, RoutedEventArgs e)
    {
        // TODO(frontend): 微软设备码登录由 Zygote 账户服务发起。
        _msLoginBtn.IsEnabled = false;
        _deviceCodePanel.IsVisible = true;
        _deviceCodeText.Text = FakeDeviceCode;
        _verificationUriText.Text = FakeVerificationUri;
        _msStatus.Text = "TODO：微软设备码登录尚未接入后端（当前为假设备码）。";
    }

    private void OpenVerification_Click(object? sender, RoutedEventArgs e)
    {
        _ = ShellHelper.CopyTextAsync(this, FakeDeviceCode);
        ShellHelper.OpenUri(FakeVerificationUri);
    }

    private void CancelLogin_Click(object? sender, RoutedEventArgs e)
    {
        _deviceCodePanel.IsVisible = false;
        _msLoginBtn.IsEnabled = true;
        _msStatus.Text = "已取消登录。";
        _extLoginBtn.IsEnabled = true;
        _extCancelBtn.IsVisible = false;
        _extStatus.Text = "";
    }

    private void External_Click(object? sender, RoutedEventArgs e)
    {
        var url = (_extUrlBox.Text ?? "").Trim();
        var name = (_extNameBox.Text ?? "").Trim();
        var password = _extPwdBox.Text ?? "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            _extStatus.Text = "认证服务器地址无效，请填写 http(s) 地址。";
            return;
        }
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(password))
        {
            _extStatus.Text = "请填写用户名与密码。";
            return;
        }
        // TODO(frontend): 外置登录校验由 Zygote 账户服务提供。
        _extLoginBtn.IsEnabled = false;
        _extCancelBtn.IsVisible = true;
        _extStatus.Text = "TODO：第三方认证登录尚未接入后端。";
    }

    private void External_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        External_Click(sender, e);
        e.Handled = true;
    }

    private void OfflineName_TextChanged(object? sender, TextChangedEventArgs e) => RefreshOfflineState();

    private void Offline_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (_offlineAddBtn.IsEnabled) OfflineAdd_Click(sender, e);
        e.Handled = true;
    }

    private void OfflineAdd_Click(object? sender, RoutedEventArgs e)
    {
        var name = (_offlineNameBox.Text ?? "").Trim();
        if (!IsValidOfflineName(name)) return;
        // TODO(frontend): 离线账户写入由 Zygote 账户服务提供。
        Toast.Show($"TODO：添加离线账户 {name} 尚未接入后端。");
        RefreshOfflineState();
    }

    private void RefreshOfflineState()
    {
        var name = (_offlineNameBox.Text ?? "").Trim();
        var valid = IsValidOfflineName(name);
        _offlineAddBtn.IsEnabled = valid;
        _offlineTip.Text = string.IsNullOrEmpty(name) ? "玩家名长度为 3–16 位，只能包含字母、数字与下划线。"
            : valid ? "" : "玩家名长度为 3–16 位，只能包含字母、数字与下划线。";
    }

    private static bool IsValidOfflineName(string name) =>
        name.Length is >= 3 and <= 16 && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}
