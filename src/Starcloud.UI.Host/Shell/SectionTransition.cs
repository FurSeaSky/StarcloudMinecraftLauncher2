using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Stellaria.Controls.Animations;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Shell;

public static class SectionTransition
{
    public static async Task PlayAsync(Control? leaving, Control entering, bool forward)
    {
        var topLevel = TopLevel.GetTopLevel(entering);
        if (topLevel is null)
        {
            if (leaving is not null) leaving.IsVisible = false;
            Normalize(entering);
            entering.IsVisible = true;
            return;
        }

        if (leaving is not null)
        {
            leaving.IsVisible = true;
            var exit = MotionPresets.PageExit.With(
                direction: forward ? MotionDirection.FromTop : MotionDirection.FromBottom,
                distance: 24,
                duration: UiMotion.Scale(TimeSpan.FromMilliseconds(130)),
                fromOpacity: 0);
            await StellariaAnim.ExitAsync(leaving, exit);
            leaving.IsVisible = false;
        }

        Normalize(entering);
        entering.IsVisible = true;
        var enter = MotionPresets.PageEnter.With(
            direction: forward ? MotionDirection.FromBottom : MotionDirection.FromTop,
            distance: 24,
            duration: UiMotion.Scale(TimeSpan.FromMilliseconds(220)));
        await StellariaAnim.EnterAsync(entering, enter);
        Normalize(entering);
    }

    private static void Normalize(Control control)
    {
        control.Opacity = 1;
        control.RenderTransform = null;
    }
}
