using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Screens;

/// <summary>The window's view model: it holds the screen shown and moves between screens.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly Action _quit;

    /// <param name="localizer">Translates the screens' texts.</param>
    /// <param name="quit">Ends the application; the view supplies it.</param>
    public ShellViewModel(Localizer localizer, Action quit)
    {
        _localizer = localizer;
        _quit = quit;
        CurrentScreen = MainMenu();
    }

    /// <summary>The screen the window shows.</summary>
    [ObservableProperty]
    public partial ScreenViewModel CurrentScreen { get; private set; }

    private MainMenuViewModel MainMenu() =>
        new(newCareer: () => CurrentScreen = new CareerViewModel(_localizer, mainMenu: () => CurrentScreen = MainMenu()),
            quit: _quit);
}
