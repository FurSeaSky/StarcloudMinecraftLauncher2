using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.Rendering.Composition;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Shell;

public static class ContextMenuMotion
{
    private static readonly TimeSpan Travel = TimeSpan.FromMilliseconds(170);
    private static readonly string StartTransform = TransformOperations.Parse("translateY(-8px)").ToString();
    private const string EmptyTransform = "none";
    private const double Distance = 8;

    public static readonly AttachedProperty<bool> AnimateProperty =
        AvaloniaProperty.RegisterAttached<ContextMenu, bool>("Animate", typeof(ContextMenuMotion), defaultValue: false);

    static ContextMenuMotion()
    {
        AnimateProperty.Changed.AddClassHandler<ContextMenu>((menu, e) => OnAnimateChanged(menu, e));
    }

    public static void SetAnimate(ContextMenu menu, bool value) => menu.SetValue(AnimateProperty, value);
    public static bool GetAnimate(ContextMenu menu) => menu.GetValue(AnimateProperty);

    private static void OnAnimateChanged(ContextMenu menu, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            menu.Opened += OnOpened;
            menu.Closed += OnClosed;
        }
        else
        {
            menu.Opened -= OnOpened;
            menu.Closed -= OnClosed;
        }
    }

    private static bool IsEnabled => AppServices.Instance.Settings.UiMotionLevel is "lite" or "balanced" or "full" or "";

    private static void OnOpened(object? sender, EventArgs e)
    {
        if (sender is not ContextMenu menu) return;
        menu.Transitions = null;
        if (!IsEnabled)
        {
            menu.Opacity = 1;
            menu.RenderTransform = null;
            return;
        }

        menu.Opacity = 0;
        menu.RenderTransform = TransformOperations.Parse($"translateY(-{Distance}px)");
        var duration = UiMotion.Scale(Travel);
        menu.Transitions =
        [
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = duration, Easing = new CubicEaseOut() },
            new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = duration, Easing = new CubicEaseOut() },
        ];
        menu.Opacity = 1;
        menu.RenderTransform = TransformOperations.Parse(EmptyTransform);
    }

    private static void OnClosed(object? sender, EventArgs e)
    {
        if (sender is not ContextMenu menu) return;
        menu.Transitions = null;
        menu.Opacity = 1;
        menu.RenderTransform = null;
    }
}
