using Avalonia;
using Avalonia.Headless;
using Starcloud.UI.Host;

[assembly: AvaloniaTestApplication(typeof(Starcloud.UI.Host.Tests.TestAppBuilder))]

namespace Starcloud.UI.Host.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
