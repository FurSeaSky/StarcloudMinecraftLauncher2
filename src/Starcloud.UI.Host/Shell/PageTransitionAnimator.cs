using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Stellaria.Controls.Animations;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Shell;

public enum PageTransitionKind
{
    Vertical,
    ContentIn,
    ContentOut,
}

public static class PageTransitionAnimator
{
    private static readonly TimeSpan ExitDuration = TimeSpan.FromMilliseconds(160);
    private static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(240);
    private static readonly TimeSpan ContentExitDuration = TimeSpan.FromMilliseconds(130);
    private static readonly TimeSpan ContentEnterDuration = TimeSpan.FromMilliseconds(320);
    private const double EnterTravel = 28;
    private const double ContentEnterTravel = 96;
    private const double ContentExitTravel = 24;

    private static readonly Easing ContentEnterEasing = EasingMath.CubicBezier(0.22, 0.61, 0.36, 1);
    private static readonly Easing VerticalExitEasing = EasingMath.Power(2, easeIn: true, easeOut: false);
    private static readonly Easing VerticalEnterEasing = EasingMath.Power(3, easeIn: false, easeOut: true);

    private static readonly ConditionalWeakTable<Control, TaskCompletionSource> Gates = new();

    private static readonly double Slowdown =
        double.TryParse(Environment.GetEnvironmentVariable("STARCLOUD_PAGE_ANIM_SLOWDOWN"),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var factor) && factor > 0 ? factor : 1;

    private static TimeSpan Scaled(TimeSpan duration) =>
        TimeSpan.FromTicks((long)(duration.Ticks * UiMotion.Speed * Slowdown));

    public static Task EntranceTaskFor(Control page) =>
        Gates.TryGetValue(page, out var gate) ? gate.Task : Task.CompletedTask;

    public static IDisposable? CaptureSnapshot(Window window, ContentControl host, Control? content) =>
        content is null ? null : TryCapture(window, host, content);

    public static void Play(Window window, ContentControl host, Control? oldContent, Control? newContent, bool forward,
        PageTransitionKind kind = PageTransitionKind.Vertical, IDisposable? preparedSnapshot = null)
    {
        var gate = newContent is null ? null : RegisterGate(newContent);
        var snapshot = preparedSnapshot as OverlaySnapshot
                       ?? (oldContent is null ? null : TryCapture(window, host, oldContent));
        if (!ReferenceEquals(snapshot, preparedSnapshot)) preparedSnapshot?.Dispose();
        host.Content = newContent;

        if (newContent is null || gate is null)
        {
            snapshot?.Dispose();
            return;
        }

        if (snapshot is null)
        {
            newContent.Opacity = 1;
            gate.TrySetResult();
            return;
        }

        newContent.Opacity = 0;
        _ = RunAsync(snapshot, newContent, forward, kind, gate);
    }

    private static TaskCompletionSource RegisterGate(Control page)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Gates.Remove(page);
        Gates.Add(page, gate);
        return gate;
    }

    private static async Task RunAsync(OverlaySnapshot snapshot, Control newContent, bool forward, PageTransitionKind kind, TaskCompletionSource gate)
    {
        var exitSpec = kind switch
        {
            PageTransitionKind.ContentIn => MotionPresets.PageExit.With(direction: MotionDirection.FromLeft, distance: ContentExitTravel, duration: Scaled(ContentExitDuration), fromOpacity: 0),
            PageTransitionKind.ContentOut => MotionPresets.PageExit.With(direction: MotionDirection.FromRight, distance: ContentExitTravel, duration: Scaled(ContentExitDuration), fromOpacity: 0),
            _ => MotionPresets.PageExit.With(direction: forward ? MotionDirection.FromTop : MotionDirection.FromBottom, distance: snapshot.Travel, duration: Scaled(ExitDuration), easing: VerticalExitEasing, fromOpacity: 1),
        };

        var enterSpec = kind switch
        {
            PageTransitionKind.ContentIn => MotionPresets.PageEnter.With(direction: MotionDirection.FromRight, distance: ContentEnterTravel, duration: Scaled(ContentEnterDuration), easing: ContentEnterEasing),
            PageTransitionKind.ContentOut => MotionPresets.PageEnter.With(direction: MotionDirection.FromLeft, distance: ContentEnterTravel, duration: Scaled(ContentEnterDuration), easing: ContentEnterEasing),
            _ => MotionPresets.PageEnter.With(direction: forward ? MotionDirection.FromBottom : MotionDirection.FromTop, distance: EnterTravel, duration: Scaled(EnterDuration), easing: VerticalEnterEasing),
        };

        try
        {
            if (kind is PageTransitionKind.ContentIn or PageTransitionKind.ContentOut)
                await Task.WhenAll(RunExitAsync(), RunEnterAsync()).ConfigureAwait(true);
            else
            {
                await RunExitAsync().ConfigureAwait(true);
                await RunEnterAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            newContent.Opacity = 1;
            gate.TrySetResult();
        }

        async Task RunExitAsync()
        {
            try
            {
                await StellariaAnim.ExitAsync(snapshot.Image, exitSpec).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[PageTransition] 旧页离场动画失败: {ex.Message}");
            }
            finally
            {
                snapshot.Dispose();
            }
        }

        async Task RunEnterAsync()
        {
            try
            {
                await StellariaAnim.EnterAsync(newContent, enterSpec).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[PageTransition] 新页入场动画失败: {ex.Message}");
            }
        }
    }

    private static OverlaySnapshot? TryCapture(Window window, ContentControl host, Control source)
    {
        try
        {
            if (!window.IsVisible) return null;
            var layer = OverlayLayer.GetOverlayLayer(window);
            if (layer is null) return null;

            var size = host.Bounds.Size;
            if (size.Width < 1 || size.Height < 1) size = source.Bounds.Size;
            if (size.Width < 1 || size.Height < 1) return null;

            var position = host.TranslatePoint(new Point(0, 0), layer);
            if (position is null) return null;

            var pixelSize = new PixelSize(
                Math.Max(1, (int)Math.Ceiling(size.Width)),
                Math.Max(1, (int)Math.Ceiling(size.Height)));
            var bitmap = new RenderTargetBitmap(pixelSize, new Vector(96, 96));

            var wasEnabled = host.IsEnabled;
            var previousBackground = host.Background;
            host.IsEnabled = true;
            host.Background = window.Background;
            var previousTextMode = TextOptions.GetTextRenderingMode(host);
            TextOptions.SetTextRenderingMode(host, TextRenderingMode.Antialias);
            try
            {
                bitmap.Render(host);
            }
            finally
            {
                TextOptions.SetTextRenderingMode(host, previousTextMode);
                host.Background = previousBackground;
                host.IsEnabled = wasEnabled;
            }

            var image = new Image
            {
                Source = bitmap,
                Width = size.Width,
                Height = size.Height,
                Stretch = Stretch.Fill,
                IsHitTestVisible = false,
            };

            var clipHost = new Border
            {
                Width = size.Width,
                Height = size.Height,
                ClipToBounds = true,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(position.Value.X, position.Value.Y, 0, 0),
                IsHitTestVisible = false,
                Child = image,
            };

            layer.Children.Add(clipHost);
            return new OverlaySnapshot(clipHost, image, bitmap, size.Height + 32);
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[PageTransition] 旧页快照失败，退化为瞬时切换: {ex.Message}");
            return null;
        }
    }

    private sealed class OverlaySnapshot : IDisposable
    {
        private readonly RenderTargetBitmap _bitmap;
        private bool _disposed;

        public OverlaySnapshot(Border host, Image image, RenderTargetBitmap bitmap, double travel)
        {
            Host = host;
            Image = image;
            _bitmap = bitmap;
            Travel = travel;
        }

        public Border Host { get; }
        public Image Image { get; }
        public double Travel { get; }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (Host.Parent is Panel { } layer) layer.Children.Remove(Host);
            Image.Source = null;
            _bitmap.Dispose();
        }
    }
}
