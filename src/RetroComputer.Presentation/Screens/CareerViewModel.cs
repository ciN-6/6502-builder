using CommunityToolkit.Mvvm.Input;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// The one screen of a career (ADR-0011): the workbench on screen, a fixed top bar and four drawers.
/// Empty for now, apart from the top bar's way back to the main menu.
/// </summary>
public sealed partial class CareerViewModel(Action mainMenu) : ScreenViewModel
{
    [RelayCommand]
    private void MainMenu() => mainMenu();
}
