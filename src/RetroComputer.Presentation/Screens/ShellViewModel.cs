using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroComputer.Presentation.Screens;

/// <summary>The window's view model: it holds the screen shown and moves between screens.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly Action _quit;

    /// <param name="quit">Ends the application; the view supplies it.</param>
    public ShellViewModel(Action quit)
    {
        _quit = quit;
        CurrentScreen = MainMenu();
    }

    /// <summary>The screen the window shows.</summary>
    [ObservableProperty]
    public partial ScreenViewModel CurrentScreen { get; private set; }

    private MainMenuViewModel MainMenu() =>
        new(newCareer: () => CurrentScreen = new CareerViewModel(mainMenu: () => CurrentScreen = MainMenu()),
            quit: _quit);
}
