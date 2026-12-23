using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Starcloud.UI.Host.Views.Controls;

public class ListSelectionBar : Border
{
    private const double BarOffsetX = 3;
    private static readonly TimeSpan SlideDuration = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(16);

    public static readonly StyledProperty<ListBox?> TargetProperty =
        AvaloniaProperty.Register<ListSelectionBar, ListBox?>(nameof(Target));

    public ListBox? Target { get => GetValue(TargetProperty); set => SetValue(TargetProperty, value); }

    private readonly TranslateTransform _offset = new();
    private ListBox? _hooked;
    private DispatcherTimer? _timer;
    private double _fromX, _fromY, _toX, _toY;
    private long _startedAt;

    public ListSelectionBar()
    {
        IsHitTestVisible = false;
        IsVisible = false;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        RenderTransform = _offset;
        RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Absolute);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != TargetProperty) return;
        if (_hooked is not null) Unhook(_hooked);
        _hooked = Target;
        if (_hooked is not null) Hook(_hooked);
        Sync(animate: false);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Dispatcher.UIThread.Post(() => Sync(animate: false), DispatcherPriority.Loaded);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Hide();
        base.OnDetachedFromVisualTree(e);
    }

    private void Hook(ListBox list)
    {
        list.SelectionChanged += OnSelectionChanged;
        list.SizeChanged += OnListSizeChanged;
        list.PropertyChanged += OnListPropertyChanged;
        list.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrollChanged);
    }

    private void Unhook(ListBox list)
    {
        list.SelectionChanged -= OnSelectionChanged;
        list.SizeChanged -= OnListSizeChanged;
        list.PropertyChanged -= OnListPropertyChanged;
        list.RemoveHandler(ScrollViewer.ScrollChangedEvent, OnScrollChanged);
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        Sync(animate: true);
        Dispatcher.UIThread.Post(() => Sync(animate: true), DispatcherPriority.Loaded);
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e) => Sync(animate: false);
    private void OnListSizeChanged(object? sender, SizeChangedEventArgs e) => Sync(animate: false);

    private void OnListPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ItemsControl.ItemsSourceProperty) Sync(animate: false);
    }

    private void Sync(bool animate)
    {
        if (Target is not { } list || Parent is not Visual parent || parent.Bounds.Height <= 0)
        {
            Hide();
            return;
        }
        var item = FindSelectedContainer(list);
        if (item is null) { Hide(); return; }
        var origin = item.TranslatePoint(new Point(0, 0), parent);
        if (origin is null) { Hide(); return; }
        var itemHeight = item.Bounds.Height;
        var barHeight = double.IsNaN(Height) ? 32 : Height;
        if (origin.Value.Y + itemHeight <= 0) { Hide(); return; }
        if (origin.Value.Y >= parent.Bounds.Height) { Hide(); return; }

        var x = origin.Value.X + BarOffsetX;
        var y = origin.Value.Y + (itemHeight - barHeight) / 2;
        var wasHidden = !IsVisible;
        IsVisible = true;
        if (!animate || wasHidden || Math.Abs(y - _offset.Y) > parent.Bounds.Height * 0.75) { Place(x, y); return; }
        if (Math.Abs(x - _offset.X) < 0.5 && Math.Abs(y - _offset.Y) < 0.5) return;
        StartSlide(x, y);
    }

    private static ListBoxItem? FindSelectedContainer(ListBox list)
    {
        if (list.SelectedIndex >= 0 && list.ContainerFromIndex(list.SelectedIndex) is ListBoxItem byIndex) return byIndex;
        foreach (var visual in list.GetVisualDescendants())
            if (visual is ListBoxItem { IsSelected: true } selected) return selected;
        return null;
    }

    private void Hide() { StopTimer(); IsVisible = false; }
    private void Place(double x, double y) { StopTimer(); _offset.X = x; _offset.Y = y; }

    private void StartSlide(double toX, double toY)
    {
        _fromX = _offset.X;
        _fromY = _offset.Y;
        _toX = toX;
        _toY = toY;
        _startedAt = Stopwatch.GetTimestamp();
        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = FrameInterval };
            _timer.Tick += OnFrame;
        }
        _timer.Start();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var elapsed = (Stopwatch.GetTimestamp() - _startedAt) * 1000.0 / Stopwatch.Frequency;
        var t = Math.Clamp(elapsed / SlideDuration.TotalMilliseconds, 0.0, 1.0);
        var eased = 1 - Math.Pow(1 - t, 3);
        _offset.X = _fromX + (_toX - _fromX) * eased;
        _offset.Y = _fromY + (_toY - _fromY) * eased;
        if (t < 1) return;
        _offset.X = _toX;
        _offset.Y = _toY;
        StopTimer();
    }

    private void StopTimer() { _timer?.Stop(); }
}
