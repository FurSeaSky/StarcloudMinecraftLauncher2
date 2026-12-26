using Avalonia.Controls;
using Avalonia.Layout;

namespace Starcloud.Dialog;

public sealed class Dialog
{
    /// <summary>
    /// 显示确认对话框。
    /// </summary>
    /// <returns>用户点击确定返回 true，否则返回 false。</returns>
    public Task<bool> ConfirmAsync(
        Window owner,
        string title,
        string message)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var window = new Window
        {
            Title = title,
            Width = 400,
            SizeToContent = SizeToContent.Height,
            MinHeight = 160,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var messageText = new TextBlock
        {
            Text = message,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };

        var confirmButton = new Button
        {
            Content = "确定",
            MinWidth = 80,
            IsDefault = true
        };

        var cancelButton = new Button
        {
            Content = "取消",
            MinWidth = 80,
            IsCancel = true
        };

        confirmButton.Click += (_, _) => window.Close(true);
        cancelButton.Click += (_, _) => window.Close(false);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children =
            {
                cancelButton,
                confirmButton
            }
        };

        window.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 24,
            Children =
            {
                messageText,
                buttons
            }
        };

        return window.ShowDialog<bool>(owner);
    }

    public Task<bool> MessageBox(
        Window owner,
        string title,
        string message)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var window = new Window
        {
            Title = title,
            Width = 400,
            SizeToContent = SizeToContent.Height,
            MinHeight = 160,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var messageText = new TextBlock
        {
            Text = message,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };

        var confirmButton = new Button
        {
            Content = "确定",
            MinWidth = 80,
            IsDefault = true
        };
        
        confirmButton.Click += (_, _) => window.Close(true);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children =
            {
                confirmButton
            }
        };

        window.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 24,
            Children =
            {
                messageText,
                buttons
            }
        };

        return window.ShowDialog<bool>(owner);
    }
}