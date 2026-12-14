using CommunityToolkit.Mvvm.Input;

namespace RetroComputer.Presentation.Screens;

/// <summary>The screen the game opens on: start a new career, or quit.</summary>
public sealed partial class MainMenuViewModel(Action newCareer, Action quit) : ScreenViewModel
{
    [RelayCommand]
    private void NewCareer() => newCareer();

    [RelayCommand]
    private void Quit() => quit();
}
