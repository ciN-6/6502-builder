using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// What the window shows as a whole: the main menu, or a career. Each kind maps to its view through an
/// explicit <c>DataTemplate</c> in the view's <c>App.axaml</c>.
/// </summary>
public abstract class ScreenViewModel : ObservableObject;
