using System.ComponentModel;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>Navigation between screens, on the view models alone.</summary>
public sealed class NavigationTests
{
    [Fact]
    public void The_shell_starts_on_the_main_menu()
    {
        var shell = new ShellViewModel(new Localizer(), quit: () => { });

        Assert.IsType<MainMenuViewModel>(shell.CurrentScreen);
    }

    [Fact]
    public void New_career_goes_from_the_main_menu_to_a_career_and_main_menu_comes_back()
    {
        var shell = new ShellViewModel(new Localizer(), quit: () => { });
        var changes = new List<string?>();
        ((INotifyPropertyChanged)shell).PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        ((MainMenuViewModel)shell.CurrentScreen).NewCareerCommand.Execute(null);
        var career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);

        career.MainMenuCommand.Execute(null);
        Assert.IsType<MainMenuViewModel>(shell.CurrentScreen);

        Assert.Equal([nameof(ShellViewModel.CurrentScreen), nameof(ShellViewModel.CurrentScreen)], changes);
    }

    [Fact]
    public void Quit_from_the_main_menu_asks_the_application_to_quit()
    {
        var quits = 0;
        var shell = new ShellViewModel(new Localizer(), quit: () => quits++);

        ((MainMenuViewModel)shell.CurrentScreen).QuitCommand.Execute(null);

        Assert.Equal(1, quits);
    }
}
