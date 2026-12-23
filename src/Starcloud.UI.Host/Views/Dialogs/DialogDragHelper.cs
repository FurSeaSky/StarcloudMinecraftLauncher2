using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Starcloud.UI.Host.Views.Dialogs;

internal static class DialogDragHelper
{
    public static void Attach(Window window, Control handle)
    {
        var active = false;
        PixelPoint startPosition = default;
        PixelPoint startScreen = default;

        handle.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(window).Properties.IsLeftButtonPressed) return;
            active = true;
            startPosition = window.Position;
            startScreen = window.PointToScreen(e.GetPosition(window));
            e.Pointer.Capture(handle);
            e.Handled = true;
        };
        handle.PointerMoved += (_, e) =>
        {
            if (!active) return;
            var now = window.PointToScreen(e.GetPosition(window));
            window.Position = new PixelPoint(startPosition.X + (now.X - startScreen.X), startPosition.Y + (now.Y - startScreen.Y));
            e.Handled = true;
        };
        handle.PointerReleased += (_, e) =>
        {
            if (!active) return;
            active = false;
            e.Pointer.Capture(null);
            e.Handled = true;
        };
        handle.PointerCaptureLost += (_, _) => active = false;
    }
}
