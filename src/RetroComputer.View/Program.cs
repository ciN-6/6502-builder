using Avalonia;
using RetroComputer.View.Look;

namespace RetroComputer.View;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithGameFonts()
            .LogToTrace();
}
