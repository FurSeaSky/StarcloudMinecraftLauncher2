using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Starcloud.UI.Host.Tests;

public sealed class ShellNavigationParityTests
{
    [AvaloniaFact]
    public void Navigation_expands_over_content_and_collapses_after_page_selection()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            window.UpdateLayout();
            var host = window.FindControl<ContentControl>("PageHost")!;
            var contentWidth = host.Bounds.Width;
            var pane = window.FindControl<Grid>("NavigationPane")!;
            var toggle = window.FindControl<Button>("NavigationToggle")!;
            Assert.False(window.IsNavigationPaneOpen);
            Assert.Equal(48, pane.Width);
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            pane.Transitions?.Clear();
            Assert.True(window.IsNavigationPaneOpen);
            Assert.Equal(232, pane.Width);
            Assert.True(window.FindControl<Border>("NavigationDismissLayer")!.IsVisible);
            Assert.Equal(contentWidth, host.Bounds.Width);
            Assert.Contains(pane.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "首页" && t.IsVisible);
            window.NavigateToPage("Versions");
            pane.Transitions?.Clear();
            Assert.False(window.IsNavigationPaneOpen);
            Assert.Equal(48, pane.Width);
            Assert.False(window.FindControl<Border>("NavigationDismissLayer")!.IsVisible);
            Assert.Equal("Versions", window.CurrentPage);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Dismiss_layer_closes_the_expanded_navigation_pane()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            window.UpdateLayout();
            var pane = window.FindControl<Grid>("NavigationPane")!;
            window.FindControl<Button>("NavigationToggle")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            pane.Transitions?.Clear();
            Assert.True(window.IsNavigationPaneOpen);
            var dismiss = window.FindControl<Border>("NavigationDismissLayer")!;
            dismiss.RaiseEvent(new Avalonia.Input.PointerPressedEventArgs(
                dismiss, new Avalonia.Input.Pointer(1, Avalonia.Input.PointerType.Touch, true), dismiss, default, 0,
                new Avalonia.Input.PointerPointProperties(), Avalonia.Input.KeyModifiers.None));
            pane.Transitions?.Clear();
            Assert.False(window.IsNavigationPaneOpen);
            Assert.Equal(48, pane.Width);
            Assert.False(dismiss.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Unknown_page_throws_argument_exception()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            Assert.Throws<ArgumentException>(() => window.NavigateToPage("NoSuchPage"));
        }
        finally { window.Close(); }
    }
}
