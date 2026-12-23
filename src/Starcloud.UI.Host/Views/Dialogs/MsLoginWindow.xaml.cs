using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Controls;
using Stellaria.Controls.Controls;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views.Dialogs;

// TODO(frontend): 设备码登录由 Zygote 账户服务经前端 IPC 提供，当前设备码与授权状态为假数据。
public partial class MsLoginWindow : Window
{
    public sealed record DeviceCodeInfo(string UserCode, string VerificationUri, string Status);

    private readonly SelectableTextBlock _codeText;
    private readonly SelectableTextBlock _verificationUriText;
    private readonly Button _browserButton;
    private readonly Button _copyButton;
    private readonly ProgressRing _waitRing;
    private readonly TextBlock _statusText;
    private bool _completed;
    private string _verificationUri = "";

    public event Action? CancelRequested;

    public MsLoginWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _codeText = this.FindControl<SelectableTextBlock>("CodeText")!;
        _verificationUriText = this.FindControl<SelectableTextBlock>("VerificationUriText")!;
        _browserButton = this.FindControl<Button>("BrowserButton")!;
        _copyButton = this.FindControl<Button>("CopyButton")!;
        _waitRing = this.FindControl<ProgressRing>("WaitRing")!;
        _statusText = this.FindControl<TextBlock>("StatusText")!;
        WindowDecorations = WindowDecorations.None;
        Background = Avalonia.Media.Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        DialogDragHelper.Attach(this, _codeText);
        Closed += (_, _) =>
        {
            _waitRing.IsIndeterminate = false;
            if (!_completed) CancelRequested?.Invoke();
        };
    }

    public void SetChallenge(DeviceCodeInfo info)
    {
        if (!Uri.TryCreate(info.VerificationUri, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            _statusText.Text = "微软返回的验证网址无效。";
            return;
        }
        _verificationUri = info.VerificationUri;
        _codeText.Text = info.UserCode;
        _verificationUriText.Text = info.VerificationUri;
        _browserButton.IsEnabled = true;
        _copyButton.IsEnabled = true;
        _statusText.Text = string.IsNullOrWhiteSpace(info.Status) ? "请在浏览器中完成授权，正在等待微软确认…" : info.Status;
    }

    public void SetStatus(string status) => _statusText.Text = status;

    public void Complete()
    {
        _completed = true;
        Close();
    }

    private void Browser_Click(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_verificationUri)) return;
        _ = ShellHelper.CopyTextAsync(this, _codeText.Text ?? "");
        ShellHelper.OpenUri(_verificationUri);
    }

    private void Copy_Click(object? sender, RoutedEventArgs e) =>
        _ = ShellHelper.CopyTextAsync(this, _codeText.Text ?? "");

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close();
}
