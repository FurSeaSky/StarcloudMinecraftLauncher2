using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views.Dialogs;

public sealed class ErrorDialog : ThemedDialog
{
    public bool RetryRequested { get; private set; }

    public static async Task<bool> ShowAsync(Window? owner, string title, string message, bool allowRetry = true)
    {
        var dialog = new ErrorDialog(title, message, allowRetry);
        await dialog.ShowAsync(owner);
        return dialog.RetryRequested;
    }

    public static async Task<bool> ShowMainAsync(string title, string message, bool allowRetry = true)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } main })
            return await ShowAsync(main, title, message, allowRetry);
        return false;
    }

    public static async Task<bool> ShowForAsync(Control anchor, string title, string message, bool allowRetry = true)
        => await ShowAsync(TopLevel.GetTopLevel(anchor) as Window, title, message, allowRetry);

    private ErrorDialog(string title, string message, bool allowRetry)
    {
        Title = title;
        PrimaryButtonText = allowRetry ? "重试" : null;
        CloseButtonText = "关闭";
        DefaultButton = allowRetry ? DialogButton.Primary : DialogButton.Close;
        MinWidth = 460;
        MaxWidth = 640;

        var detail = new TextBox
        {
            Text = message,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = 280,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            FontSize = 12,
        };
        var panel = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(24, 14, 24, 10),
            Children =
            {
                new TextBlock
                {
                    Text = "错误详情",
                    FontSize = 12,
                    Foreground = Application.Current?.FindResource("AppSecondaryTextBrush") as IBrush,
                },
                new ScrollViewer { Content = detail, MaxHeight = 280 },
            },
        };
        Content = panel;
        PrimaryButtonClick += (_, _) => RetryRequested = true;
    }
}
