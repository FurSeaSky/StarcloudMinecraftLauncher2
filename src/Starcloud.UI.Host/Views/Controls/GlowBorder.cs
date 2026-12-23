using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Starcloud.UI.Host.Views.Controls;

public sealed class GlowBorder : Border
{
    public static readonly StyledProperty<Control?> PointerSourceProperty =
        AvaloniaProperty.Register<GlowBorder, Control?>(nameof(PointerSource));

    public static readonly StyledProperty<Color> GlowColorProperty =
        AvaloniaProperty.Register<GlowBorder, Color>(nameof(GlowColor), Color.Parse("#48000000"));

    public static readonly StyledProperty<double> GlowRadiusProperty =
        AvaloniaProperty.Register<GlowBorder, double>(nameof(GlowRadius), 170d);

    private readonly GradientStop _core = new(Colors.Transparent, 0);
    private readonly GradientStop _mid = new(Colors.Transparent, .55);
    private readonly GradientStop _edge = new(Colors.Transparent, 1);
    private readonly RadialGradientBrush _brush;
    private Control? _subscribed;

    public GlowBorder()
    {
        _brush = new RadialGradientBrush
        {
            Center = new RelativePoint(.5, .5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(.5, .5, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(.5, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(.5, RelativeUnit.Relative),
        };
        _brush.GradientStops.Add(_core);
        _brush.GradientStops.Add(_mid);
        _brush.GradientStops.Add(_edge);
        BorderBrush = _brush;
        Opacity = 0;
    }

    public Control? PointerSource { get => GetValue(PointerSourceProperty); set => SetValue(PointerSourceProperty, value); }
    public Color GlowColor { get => GetValue(GlowColorProperty); set => SetValue(GlowColorProperty, value); }
    public double GlowRadius { get => GetValue(GlowRadiusProperty); set => SetValue(GlowRadiusProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PointerSourceProperty) Subscribe(change.GetNewValue<Control?>());
        if (change.Property == GlowColorProperty) Paint(_brush.Center);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe(PointerSource);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Subscribe(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Subscribe(Control? source)
    {
        if (ReferenceEquals(_subscribed, source)) return;
        if (_subscribed is not null)
        {
            _subscribed.PointerMoved -= OnPointerMoved;
            _subscribed.PointerExited -= OnPointerExited;
        }
        _subscribed = source;
        if (_subscribed is not null)
        {
            _subscribed.PointerMoved += OnPointerMoved;
            _subscribed.PointerExited += OnPointerExited;
        }
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var point = e.GetPosition(this);
        Paint(new RelativePoint(Math.Clamp(point.X / Bounds.Width, 0, 1), Math.Clamp(point.Y / Bounds.Height, 0, 1), RelativeUnit.Relative));
    }

    private void OnPointerExited(object? sender, PointerEventArgs e) => Opacity = 0;

    private void Paint(RelativePoint center)
    {
        _brush.Center = center;
        _brush.GradientOrigin = center;
        if (Bounds.Width > 0 && Bounds.Height > 0 && GlowRadius > 0)
        {
            _brush.RadiusX = new RelativeScalar(GlowRadius / Bounds.Width, RelativeUnit.Relative);
            _brush.RadiusY = new RelativeScalar(GlowRadius / Bounds.Height, RelativeUnit.Relative);
        }
        _core.Color = GlowColor;
        _mid.Color = Color.FromArgb((byte)(GlowColor.A * .55), GlowColor.R, GlowColor.G, GlowColor.B);
        _edge.Color = Color.FromArgb(0, GlowColor.R, GlowColor.G, GlowColor.B);
        Opacity = 1;
    }
}
