using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View;

public sealed partial class App : Application
{
    /// <summary>The folder of mods beside the executable, where the build copies the core mod.</summary>
    public static string ModsFolder { get; } = Path.Combine(AppContext.BaseDirectory, "mods");

    /// <summary>Translates every text of the view; <c>{l:T key}</c> binds to it.</summary>
    public Localizer Localizer { get; } = new();

    /// <summary>The mods loaded at startup from <see cref="ModsFolder"/>: their parts and tech tree.</summary>
    public LoadedMods Mods { get; private set; } = null!;

    /// <summary>The techs' explanations in the mods loaded, read once at startup for their errors.</summary>
    public TechExplanations Explanations { get; private set; } = null!;

    public override void Initialize()
    {
        Mods = ModLoader.Load(ModsFolder);
        // Language files follow the load order: on a conflict, the last mod loaded wins.
        foreach (var mod in Mods.Mods)
            Localizer.AddModTables(mod.Folder);
        Explanations = TechExplanations.Load(Mods, Localizer);
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var logic = StartLogicThread();
            desktop.Exit += (_, _) => logic.Dispose();
            desktop.MainWindow = CreateMainWindow(logic);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The logic thread over the mods loaded, with no career until the player starts one.</summary>
    public LogicThread StartLogicThread() => new(Mods.Parts, career: null, techs: Mods.Techs);

    /// <summary>The window, on the main menu, talking to the logic thread through <paramref name="channels"/>; with none, commands go nowhere.</summary>
    public MainWindow CreateMainWindow(ILogicChannels? channels = null) =>
        new() { DataContext = new ShellViewModel(Localizer, Quit, channels, Mods.Parts, explanations: Explanations) };

    private void Quit()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }
}
