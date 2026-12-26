using Avalonia;
using Avalonia.Markup.Xaml;

namespace Starcloud.Plugin.UI.Front;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }
}