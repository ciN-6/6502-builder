using Avalonia;
using Avalonia.Headless;
using Avalonia.Platform;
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
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false,
                // Skia's own order, as a real window's surface is. The headless default is RGBA, which converts the whole
                // window pixel by pixel at every render, several times the cost of drawing it.
                FrameBufferFormat = PixelFormat.Bgra8888,
                // The tests tick the render timer themselves. The headless one also runs on the wall clock, 60 times a
                // second: a render longer than that left it due again before the jobs ran out, so they rendered twice.
                Fps = 1,
            });
}
