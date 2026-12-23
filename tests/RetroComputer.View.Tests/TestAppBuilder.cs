using Avalonia;
using Avalonia.Headless;
using RetroComputer.View;
using RetroComputer.View.Look;
using RetroComputer.View.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace RetroComputer.View.Tests;

/// <summary>
/// The real application with no window: headless, drawn by Skia so frames can be captured, with the game's
/// fonts and default font family given explicitly (Docs/research/test-packages-dotnet10.md, Avalonia #23023).
/// </summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .AfterSetup(builder => ((App)builder.Instance!).Time = Ui.Clock)
            .UseSkia()
            .WithGameFonts()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
