using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;

namespace RetroComputer.View;

public sealed partial class App : Application
{
    /// <summary>The folder of mods beside the executable, where the build copies the core mod.</summary>
    public static string ModsFolder { get; } = Path.Combine(AppContext.BaseDirectory, "mods");

    /// <summary>
    /// The per-user folder the game keeps its careers and settings in, <c>&lt;data&gt;/</c>: the application data
    /// folder of the user, under the game's name.
    /// </summary>
    public static string UserDataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "6502-builder");

    /// <summary>Translates every text of the view; <c>{l:T key}</c> binds to it.</summary>
    public Localizer Localizer { get; } = new();

    /// <summary>The mods loaded at startup from <see cref="ModsFolder"/>: their parts and tech tree.</summary>
    public LoadedMods Mods { get; private set; } = null!;

    /// <summary>The clock the game goes by, for the notices it shows; the system's unless a test sets its own.</summary>
    public TimeProvider Time { get; set; } = TimeProvider.System;

    /// <summary>The techs' explanations in the mods loaded, read once at startup for their errors.</summary>
    public TechExplanations Explanations { get; private set; } = null!;

    /// <summary>The parts' datasheet texts in the mods loaded, read once at startup for their errors.</summary>
    public PartDatasheets Datasheets { get; private set; } = null!;

    /// <summary>The sketches in the mods loaded, read once at startup.</summary>
    public Sketches Sketches { get; private set; } = Sketches.None;

    /// <summary>One brush per role, coloured by the player's Palette; every view paints with them.</summary>
    public PaletteBrushes Brushes { get; private set; } = null!;

    public override void Initialize()
    {
        Mods = ModLoader.Load(ModsFolder);
        // Language files follow the load order: on a conflict, the last mod loaded wins.
        foreach (var mod in Mods.Mods)
            Localizer.AddModTables(mod.Folder);
        Explanations = TechExplanations.Load(Mods, Localizer);
        Datasheets = PartDatasheets.Load(Mods, Localizer);
        Sketches = Sketches.Load(Mods);
        AvaloniaXamlLoader.Load(this);
        Brushes = new PaletteBrushes(Resources, Palettes.Default);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (SmokeTest.IsRequested(desktop.Args))
                StartSmokeTest(desktop);
            else
                StartGame(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void StartGame(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var data = new DataFolder(UserDataFolder);
        var settings = ApplySettings(data);
        var logic = StartLogicThread(data, settings.SaveInterval);
        // Quitting stops the logic thread, which cuts the power and saves the career played.
        desktop.Exit += (_, _) => logic.Dispose();
        desktop.MainWindow = CreateMainWindow(logic, data);
    }

    /// <summary>The CI's smoke test of the published executable: with no data folder, nothing is read or saved.</summary>
    private void StartSmokeTest(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var logic = StartLogicThread();
        desktop.Exit += (_, _) => logic.Dispose();
        desktop.MainWindow = CreateMainWindow(logic);
        SmokeTest.QuitOnceOpened(desktop.MainWindow, Mods, Console.Error, desktop.Shutdown);
    }

    /// <summary>
    /// The logic thread over the mods loaded, with no career until the player starts or opens one, saving careers to
    /// <paramref name="data"/>; with none, nothing is saved.
    /// </summary>
    public LogicThread StartLogicThread(DataFolder? data = null, TimeSpan? saveInterval = null) =>
        new(Mods.Parts, career: null, techs: Mods.Techs, data: data, saveInterval: saveInterval);

    /// <summary>
    /// The window, on the main menu, talking to the logic thread through <paramref name="channels"/>; with none,
    /// commands go nowhere. The menu lists the careers saved in <paramref name="data"/>, if given.
    /// </summary>
    /// <param name="openFolder">Shows a folder in the file explorer; the system's own unless a test passes another.</param>
    public MainWindow CreateMainWindow(
        ILogicChannels? channels = null, DataFolder? data = null, Action<string>? openFolder = null)
    {
        var window = new MainWindow();
        var shell = new ShellViewModel(
            Localizer, Quit, channels, Mods.Parts, explanations: Explanations, data: data, techs: Mods.Techs, sketches: Sketches, time: Time,
            openFolder: openFolder ?? (path => OpenInFileExplorer(window, path)), datasheets: Datasheets);
        // The player's Palette, from the settings, and every change of it, shown at once.
        Brushes.Apply(shell.Palette.Current);
        shell.Palette.Changed += (_, _) => Brushes.Apply(shell.Palette.Current);
        // The player's Display, from the settings, and every change of it.
        void ShowDisplay() =>
            window.WindowState = shell.Display.Current.IsFullScreen ? WindowState.FullScreen : WindowState.Normal;
        ShowDisplay();
        shell.Display.Changed += (_, _) => ShowDisplay();
        window.DataContext = shell;
        return window;
    }

    /// <summary>Opens <paramref name="path"/> with the system's launcher, without waiting; a failure is silent.</summary>
    private static async void OpenInFileExplorer(TopLevel window, string path)
    {
        try
        {
            await window.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
        }
        catch (Exception)
        {
            // Nothing to open it with: the game goes on.
        }
    }

    /// <summary>
    /// Reads the player's settings from <paramref name="data"/> and applies the language; the settings are saved
    /// again whenever the language changes.
    /// </summary>
    public GameSettings ApplySettings(DataFolder data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var settings = data.LoadSettings();
        try
        {
            _ = CultureInfo.GetCultureInfo(settings.Language);
            Localizer.Language = settings.Language;
        }
        catch (CultureNotFoundException)
        {
            // A language this system does not know: the default stays.
        }

        Localizer.LanguageChanged += (_, _) =>
        {
            // Read again, so that the zooms saved since are not written over.
            settings = data.LoadSettings() with { Language = Localizer.Language };
            data.SaveSettings(settings);
        };
        return settings;
    }

    private void Quit()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }
}
