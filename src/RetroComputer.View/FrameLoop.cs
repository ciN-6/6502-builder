using Avalonia.Controls;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View;

/// <summary>A control drawn by code that the frame loop hands the snapshot to directly, and moves on each frame.</summary>
public interface IFrameTarget
{
    /// <summary>A new snapshot of the career shown; the target keeps it no longer than this call.</summary>
    void OnSnapshot(Snapshot snapshot);

    /// <summary>Moves effects on by the real time since the previous frame, whatever the frame rate.</summary>
    void Advance(TimeSpan elapsed);
}

/// <summary>
/// The frame loop, on the UI thread, in step with the display (Docs/architecture.md, "The two loops"): each
/// frame, just before it is rendered, it drains the events into the <see cref="ShellViewModel"/>, takes the
/// latest snapshot and hands it to the shell and, directly, to the drawn controls, moves effects on by the
/// time elapsed, asks for the next snapshot, then for the next frame. While the window is minimised it asks
/// for no snapshot; the simulation goes on at its set speed.
/// </summary>
public sealed class FrameLoop
{
    private readonly Window _window;
    private readonly TimeProvider _time;
    private readonly List<IFrameTarget> _targets = [];
    private long? _lastFrame;
    private Action<TimeSpan>? _callback;

    /// <param name="window">The window whose frames it runs in.</param>
    /// <param name="time">The clock the effects move on by; the system's unless a test sets its own (<see cref="App.Time"/>).</param>
    public FrameLoop(Window window, TimeProvider time)
    {
        _window = window;
        _time = time;
    }

    /// <summary>How many frames it ran, for the tests.</summary>
    public long Frames { get; private set; }

    /// <summary>A drawn control shown in the window, from now on handed each snapshot.</summary>
    public void Add(IFrameTarget target) => _targets.Add(target);

    /// <summary>A drawn control taken out of the window.</summary>
    public void Remove(IFrameTarget target) => _targets.Remove(target);

    /// <summary>Starts asking for frames; does nothing if it runs already.</summary>
    public void Start()
    {
        if (_callback is not null)
            return;
        _lastFrame = null;
        Action<TimeSpan>? callback = null;
        callback = _ => OnFrame(callback!);
        _callback = callback;
        _window.RequestAnimationFrame(callback);
    }

    /// <summary>Stops: the frame already asked for does nothing.</summary>
    public void Stop() => _callback = null;

    private void OnFrame(Action<TimeSpan> callback)
    {
        if (callback != _callback)
            return;

        Frames++;
        var now = _time.GetTimestamp();
        var elapsed = _lastFrame is { } last ? _time.GetElapsedTime(last, now) : TimeSpan.Zero;
        _lastFrame = now;

        if (_window.DataContext is ShellViewModel shell)
        {
            shell.TakeEvents();
            if (shell.TryTakeSnapshot(out var snapshot))
            {
                foreach (var target in _targets)
                    target.OnSnapshot(snapshot);
            }

            foreach (var target in _targets)
                target.Advance(elapsed);

            if (_window.WindowState != WindowState.Minimized)
                shell.RequestSnapshot();
        }

        _window.RequestAnimationFrame(callback);
    }
}
