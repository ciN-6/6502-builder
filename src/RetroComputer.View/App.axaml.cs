using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View;

public sealed partial class App : Application
{
    /// <summary>Translates every text of the view; <c>{l:T key}</c> binds to it.</summary>
    public Localizer Localizer { get; } = new();

    public override void Initialize()
    {
        // Mod loading does not exist yet: only the core mod's tables, shipped beside the executable.
        Localizer.AddModTables(Path.Combine(AppContext.BaseDirectory, "mods", "core"));
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = CreateMainWindow();

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The window, on the main menu.</summary>
    public MainWindow CreateMainWindow() => new() { DataContext = new ShellViewModel(Localizer, Quit) };

    private void Quit()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }
}
