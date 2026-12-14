using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// Drives a <see cref="LogicLoop"/> slice by slice on the test's thread, with a clock moved by hand, through
/// its three channels: commands numbered from 1, snapshots, events.
/// </summary>
internal sealed class LoopDriver
{
    public const int Board = 1;

    private long _nextCommand = 1;

    private readonly Career? _career;

    public LoopDriver(
        Career? career = null, Func<ulong>? newSeed = null, TechTree? techs = null, DataFolder? data = null, TimeSpan? saveInterval = null)
    {
        _career = career ?? TestParts.Career();
        Loop = new LogicLoop(TestParts.Registry(), _career, Clock, newSeed, techs, data: data, saveInterval: saveInterval);
    }

    private LoopDriver(TechTree? techs, Func<Career> newCareer, DataFolder? data, Func<ulong>? newSeed)
    {
        Loop = new LogicLoop(TestParts.Registry(), career: null, Clock, newSeed, techs, newCareer, data);
    }

    /// <summary>A loop started as the game starts, with no career until a <see cref="NewCareer"/> or <see cref="OpenCareer"/> command gives one.</summary>
    public static LoopDriver WithoutCareer(
        TechTree? techs = null, Func<Career>? newCareer = null, DataFolder? data = null, Func<ulong>? newSeed = null) =>
        new(techs, newCareer ?? TestParts.Career, data, newSeed);

    public ManualClock Clock { get; } = new();

    /// <summary>The career the loop was started on.</summary>
    public Career Career => _career ?? throw new InvalidOperationException("The loop was started with no career.");

    public LogicLoop Loop { get; }

    /// <summary>Sends a command made with the next number, and returns that number.</summary>
    public long Send(Func<long, Command> command)
    {
        var id = _nextCommand++;
        Loop.Send(command(id));
        return id;
    }

    /// <summary>Moves real time on by one slice's worth, runs a slice and returns the snapshot it published.</summary>
    public Snapshot Slice(TimeSpan? realTime = null)
    {
        Clock.Advance(realTime ?? TimeSpan.FromMilliseconds(4));
        Loop.RequestSnapshot();
        Loop.RunSlice();
        Assert.True(Loop.TryTakeSnapshot(out var snapshot));
        return snapshot;
    }

    /// <summary>Every event told so far, taken.</summary>
    public List<GameEvent> Events()
    {
        var events = new List<GameEvent>();
        while (Loop.TryTakeEvent(out var gameEvent))
            events.Add(gameEvent);
        return events;
    }

    /// <summary>
    /// The board, a part driving its strip a high, and an inverter from strip a to strip b, which goes low.
    /// Ids: board 1, high 2, inverter 3.
    /// </summary>
    public void PlaceInverterCircuit()
    {
        Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, new WorkbenchPoint(0, 0)));
        Send(id => new PlacePart(id, 2, TestParts.High.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        Send(id => new PlacePart(id, 3, TestParts.Inverter.Id, null, default, [new(1, Board, "a2"), new(2, Board, "b1")]));
    }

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

    public static CircuitPoint Hole(string hole) => CircuitPoint.AtHole(Board, hole);
}
