using RetroComputer.Presentation.Drawers;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// The window's view model: it holds the screen shown and moves between screens. The frame loop drains the
/// events into it and hands it the latest snapshot, which it passes on to the career shown.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly Action _quit;
    private readonly ViewChannels _channels;
    private readonly PartRegistry _parts;
    private readonly TimeProvider? _time;
    private readonly TechExplanations? _explanations;
    private readonly PartDatasheets? _datasheets;
    private readonly DataFolder? _data;
    private readonly PanelZooms _zooms;
    private readonly PaletteSetting _palette;
    private readonly DisplaySetting _display;
    private readonly TechTree? _techs;
    private readonly Sketches? _sketches;
    private readonly Action<string>? _openFolder;

    /// <summary>The number of the command that started the career shown; what came before belongs to another.</summary>
    private long _careerStart = long.MaxValue;

    /// <summary>The number of the command opening a saved career, until the logic thread answers it.</summary>
    private long _opening;

    /// <param name="localizer">Translates the screens' texts.</param>
    /// <param name="quit">Ends the application; the view supplies it.</param>
    /// <param name="channels">The three channels to the logic thread; with none, a career's commands go nowhere.</param>
    /// <param name="parts">The parts the game knows, from the mods loaded; none unless given.</param>
    /// <param name="time">The clock notices go by; the system's unless a test passes its own.</param>
    /// <param name="data">Where the careers are saved, which the main menu lists; with none, it lists none.</param>
    /// <param name="explanations">The techs' explanations, from the mods loaded; none unless given.</param>
    /// <param name="datasheets">The parts' datasheet texts, from the mods loaded; none unless given.</param>
    /// <param name="techs">The tech tree, from the mods loaded, whose techs open panels; none unless given.</param>
    /// <param name="sketches">The sketches of the mods loaded, which instruments' faces show; none unless given.</param>
    /// <param name="openFolder">Shows a folder, by its full path, in the system's file explorer; the view supplies it.</param>
    public ShellViewModel(
        Localizer localizer, Action quit, ILogicChannels? channels = null, PartRegistry? parts = null, TimeProvider? time = null,
        DataFolder? data = null, TechExplanations? explanations = null, TechTree? techs = null, Sketches? sketches = null,
        Action<string>? openFolder = null, PartDatasheets? datasheets = null)
    {
        _datasheets = datasheets;
        _openFolder = openFolder;
        _techs = techs;
        _sketches = sketches;
        _localizer = localizer;
        _quit = quit;
        _channels = ViewChannels.Of(channels ?? NoLogic.Instance);
        _parts = parts ?? new PartRegistry();
        _time = time;
        _explanations = explanations;
        _data = data;
        _zooms = new PanelZooms(data?.LoadSettings().PanelZooms);
        var settings = data?.LoadSettings();
        _palette = new PaletteSetting(settings?.Palette);
        _display = new DisplaySetting(settings?.Display);
        if (data is not null)
        {
            // The language is saved elsewhere with the same file: read the settings as they are now, change only the zooms.
            _zooms.Changed += (_, _) => data.SaveSettings(data.LoadSettings() with { PanelZooms = _zooms.ToDictionary() });
            _palette.Changed += (_, _) => data.SaveSettings(data.LoadSettings() with { Palette = _palette.Current.Id });
            _display.Changed += (_, _) => data.SaveSettings(data.LoadSettings() with { Display = _display.Current.Id });
        }
        CurrentScreen = MainMenu();
    }

    /// <summary>The player's Palette: the list, the one shown and the next; the main menu's Options offer it.</summary>
    public PaletteSetting Palette => _palette;

    /// <summary>The player's Display, full screen or a window; the main menu's Options offer it and the window follows it.</summary>
    public DisplaySetting Display => _display;

    /// <summary>The screen the window shows.</summary>
    [ObservableProperty]
    public partial ScreenViewModel CurrentScreen { get; private set; }

    // ---- The frame loop's side. ----

    /// <summary>Takes every event waiting, in order, and hands those of the career shown to it.</summary>
    public void TakeEvents()
    {
        (CurrentScreen as CareerViewModel)?.BeginEvents();
        while (_channels.TryTakeEvent(out var gameEvent))
        {
            if (CurrentScreen is not CareerViewModel career)
                continue;
            if (gameEvent is Rejected refused && refused.CommandId == _opening)
            {
                // The career asked for cannot be opened: back to the menu, which says why.
                _opening = 0;
                _careerStart = long.MaxValue;
                CurrentScreen = MainMenu(new Message(refused.MessageKey, [.. refused.Arguments.Select(WorkbenchViewModel.ToMessageArgument)]));
                continue;
            }
            if (gameEvent is CareerOpened opened && opened.CommandId == _opening)
                _opening = 0;
            else if (gameEvent is CareerOpened)
                continue;
            if (gameEvent is Rejected rejected && rejected.CommandId < _careerStart)
                continue;
            career.OnEvent(gameEvent);
        }
    }

    /// <summary>
    /// Takes the latest snapshot, if one arrived, and hands it to the career shown. Only a snapshot of that
    /// career is returned, for the drawn controls; it is the caller's until the next call.
    /// </summary>
    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        if (!_channels.TryTakeSnapshot(out snapshot) || CurrentScreen is not CareerViewModel career
            || snapshot.LastCommandId < _careerStart)
        {
            snapshot = null;
            return false;
        }

        career.OnSnapshot(snapshot);
        return true;
    }

    /// <summary>Asks for the next snapshot, once a frame.</summary>
    public void RequestSnapshot() => _channels.RequestSnapshot();

    // ---- Screens. ----

    /// <summary>The main menu, listing the careers saved, and saying why the last one asked for was refused, if it was.</summary>
    private MainMenuViewModel MainMenu(Message? refusal = null) =>
        new(NewCareer, _quit, _localizer, _data?.ListCareers() ?? [], OpenCareer, refusal,
            _data is not null && _openFolder is not null ? OpenSaveFolder : null, _palette, _display);

    /// <summary>Opens the folder of saved careers, made first for a player who has saved none yet.</summary>
    private void OpenSaveFolder()
    {
        var folder = Path.GetFullPath(_data!.SavesFolder);
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        _openFolder!(folder);
    }

    /// <summary>Starts a new career on the logic thread and shows it; its screen follows it once the command is applied.</summary>
    private void NewCareer()
    {
        _careerStart = _channels.Send(id => new NewCareer(id));
        _opening = 0;
        ShowCareer();
    }

    /// <summary>
    /// Opens a saved career on the logic thread and shows it, with every workbench switched off; its screen follows
    /// it once the command is applied. If the logic thread refuses it, the main menu comes back and says why.
    /// </summary>
    private void OpenCareer(string careerId)
    {
        _careerStart = _opening = _channels.Send(id => new OpenCareer(id, careerId));
        ShowCareer();
    }

    private void ShowCareer() =>
        CurrentScreen = new CareerViewModel(
            _localizer, mainMenu: () => CurrentScreen = MainMenu(), _time, _channels, _parts, explanations: _explanations,
            techs: _techs, sketches: _sketches, datasheets: _datasheets, zooms: _zooms);
}
