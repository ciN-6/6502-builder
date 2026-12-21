using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// The screen the game opens on: the careers saved, "Continue" on the most recent, "New career", "Open save folder", "Quit".
/// </summary>
public sealed partial class MainMenuViewModel : ScreenViewModel
{
    private readonly Action _newCareer;
    private readonly Action _quit;
    private readonly Action? _openSaveFolder;

    /// <param name="newCareer">Starts a new career.</param>
    /// <param name="quit">Ends the application.</param>
    /// <param name="localizer">Translates the list of careers; with none, no career is listed.</param>
    /// <param name="careers">The careers saved, the most recent first, as the data folder lists them.</param>
    /// <param name="openCareer">Opens a saved career, by its id.</param>
    /// <param name="refusal">Why the career asked for last could not be opened, if it could not.</param>
    /// <param name="openSaveFolder">Opens the folder of saved careers; with none, the menu does not offer to.</param>
    public MainMenuViewModel(
        Action newCareer, Action quit, Localizer? localizer = null, IReadOnlyList<SavedCareer>? careers = null,
        Action<string>? openCareer = null, Message? refusal = null,
        Action? openSaveFolder = null)
    {
        _openSaveFolder = openSaveFolder;
        _newCareer = newCareer;
        _quit = quit;
        Careers = localizer is null
            ? []
            : [.. (careers ?? []).Select(career => new SavedCareerViewModel(localizer, career, openCareer ?? (_ => { })))];
        Refusal = refusal is null || localizer is null ? null : new MessageText(localizer, refusal);
    }

    /// <summary>The careers saved, the most recent first; those this game cannot open are listed last, and cannot be opened.</summary>
    public IReadOnlyList<SavedCareerViewModel> Careers { get; }

    /// <summary>Whether a saved career can be continued.</summary>
    public bool HasCareers => Careers.Count > 0;

    /// <summary>Why the career asked for could not be opened; <see langword="null"/> when nothing was refused.</summary>
    public MessageText? Refusal { get; }

    /// <summary>Whether a career was refused.</summary>
    public bool IsRefused => Refusal is not null;

    /// <summary>The most recently saved career this game can open, if any.</summary>
    private SavedCareerViewModel? MostRecent => Careers.FirstOrDefault(career => career.CanOpen);

    private bool CanContinue => MostRecent is not null;

    /// <summary>Opens the most recently saved career.</summary>
    [RelayCommand(CanExecute = nameof(CanContinue))]
    private void Continue() => MostRecent?.OpenCommand.Execute(null);

    [RelayCommand]
    private void NewCareer() => _newCareer();

    /// <summary>Whether the folder of saved careers can be opened.</summary>
    public bool CanOpenSaveFolder => _openSaveFolder is not null;

    /// <summary>Opens the folder of saved careers in the system's file explorer.</summary>
    [RelayCommand]
    private void OpenSaveFolder() => _openSaveFolder?.Invoke();

    [RelayCommand]
    private void Quit() => _quit();
}

/// <summary>A saved career in the main menu's list.</summary>
public sealed partial class SavedCareerViewModel : ObservableObject
{
    private readonly Action<string> _open;

    public SavedCareerViewModel(Localizer localizer, SavedCareer career, Action<string> open)
    {
        Id = career.Id;
        _open = open;
        Status = career.Status;
        var name = MessageArgument.Raw("career", career.Id);
        Text = new MessageText(localizer, career.Status switch
        {
            SavedCareerStatus.Ready => new Message(
                "core.ui.menu.career", name,
                MessageArgument.Raw("saved", career.SavedAt.ToLocalTime().ToString("g", localizer.Culture))),
            SavedCareerStatus.Newer => new Message("core.ui.menu.career-newer", name),
            _ => new Message("core.ui.menu.career-unreadable", name),
        });
    }

    /// <summary>The career's id, the name of its folder.</summary>
    public string Id { get; }

    /// <summary>Whether this game can open it.</summary>
    public SavedCareerStatus Status { get; }

    /// <summary>Its line in the list: its name and when it was saved, or why it cannot be opened.</summary>
    public MessageText Text { get; }

    public bool CanOpen => Status == SavedCareerStatus.Ready;

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private void Open() => _open(Id);
}
