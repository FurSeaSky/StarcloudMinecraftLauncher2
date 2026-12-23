using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 账户会话与登录流程由 Zygote 账户服务经前端 IPC 提供，当前均为假数据。
public partial class AccountsPage : UserControl
{
    private readonly AccountsPageModel _model = new();
    private readonly ContentControl _pageHost;
    private readonly Grid _scLoginDialog;
    private readonly Grid _skinHintDialog;
    private readonly TextBlock _scUserCodeText;
    private readonly Button _scCopyCodeBtn;
    private readonly Button _scOpenBrowserBtn;
    private readonly TextBlock _scLoginStatusText;
    private readonly TextBlock _scLoginError;
    private readonly ProgressBar _scLoginProgress;

    private const string FakeScUserCode = "SCID-0000";

    public AccountsPage()
    {
        AvaloniaXamlLoader.Load(this);
        _pageHost = this.FindControl<ContentControl>("AccountPageHost")!;
        _scLoginDialog = this.FindControl<Grid>("ScLoginDialog")!;
        _skinHintDialog = this.FindControl<Grid>("SkinHintDialog")!;
        _scUserCodeText = this.FindControl<TextBlock>("ScUserCodeText")!;
        _scCopyCodeBtn = this.FindControl<Button>("ScCopyCodeBtn")!;
        _scOpenBrowserBtn = this.FindControl<Button>("ScOpenBrowserBtn")!;
        _scLoginStatusText = this.FindControl<TextBlock>("ScLoginStatusText")!;
        _scLoginError = this.FindControl<TextBlock>("ScLoginError")!;
        _scLoginProgress = this.FindControl<ProgressBar>("ScLoginProgress")!;
        DataContext = _model;
        Loaded += (_, _) =>
        {
            if (AppServices.Instance.Settings.AccountSkinHintShown) _skinHintDialog.IsVisible = false;
            else
            {
                _skinHintDialog.IsVisible = true;
                AppServices.Instance.Settings.AccountSkinHintShown = true;
            }
        };
    }

    private void Account_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.Tag is not string uuid) return;
        var row = _model.Rows.FirstOrDefault(r => r.Uuid == uuid);
        if (row is null) return;
        var detail = new AccountDetailPage();
        detail.Open(row);
        _pageHost.Content = detail;
    }

    private void AddAccount_Click(object? sender, RoutedEventArgs e) => _pageHost.Content = new AccountAddPage();

    private void SetDefault_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.Tag is not string uuid) return;
        // TODO(frontend): 首选账户持久化由 Zygote 账户服务提供。
        Toast.Show($"TODO：设为首选账户 {uuid} 尚未接入后端（假数据）。");
    }

    private void ScLogin_Click(object? sender, RoutedEventArgs e)
    {
        // TODO(frontend): Starcloud ID 设备码登录由 Zygote 账户服务发起。
        _scLoginDialog.IsVisible = true;
        _scUserCodeText.Text = FakeScUserCode;
        _scCopyCodeBtn.IsEnabled = true;
        _scOpenBrowserBtn.IsEnabled = true;
        _scLoginError.Text = "";
        _scLoginProgress.IsVisible = true;
        _scLoginStatusText.Text = "TODO：Starcloud ID 登录尚未接入后端（当前为假设备码）。";
    }

    private void CopyScCode_Click(object? sender, RoutedEventArgs e) => _ = ShellHelper.CopyTextAsync(this, FakeScUserCode);

    private void OpenScBrowser_Click(object? sender, RoutedEventArgs e) =>
        ShellHelper.OpenUri("https://starcloudfur.cn/device");

    private void SubmitScLogin_Click(object? sender, RoutedEventArgs e)
    {
        _scLoginError.Text = "TODO：提交授权尚未接入后端。";
    }

    private void ScRegister_Click(object? sender, RoutedEventArgs e) => ShellHelper.OpenUri("https://starcloudfur.cn/register");

    private void CancelScLogin_Click(object? sender, RoutedEventArgs e)
    {
        _scLoginDialog.IsVisible = false;
        _scLoginProgress.IsVisible = false;
    }

    private void ScLogout_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：退出 Starcloud ID 尚未接入后端（假数据）。");

    private void DismissSkinHint_Click(object? sender, RoutedEventArgs e) => _skinHintDialog.IsVisible = false;
}
