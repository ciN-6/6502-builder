using System.Diagnostics;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// A client standing where the view will: it talks to the real logic thread through the three channels
/// and nothing else, numbering its commands from 1.
/// </summary>
internal sealed class FakeClient : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly LogicThread _logic;
    private readonly LookClock? _clock;
    private long _nextCommand = 1;
    private ulong _lastSeed;

    public FakeClient(PartRegistry registry, Career career)
    {
        _logic = new LogicThread(registry, career, newSeed: NextSeed);
    }

    /// <summary>A client of a career played with the mods loaded: their parts and their tech tree.</summary>
    /// <param name="mods">The mods loaded.</param>
    /// <param name="career">The career played from the start; none until a command gives one.</param>
    /// <param name="data">Where careers are saved and opened from; none unless given.</param>
    /// <param name="timePerLook">
    /// How much time passes each time the client looks at a snapshot it waits on, and only then, so that however slow the
    /// machine is, no more simulated time goes by between two looks; the system's time unless given.
    /// </param>
    public FakeClient(LoadedMods mods, Career? career, DataFolder? data = null, TimeSpan? timePerLook = null)
    {
        _clock = timePerLook is { } step ? new LookClock(step) : null;
        _logic = new LogicThread(mods.Parts, career, time: _clock, techs: mods.Techs, data: data, newSeed: NextSeed);
    }

    /// <summary>
    /// The Seed of each power-on: 1, 2, 3 and so on, so that runs are reproducible. A random Seed let a bare CPU, with no ROM,
    /// land on STP or WAI and halt. Never constant: the logic loop draws again while the Seed repeats the last one.
    /// </summary>
    private ulong NextSeed() => ++_lastSeed;

    /// <summary>Every event taken so far, in order.</summary>
    public List<GameEvent> Events { get; } = [];

    /// <summary>Sends a command made with the next number, and returns that number.</summary>
    public long Send(Func<long, Command> command)
    {
        var id = _nextCommand++;
        _logic.Send(command(id));
        return id;
    }

    /// <summary>
    /// Asks for snapshots, as the view does once per frame, until one meets the condition, taking the
    /// events as they come. The snapshot is the client's until its next request.
    /// </summary>
    public Snapshot WaitFor(Func<Snapshot, bool> condition)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < Patience)
        {
            _logic.RequestSnapshot();
            Thread.Sleep(1);
            TakeEvents();
            if (!_logic.TryTakeSnapshot(out var snapshot))
                continue;
            if (condition(snapshot))
                return snapshot;
            _clock?.Advance();
        }
        throw new TimeoutException("The logic thread did not publish the snapshot waited for.");
    }

    /// <summary>Waits for a snapshot in which every command sent so far was applied.</summary>
    public Snapshot WaitForAllCommands(Func<Snapshot, bool>? condition = null) =>
        WaitFor(snapshot => snapshot.LastCommandId == _nextCommand - 1 && (condition?.Invoke(snapshot) ?? true));

    public void RequestSnapshot() => _logic.RequestSnapshot();

    public bool TryTakeSnapshot(out Snapshot? snapshot) => _logic.TryTakeSnapshot(out snapshot);

    public void TakeEvents()
    {
        while (_logic.TryTakeEvent(out var gameEvent))
            Events.Add(gameEvent);
    }

    public void Dispose() => _logic.Dispose();

    /// <summary>The value of a pin's net in a snapshot.</summary>
    public static NetValue ValueAtPin(Snapshot snapshot, int placedId, int pin)
    {
        foreach (var part in snapshot.Topology.Parts)
        {
            if (part.Part.Id != placedId) continue;
            var net = part.NetOfPin[pin - 1];
            return net < 0 ? NetValue.Z : snapshot.NetValues[net];
        }
        throw new ArgumentException($"No part {placedId} in the topology.", nameof(placedId));
    }

    /// <summary>A clock the client moves on by one step per look, read by the logic thread.</summary>
    private sealed class LookClock(TimeSpan step) : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Read(ref _ticks);

        public void Advance() => Interlocked.Add(ref _ticks, step.Ticks);
    }
}
