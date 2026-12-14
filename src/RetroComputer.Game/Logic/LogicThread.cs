using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Persistence;

namespace RetroComputer.Game.Logic;

/// <summary>
/// The logic thread: a plain thread running the rules layer and the simulation together (ADR-0007),
/// slice after slice, paced on the simulation speed. The view talks to it through the three channels and
/// nothing else: <see cref="Send"/> commands, <see cref="RequestSnapshot"/> and
/// <see cref="TryTakeSnapshot"/>, <see cref="TryTakeEvent"/>.
/// </summary>
public sealed class LogicThread : ILogicChannels, IDisposable
{
    private readonly LogicLoop _loop;
    private readonly Thread _thread;
    private volatile bool _stopping;

    /// <summary>Starts the logic thread, on a career or, as the game starts, on none until a <see cref="NewCareer"/> command.</summary>
    /// <param name="registry">The parts the build may hold; only read from now on.</param>
    /// <param name="career">The career, which only the logic thread touches from now on; <see langword="null"/> for none yet.</param>
    /// <param name="time">The real clock the simulation speed is kept against; the system's unless a test passes its own.</param>
    /// <param name="newSeed">Draws a new seed at power-on; random unless a test passes its own.</param>
    /// <param name="techs">The tech tree; none unless given.</param>
    /// <param name="newCareer">Makes the career a <see cref="NewCareer"/> command starts; an empty one unless a test passes its own.</param>
    /// <param name="data">Where careers are saved and opened from; with none, nothing is saved and no career opens.</param>
    /// <param name="saveInterval">How often a career that changed is saved; every two minutes unless given.</param>
    public LogicThread(
        PartRegistry registry, Career? career, TimeProvider? time = null, Func<ulong>? newSeed = null, TechTree? techs = null,
        Func<Career>? newCareer = null, DataFolder? data = null, TimeSpan? saveInterval = null)
    {
        _loop = new LogicLoop(registry, career, time, newSeed, techs, newCareer, data, saveInterval);
        _thread = new Thread(Run) { IsBackground = true, Name = "Logic" };
        _thread.Start();
    }

    /// <summary>Queues a command, applied between two slices of simulation.</summary>
    public void Send(Command command) => _loop.Send(command);

    /// <summary>Asks for a snapshot, published at the end of the current slice.</summary>
    public void RequestSnapshot() => _loop.RequestSnapshot();

    /// <summary>Takes the latest snapshot published since the last call, if any; it stays the caller's until its next call.</summary>
    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot) => _loop.TryTakeSnapshot(out snapshot);

    /// <summary>Takes the oldest event not yet taken, if any.</summary>
    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _loop.TryTakeEvent(out gameEvent);

    /// <summary>
    /// Stops the thread after its current slice and waits for it: quitting cuts the power, and the career played
    /// is saved if it changed.
    /// </summary>
    public void Dispose()
    {
        if (_stopping) return;
        _stopping = true;
        _loop.Wake.Set();
        _thread.Join();
        _loop.Wake.Dispose();
    }

    private void Run()
    {
        while (!_stopping)
        {
            var wait = _loop.RunSlice();
            if (wait != TimeSpan.Zero && !_stopping)
                _loop.Wake.WaitOne(wait);
        }
        _loop.Quit();
    }
}
