using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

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

    /// <summary>The number of the command that started the career shown; what came before belongs to another.</summary>
    private long _careerStart = long.MaxValue;

    /// <param name="localizer">Translates the screens' texts.</param>
    /// <param name="quit">Ends the application; the view supplies it.</param>
    /// <param name="channels">The three channels to the logic thread; with none, a career's commands go nowhere.</param>
    /// <param name="parts">The parts the game knows, from the mods loaded; none unless given.</param>
    /// <param name="time">The clock notices go by; the system's unless a test passes its own.</param>
    /// <param name="explanations">The techs' explanations, from the mods loaded; none unless given.</param>
    public ShellViewModel(
        Localizer localizer, Action quit, ILogicChannels? channels = null, PartRegistry? parts = null, TimeProvider? time = null,
        TechExplanations? explanations = null)
    {
        _localizer = localizer;
        _quit = quit;
        _channels = ViewChannels.Of(channels ?? NoLogic.Instance);
        _parts = parts ?? new PartRegistry();
        _time = time;
        _explanations = explanations;
        CurrentScreen = MainMenu();
    }

    /// <summary>The screen the window shows.</summary>
    [ObservableProperty]
    public partial ScreenViewModel CurrentScreen { get; private set; }

    // ---- The frame loop's side. ----

    /// <summary>Takes every event waiting, in order, and hands those of the career shown to it.</summary>
    public void TakeEvents()
    {
        while (_channels.TryTakeEvent(out var gameEvent))
        {
            if (CurrentScreen is not CareerViewModel career)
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

    private MainMenuViewModel MainMenu() => new(newCareer: NewCareer, quit: _quit);

    /// <summary>Starts a new career on the logic thread and shows it; its screen follows it once the command is applied.</summary>
    private void NewCareer()
    {
        _careerStart = _channels.Send(id => new NewCareer(id));
        CurrentScreen = new CareerViewModel(
            _localizer, mainMenu: () => CurrentScreen = MainMenu(), _time, _channels, _parts, explanations: _explanations);
    }
}
