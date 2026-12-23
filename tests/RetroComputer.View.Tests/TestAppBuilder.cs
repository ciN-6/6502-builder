using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using RetroComputer.View;
using RetroComputer.View.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace RetroComputer.View.Tests;

/// <summary>
/// The real application with no window: headless, drawn by Skia so frames can be captured, with the
/// default font family given explicitly (Docs/research/test-packages-dotnet10.md, Avalonia #23023).
/// </summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .AfterSetup(builder => ((App)builder.Instance!).Time = Ui.Clock)
            .UseSkia()
            .WithInterFont()
            .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
