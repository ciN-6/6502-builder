using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;

namespace RetroComputer.View.Tests;

/// <summary>
/// The logic thread, run by the test instead of by a thread: a real <see cref="LogicLoop"/> over the mods loaded, paced on
/// <see cref="Ui.Clock"/>, which only the frames of <see cref="Ui.Until"/> move, each frame running one slice at a time on
/// the test's thread. A test never waits for the logic to catch up, so a condition is reached after the same simulated
/// time on a slow runner as on a fast one.
/// </summary>
internal sealed class SteppedLogic : ILogicChannels, IDisposable
{
    /// <summary>The logic started and not yet disposed, which <see cref="StepAll"/> steps.</summary>
    private static readonly List<SteppedLogic> Running = [];

    private readonly LogicLoop _loop;

    public SteppedLogic(DataFolder? data = null, TimeSpan? saveInterval = null, Func<ulong>? newSeed = null)
    {
        var mods = Ui.CurrentApp.Mods;
        _loop = new LogicLoop(mods.Parts, career: null, Ui.Clock, newSeed, techs: mods.Techs, data: data, saveInterval: saveInterval);
        Running.Add(this);
    }

    /// <summary>One slice of simulated time, <see cref="LogicLoop.SliceNanoseconds"/>.</summary>
    public static TimeSpan SliceTime { get; } = TimeSpan.FromTicks(LogicLoop.SliceNanoseconds / 100);

    /// <summary>The slices run between two frames: 64 ms, a few frames of a display at 60 Hz, so a wait costs few frames.</summary>
    public const int SlicesPerFrame = 16;

    /// <summary>The simulated time of one frame.</summary>
    public static TimeSpan FrameTime { get; } = SliceTime * SlicesPerFrame;

    /// <summary>Moves the clock on by one frame, a slice at a time, each slice run by every logic running.</summary>
    public static void StepAll()
    {
        for (var slice = 0; slice < SlicesPerFrame; slice++)
        {
            Ui.Clock.Advance(SliceTime);
            foreach (var logic in Running.ToArray())
                logic._loop.RunSlice();
        }
    }

    public void Send(Command command) => _loop.Send(command);

    public void RequestSnapshot() => _loop.RequestSnapshot();

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot) => _loop.TryTakeSnapshot(out snapshot);

    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _loop.TryTakeEvent(out gameEvent);

    /// <summary>Quits as the game does: the commands already sent are applied, the power is cut, the career played is saved if it changed.</summary>
    public void Dispose()
    {
        if (!Running.Remove(this)) return;
        _loop.Quit();
    }
}
