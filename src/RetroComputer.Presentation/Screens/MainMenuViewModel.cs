using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Look;

namespace RetroComputer.Presentation.Screens;

/// <summary>The pages of the main menu.</summary>
public enum MenuPage
{
    /// <summary>Continue, New career, Careers, Options, Quit.</summary>
    Main,

    /// <summary>The careers saved, "Open save folder", "Back".</summary>
    Careers,

    /// <summary>Palette, Display, "Back".</summary>
    Options,
}

/// <summary>One line of a page of the main menu: what it says, whether it can be chosen, and what choosing it does.</summary>
public sealed partial class MenuRowViewModel : ObservableObject
{
    private readonly Action _activate;

    public MenuRowViewModel(string id, MessageText label, Action activate, bool isEnabled = true, bool inList = false)
    {
        Id = id;
        Label = label;
        _activate = activate;
        IsEnabled = isEnabled;
        InList = inList;
    }

    /// <summary>What the row is: <c>continue</c>, <c>careers</c>, <c>palette</c>, <c>career:&lt;id&gt;</c>, <c>back</c>...</summary>
    public string Id { get; }

    /// <summary>What it says.</summary>
    public MessageText Label { get; }

    /// <summary>The value of an option, after the label; <see langword="null"/> for the other rows.</summary>
    [ObservableProperty]
    public partial MessageText? Value { get; internal set; }

    /// <summary>The Palette whose colours the row shows, for the Palette option; <see langword="null"/> for the other rows.</summary>
    [ObservableProperty]
    public partial string? PaletteId { get; internal set; }

    /// <summary>Whether it can be chosen; a career that cannot be opened is shown, in the disabled colours, with its reason.</summary>
    public bool IsEnabled { get; }

    /// <summary>Whether it belongs to the list that scrolls, as a career does.</summary>
    public bool InList { get; }

    /// <summary>Whether the arrow is before it, and its colours are inverted.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; internal set; }

    /// <summary>Does what the row says, if it can be chosen.</summary>
    public void Activate()
    {
        if (IsEnabled)
            _activate();
    }
}

/// <summary>
/// The screen the game opens on, in three pages: the menu (Continue on the most recent career, New career, Careers, Options,
/// Quit), the careers saved with "Open save folder", and the options (Palette, Display). One row has the arrow; the keys and
/// the pointer move it, and going back from a page returns to the row that opened it.
/// </summary>
public sealed partial class MainMenuViewModel : ScreenViewModel
{
    private readonly Action _newCareer;
    private readonly Action _quit;
    private readonly Action? _openSaveFolder;
    private readonly Localizer? _localizer;
    private readonly PaletteSetting _palette;
    private readonly DisplaySetting _display;
    private MenuPage _page;
    private IReadOnlyList<MenuRowViewModel> _rows = [];
    private string _openedFrom = "new-career";

    /// <param name="newCareer">Starts a new career.</param>
    /// <param name="quit">Ends the application.</param>
    /// <param name="localizer">Translates the menu and the list of careers; with none, no row is listed.</param>
    /// <param name="careers">The careers saved, the most recent first, as the data folder lists them.</param>
    /// <param name="openCareer">Opens a saved career, by its id.</param>
    /// <param name="refusal">Why the career asked for last could not be opened, if it could not.</param>
    /// <param name="openSaveFolder">Opens the folder of saved careers; with none, the Careers page does not offer to.</param>
    /// <param name="palette">The player's Palette, which Options offers; the default one unless given.</param>
    /// <param name="display">The player's Display, which Options offers; the window unless given.</param>
    public MainMenuViewModel(
        Action newCareer, Action quit, Localizer? localizer = null, IReadOnlyList<SavedCareer>? careers = null,
        Action<string>? openCareer = null, Message? refusal = null,
        Action? openSaveFolder = null, PaletteSetting? palette = null, DisplaySetting? display = null)
    {
        _openSaveFolder = openSaveFolder;
        _newCareer = newCareer;
        _quit = quit;
        _localizer = localizer;
        _palette = palette ?? new PaletteSetting();
        _display = display ?? new DisplaySetting();
        Careers = localizer is null
            ? []
            : [.. (careers ?? []).Select(career => new SavedCareerViewModel(localizer, career, openCareer ?? (_ => { })))];
        Refusal = refusal is null || localizer is null ? null : new MessageText(localizer, refusal);
        ShowPage(MenuPage.Main, null);
    }

    /// <summary>The careers saved, the most recent first; those this game cannot open are listed last, and cannot be opened.</summary>
    public IReadOnlyList<SavedCareerViewModel> Careers { get; }

    /// <summary>Whether a saved career can be continued.</summary>
    public bool HasCareers => Careers.Count > 0;

    /// <summary>Why the career asked for could not be opened; <see langword="null"/> when nothing was refused.</summary>
    public MessageText? Refusal { get; }

    /// <summary>Whether a career was refused.</summary>
    public bool IsRefused => Refusal is not null;

    /// <summary>The page shown.</summary>
    public MenuPage Page
    {
        get => _page;
        private set => SetProperty(ref _page, value);
    }

    /// <summary>The rows of the page, top to bottom.</summary>
    public IReadOnlyList<MenuRowViewModel> Rows
    {
        get => _rows;
        private set
        {
            if (SetProperty(ref _rows, value))
            {
                OnPropertyChanged(nameof(ListRows));
                OnPropertyChanged(nameof(ActionRows));
            }
        }
    }

    /// <summary>The rows that scroll when they are too many: the careers.</summary>
    public IEnumerable<MenuRowViewModel> ListRows => Rows.Where(row => row.InList);

    /// <summary>The rows that stay in place.</summary>
    public IEnumerable<MenuRowViewModel> ActionRows => Rows.Where(row => !row.InList);

    /// <summary>The row with the arrow.</summary>
    public MenuRowViewModel SelectedRow => Rows.FirstOrDefault(row => row.IsSelected) ?? Rows[0];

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

    // ---- Pages and the arrow. ----

    /// <summary>Shows a page, the arrow on its first row that can be chosen.</summary>
    public void OpenPage(MenuPage page)
    {
        _openedFrom = page switch { MenuPage.Careers => "careers", MenuPage.Options => "options", _ => "new-career" };
        ShowPage(page, null);
    }

    /// <summary>Goes back: from a page to the menu, the arrow on the row that opened it; the menu has nowhere to go back to.</summary>
    public void Back()
    {
        if (Page != MenuPage.Main)
            ShowPage(MenuPage.Main, _openedFrom);
    }

    /// <summary>Moves the arrow by <paramref name="steps"/> rows that can be chosen, stopping at the first and the last.</summary>
    public void MoveSelection(int steps)
    {
        var index = Rows.ToList().IndexOf(SelectedRow);
        var direction = Math.Sign(steps);
        for (var remaining = Math.Abs(steps); remaining > 0; remaining--)
        {
            var next = index + direction;
            while (next >= 0 && next < Rows.Count && !Rows[next].IsEnabled)
                next += direction;
            if (next < 0 || next >= Rows.Count)
                break;
            index = next;
        }

        Select(Rows[index]);
    }

    /// <summary>Puts the arrow before <paramref name="row"/>, if it can be chosen.</summary>
    public void Select(MenuRowViewModel row)
    {
        if (!row.IsEnabled || !Rows.Contains(row))
            return;
        foreach (var other in Rows)
            other.IsSelected = other == row;
    }

    /// <summary>Does what the row with the arrow says.</summary>
    public void ActivateSelected() => SelectedRow.Activate();

    private void ShowPage(MenuPage page, string? selectId)
    {
        var rows = page switch
        {
            MenuPage.Careers => CareerRows(),
            MenuPage.Options => OptionRows(),
            _ => MainRows(),
        };
        Page = page;
        Rows = rows;
        Select(rows.FirstOrDefault(row => row.Id == selectId && row.IsEnabled) ?? rows.First(row => row.IsEnabled));
    }

    private MessageText Text(string key) => new(_localizer!, new Message(key));

    private List<MenuRowViewModel> MainRows()
    {
        if (_localizer is null)
            return [new("new-career", new MessageText(new Localizer(), new Message("core.ui.menu.new-career")), _newCareer)];
        var rows = new List<MenuRowViewModel>();
        if (HasCareers)
            rows.Add(new("continue", Text("core.ui.menu.continue"), Continue, CanContinue));
        rows.Add(new("new-career", Text("core.ui.menu.new-career"), _newCareer));
        rows.Add(new("careers", Text("core.ui.menu.careers"), () => OpenPage(MenuPage.Careers)));
        rows.Add(new("options", Text("core.ui.menu.options"), () => OpenPage(MenuPage.Options)));
        rows.Add(new("quit", Text("core.ui.menu.quit"), _quit));
        return rows;
    }

    private List<MenuRowViewModel> CareerRows()
    {
        var rows = Careers
            .Select(career => new MenuRowViewModel(
                "career:" + career.Id, career.Text, () => career.OpenCommand.Execute(null), career.CanOpen, inList: true))
            .ToList();
        if (_openSaveFolder is not null)
            rows.Add(new("open-folder", Text("core.ui.menu.open-save-folder"), _openSaveFolder));
        rows.Add(new("back", Text("core.ui.menu.back"), Back));
        return rows;
    }

    private List<MenuRowViewModel> OptionRows()
    {
        var palette = new MenuRowViewModel("palette", Text("core.ui.menu.palette"), _palette.Next);
        void ShowPalette()
        {
            palette.Value = new MessageText(_localizer!, new Message(_palette.Current.NameKey));
            palette.PaletteId = _palette.Current.Id;
        }

        ShowPalette();
        _palette.Changed += (_, _) => ShowPalette();
        var display = new MenuRowViewModel("display", Text("core.ui.menu.display"), _display.Next);
        void ShowDisplay() => display.Value = new MessageText(_localizer!, new Message(_display.Current.NameKey));
        ShowDisplay();
        _display.Changed += (_, _) => ShowDisplay();
        return [palette, display, new("back", Text("core.ui.menu.back"), Back)];
    }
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
