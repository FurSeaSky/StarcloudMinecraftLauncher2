using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Starcloud.UI.Host.Views.Controls;

public partial class BrandMark : UserControl
{
    public static readonly StyledProperty<bool> SmallProperty = AvaloniaProperty.Register<BrandMark, bool>(nameof(Small));

    public bool Small { get => GetValue(SmallProperty); set => SetValue(SmallProperty, value); }

    public BrandMark()
    {
        AvaloniaXamlLoader.Load(this);
        RefreshMark();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SmallProperty) RefreshMark();
    }

    private void RefreshMark()
    {
        if (this.FindControl<Viewbox>("FullMark") is { } full) full.IsVisible = !Small;
        if (this.FindControl<Viewbox>("SmallMark") is { } small) small.IsVisible = Small;
    }
}
