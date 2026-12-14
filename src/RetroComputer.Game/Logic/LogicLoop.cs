using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Logic;

/// <summary>
/// The rules layer and the simulation of the workbench on screen, behind the three channels: commands in,
/// snapshots and events out. <see cref="LogicThread"/> runs it on the logic thread; a test may run its
/// slices itself. Only the channels may be used from another thread.
/// </summary>
/// <remarks>
/// Each slice: apply the queued commands; simulate at most <see cref="SliceNanoseconds"/> of simulated
/// time, as much as the simulation speed owes since the last slice; publish a snapshot if one was asked
/// for. Powered on with no command, a slice allocates nothing: allocation happens only when the build
/// changes, when the power is switched, and when an event is told.
/// </remarks>
public sealed class LogicLoop : ILogicChannels
{
    /// <summary>The most simulated time one slice runs: 4 ms.</summary>
    public const long SliceNanoseconds = 4_000_000;

    /// <summary>The highest simulation speed in M1: real time.</summary>
    public const double MaxSimulationSpeed = 1;

    /// <summary>Behind by more than this much real time, the simulation drops what it owes and tells it.</summary>
    private static readonly TimeSpan LateThreshold = TimeSpan.FromMilliseconds(250);

    /// <summary>How long the achieved simulation speed is measured over.</summary>
    private static readonly TimeSpan SpeedWindow = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan ShortestWait = TimeSpan.FromMilliseconds(1);

    private readonly ConcurrentQueue<Command> _commands = new();
    private readonly ConcurrentQueue<GameEvent> _events = new();
    private readonly TripleBuffer<Snapshot> _snapshots = new(() => new Snapshot());
    private int _snapshotRequested;

    private readonly PartRegistry _registry;
    private readonly TechTree _techs;
    private readonly Func<Career> _newCareer;
    private Career? _career;
    private readonly TimeProvider _time;
    private readonly Func<ulong> _newSeed;
    private readonly Dictionary<int, IChip?> _chips = [];

    private long _lastCommandId;
    private long _sequence;
    private bool _buildChanged;
    private bool _careerChanged;
    private Topology _topology = Topology.Empty;
    private CareerSummary _careerSummary;
    private int _streakProgress;

    private SimulationEngine? _engine;
    private ulong _seed;
    private bool _hasSeed;
    private long[] _timeAtOneAtSnapshot = [];
    private long _simulatedTimeAtSnapshot;

    private long _paceStart;
    private long _paceStartSimulatedTime;
    private bool _late;
    private long _speedWindowStart;
    private long _speedWindowSimulatedTime;
    private double _achievedSpeed;

    /// <param name="registry">The parts the build may hold; only read from now on.</param>
    /// <param name="career">
    /// The career, which only the logic thread touches from now on; <see langword="null"/> as the game starts,
    /// until a <see cref="NewCareer"/> command makes one, every other command being refused meanwhile.
    /// </param>
    /// <param name="time">The real clock the simulation speed is kept against; the system's unless a test passes its own.</param>
    /// <param name="newSeed">Draws a new seed at power-on; random unless a test passes its own.</param>
    /// <param name="techs">The tech tree; none unless given. Every tech whose unlock conditions are met, those with none first of all, unlocks as the loop takes a career.</param>
    /// <param name="newCareer">Makes the career a <see cref="NewCareer"/> command starts; an empty one unless a test passes its own.</param>
    public LogicLoop(
        PartRegistry registry, Career? career, TimeProvider? time = null, Func<ulong>? newSeed = null, TechTree? techs = null,
        Func<Career>? newCareer = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _techs = techs ?? TechTree.Empty;
        _time = time ?? TimeProvider.System;
        _newSeed = newSeed ?? (() => (ulong)Random.Shared.NextInt64(long.MinValue, long.MaxValue));
        _newCareer = newCareer ?? (() => new Career());
        _careerSummary = CareerSummary.None;
        if (career is not null)
            Take(career);
    }

    /// <summary>The simulation speed asked for: real time, the ceiling of M1.</summary>
    public double TargetSpeed => MaxSimulationSpeed;

    /// <summary>Set when a command arrives or a snapshot is asked for, to wake the logic thread.</summary>
    internal AutoResetEvent Wake { get; } = new(false);

    /// <summary>The career played; commands that need one are refused before.</summary>
    private Career PlayedCareer => _career ?? throw new InvalidOperationException("No career is played.");

    private Build Build => PlayedCareer.MainWorkbench.Build;

    // ---- The three channels: the only members other threads may use. ----

    /// <summary>Queues a command, applied before the next slice.</summary>
    public void Send(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Enqueue(command);
        Wake.Set();
    }

    /// <summary>Asks for a snapshot, published at the end of the current slice.</summary>
    public void RequestSnapshot()
    {
        Volatile.Write(ref _snapshotRequested, 1);
        Wake.Set();
    }

    /// <summary>
    /// Takes the latest snapshot published since the last call, if any. It stays the caller's until its
    /// next call, no longer.
    /// </summary>
    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        var taken = _snapshots.TryRead(out var read);
        snapshot = taken ? read : null;
        return taken;
    }

    /// <summary>Takes the oldest event not yet taken, if any.</summary>
    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _events.TryDequeue(out gameEvent);

    // ---- The loop, on the logic thread. ----

    /// <summary>
    /// Runs one slice: applies the queued commands, simulates what the simulation speed owes (at most
    /// <see cref="SliceNanoseconds"/>), publishes a snapshot if one was asked for.
    /// </summary>
    /// <returns>How long the logic thread may wait for a command or a request before the next slice; <see cref="Timeout.InfiniteTimeSpan"/> while switched off.</returns>
    public TimeSpan RunSlice()
    {
        ApplyCommands();

        var wait = Timeout.InfiniteTimeSpan;
        if (_engine is not null)
            wait = Simulate();

        if (Interlocked.Exchange(ref _snapshotRequested, 0) == 1)
            Publish();

        return wait;
    }

    private TimeSpan Simulate()
    {
        var engine = _engine!;
        var now = _time.GetTimestamp();
        var elapsed = _time.GetElapsedTime(_paceStart, now);
        var owed = NanosecondsOf(elapsed) - (engine.Now - _paceStartSimulatedTime);
        if (owed > NanosecondsOf(LateThreshold))
        {
            if (!_late)
            {
                _late = true;
                _events.Enqueue(new SimulationLate(TargetSpeed));
            }
            _paceStart = now;
            _paceStartSimulatedTime = engine.Now;
            owed = SliceNanoseconds;
        }
        else if (owed <= SliceNanoseconds)
        {
            _late = false;
        }

        var slice = Math.Clamp(owed, 0, SliceNanoseconds);
        if (slice > 0)
            engine.Advance(slice);
        TakeReports();

        if (_time.GetElapsedTime(_speedWindowStart, now) >= SpeedWindow && _engine is not null)
        {
            var window = _time.GetElapsedTime(_speedWindowStart, now);
            _achievedSpeed = (engine.Now - _speedWindowSimulatedTime) / (window.TotalSeconds * 1e9);
            _speedWindowStart = now;
            _speedWindowSimulatedTime = engine.Now;
        }

        if (_engine is null) return Timeout.InfiniteTimeSpan;
        var stillOwed = owed - slice;
        if (stillOwed >= SliceNanoseconds) return TimeSpan.Zero;
        var untilNextSlice = TimeSpan.FromTicks((long)((SliceNanoseconds - stillOwed) / (100 * TargetSpeed)));
        return untilNextSlice < ShortestWait ? ShortestWait : untilNextSlice;
    }

    private long NanosecondsOf(TimeSpan real) => (long)(real.Ticks * 100 * TargetSpeed);

    /// <summary>Turns the engine's reports into events; a part's exception switches the workbench off.</summary>
    private void TakeReports()
    {
        var engine = _engine!;
        PartFault? fault = null;
        foreach (var report in engine.Reports)
        {
            if (report.Kind == SimulationReportKind.ShortCircuit)
                _events.Enqueue(new ShortCircuit(report.Time, report.PartId, report.Pin));
            else if (report.Fault is not null)
                fault = report.Fault;
        }
        engine.ClearReports();

        if (fault is not null)
        {
            _events.Enqueue(new PartExceptionThrown(fault.ModId, fault.PartDataId, fault.PartId, fault.Exception));
            PowerOff();
        }
    }

    // ---- Commands. ----

    private void ApplyCommands()
    {
        while (_commands.TryDequeue(out var command))
        {
            Apply(command);
            _lastCommandId = command.Id;
        }

        if (_buildChanged)
        {
            _buildChanged = false;
            BreakStreak();
            Recompile();
        }
        if (_careerChanged)
        {
            _careerChanged = false;
            _careerSummary = CareerSummary.Of(PlayedCareer, _careerSummary.Version + 1);
        }
    }

    private void Apply(Command command)
    {
        if (command is NewCareer)
        {
            Take(_newCareer());
            return;
        }
        if (_career is null)
        {
            Reject(command, RejectionKeys.NoCareer);
            return;
        }

        switch (command)
        {
            case PlacePart place: Place(place); break;
            case RemovePart remove: Remove(remove); break;
            case AddWire wire: Add(wire); break;
            case RemoveWire remove: Remove(remove); break;
            case SetPower power: SetPower(power); break;
            case SetControl control: Set(control); break;
            default: throw new ArgumentException($"Unknown command: {command.GetType().Name}.", nameof(command));
        }
    }

    private void Place(PlacePart command)
    {
        if (!CanTakeNewPart(command, command.PlacedId, command.PartId, command.Grade, out var registered)) return;

        var pins = command.PlantedPins ?? [];
        var planted = new HashSet<int>();
        var holes = new HashSet<(int, string)>();
        foreach (var pin in pins)
        {
            if (pin.Pin < 1 || pin.Pin > registered.Data.Pins.Count)
            {
                Reject(command, RejectionKeys.NoSuchPin, EventArgument.Integer("pin", pin.Pin));
                return;
            }
            if (!planted.Add(pin.Pin))
            {
                Reject(command, RejectionKeys.PinPlantedTwice, EventArgument.Integer("pin", pin.Pin));
                return;
            }
            if (!holes.Add((pin.HolderId, pin.Hole)))
            {
                Reject(command, RejectionKeys.HoleOccupied, EventArgument.Raw("hole", pin.Hole));
                return;
            }
            if (!CheckFreeHole(command, pin.HolderId, pin.Hole)) return;
        }

        PlayedCareer.Inventory.TryTake(command.PartId);
        Build.Add(new PlacedPart(command.PlacedId, command.PartId, command.Grade, command.Position, [.. pins]));
        if (_engine is not null)
            _chips[command.PlacedId] = registered.CreateChip();
        _buildChanged = _careerChanged = true;
        PartPlaced(command.PartId);
    }

    private void Add(AddWire command)
    {
        if (!CanTakeNewPart(command, command.PlacedId, command.PartId, command.Grade, out _)) return;
        if (command.From == command.To)
        {
            Reject(command, RejectionKeys.WireEndsTogether);
            return;
        }
        if (!CheckWireEnd(command, command.From) || !CheckWireEnd(command, command.To)) return;

        PlayedCareer.Inventory.TryTake(command.PartId);
        Build.Add(new PlacedWire(command.PlacedId, command.PartId, command.Grade, command.From, command.To, [.. command.Bends ?? []]));
        _buildChanged = _careerChanged = true;
        PartPlaced(command.PartId);
    }

    /// <summary>
    /// Takes a career to play, in place of the one played if any, which is switched off and dropped: its build
    /// is drawn no more, its seed cannot be replayed, and techs whose unlock conditions it meets unlock.
    /// </summary>
    private void Take(Career career)
    {
        var replacing = _career is not null;
        PowerOff();
        _career = career;
        _chips.Clear();
        _seed = 0;
        _hasSeed = false;
        _buildChanged = false;
        UnlockReadyTechs();
        _careerChanged = false;
        _careerSummary = CareerSummary.Of(career, _careerSummary.Version + 1);
        if (replacing || Build.PartCount > 0 || Build.WireCount > 0)
            Recompile();
    }

    /// <summary>A part placed on the workbench on screen, the main build's, may meet unlock conditions.</summary>
    private void PartPlaced(string partId)
    {
        PlayedCareer.PartPlaced(PlayedCareer.MainWorkbench, partId, _techs);
        UnlockReadyTechs();
    }

    /// <summary>Unlocks every tech whose unlock conditions are met, and tells the view.</summary>
    private void UnlockReadyTechs()
    {
        foreach (var tech in PlayedCareer.UnlockReadyTechs(_techs))
        {
            _events.Enqueue(new TechUnlocked(tech.Id, tech.NameKey));
            _careerChanged = true;
        }
    }

    private void Remove(RemovePart command)
    {
        if (!Build.TryGetPart(command.PlacedId, out var part))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", command.PlacedId));
            return;
        }
        if (!Build.IsFree(part.Id))
        {
            Reject(command, RejectionKeys.PartNotFree, PartName(part.PartId));
            return;
        }

        Build.RemovePart(part.Id);
        _chips.Remove(part.Id);
        // Every part is intact until parts can burn out: it goes back to the inventory.
        PlayedCareer.Inventory.Add(part.PartId);
        _buildChanged = _careerChanged = true;
    }

    private void Remove(RemoveWire command)
    {
        if (!Build.TryGetWire(command.PlacedId, out var wire))
        {
            Reject(command, RejectionKeys.NoSuchWire, EventArgument.Integer("id", command.PlacedId));
            return;
        }

        Build.RemoveWire(wire.Id);
        PlayedCareer.Inventory.Add(wire.PartId);
        _buildChanged = _careerChanged = true;
    }

    private void SetPower(SetPower command)
    {
        if (!command.On)
        {
            PowerOff();
            return;
        }
        if (_engine is not null) return;
        if (command.ReplaySameSeed && !_hasSeed)
        {
            Reject(command, RejectionKeys.NoSeedToReplay);
            return;
        }

        if (!command.ReplaySameSeed)
        {
            var seed = _newSeed();
            while (_hasSeed && seed == _seed)
                seed = _newSeed();
            _seed = seed;
            _hasSeed = true;
        }
        PowerOn(command.ReplaySameSeed);
    }

    private void Set(SetControl command)
    {
        if (!Build.TryGetPart(command.PlacedId, out var part) || !_registry.TryGet(part.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", command.PlacedId));
            return;
        }

        ControlData? control = null;
        foreach (var each in registered.Data.Controls)
        {
            if (each.Id == command.ControlId) control = each;
        }
        if (control is null)
        {
            Reject(command, RejectionKeys.NoSuchControl, EventArgument.Raw("control", command.ControlId));
            return;
        }

        var values = control.Kind == ControlKind.Selector ? control.PositionKeys.Count : 2;
        if (command.Value < 0 || command.Value >= values)
        {
            Reject(command, RejectionKeys.NoSuchControlValue, EventArgument.Integer("value", command.Value));
            return;
        }

        if (Build.ControlValue(part.Id, control.Id) == command.Value) return;
        Build.SetControl(part.Id, control.Id, command.Value);
        _buildChanged = true;
    }

    /// <summary>Checks what placing any part or wire needs: a free id, a known part and grade, a copy in the inventory.</summary>
    private bool CanTakeNewPart(Command command, int placedId, string partId, string? grade, [NotNullWhen(true)] out RegisteredPart? registered)
    {
        registered = null;
        if (Build.HasId(placedId))
        {
            Reject(command, RejectionKeys.IdTaken, EventArgument.Integer("id", placedId));
            return false;
        }
        if (!_registry.TryGet(partId, out registered))
        {
            Reject(command, RejectionKeys.UnknownPart, EventArgument.Raw("part", partId));
            return false;
        }

        var name = EventArgument.Key("part", registered.Data.NameKey);
        if (grade is null && registered.Data.Grades.Count > 0)
        {
            Reject(command, RejectionKeys.GradeNeeded, name);
            return false;
        }
        if (grade is not null && !registered.HasGrade(grade))
        {
            Reject(command, RejectionKeys.UnknownGrade, name, EventArgument.Raw("grade", grade));
            return false;
        }
        if (PlayedCareer.Inventory.Count(partId) == 0)
        {
            Reject(command, RejectionKeys.NotInInventory, name);
            return false;
        }
        return true;
    }

    private bool CheckWireEnd(Command command, CircuitPoint end)
    {
        if (end.Hole is not null)
            return CheckFreeHole(command, end.PartId, end.Hole);

        if (!Build.TryGetPart(end.PartId, out var part) || !_registry.TryGet(part.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", end.PartId));
            return false;
        }
        if (end.Pin > registered.Data.Pins.Count)
        {
            Reject(command, RejectionKeys.NoSuchPin, EventArgument.Integer("pin", end.Pin));
            return false;
        }
        return true;
    }

    private bool CheckFreeHole(Command command, int holderId, string hole)
    {
        if (!Build.TryGetPart(holderId, out var holder) || !_registry.TryGet(holder.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", holderId));
            return false;
        }
        if (!registered.HasHole(hole))
        {
            Reject(command, RejectionKeys.NoSuchHole, EventArgument.Raw("hole", hole));
            return false;
        }
        if (!Build.IsFree(holderId, hole))
        {
            Reject(command, RejectionKeys.HoleOccupied, EventArgument.Raw("hole", hole));
            return false;
        }
        return true;
    }

    private EventArgument PartName(string partId) =>
        _registry.TryGet(partId, out var registered)
            ? EventArgument.Key("part", registered.Data.NameKey)
            : EventArgument.Raw("part", partId);

    private void Reject(Command command, string key, params EventArgument[] arguments) =>
        _events.Enqueue(new Rejected(command.Id, key, arguments));

    // ---- The build, the engine and the power. ----

    /// <summary>A change to the build breaks the streak. A hook until validations run.</summary>
    private void BreakStreak() => _streakProgress = 0;

    /// <summary>Compiles the build into a new topology and, while switched on, hands the circuit to the engine.</summary>
    private void Recompile()
    {
        var circuit = CircuitOf(Build, withChips: _engine is not null);
        var nets = new CircuitNets(circuit);

        var parts = ImmutableArray.CreateBuilder<TopologyPart>(Build.PartCount);
        var visualOffset = 0;
        var readingOffset = 0;
        foreach (var part in Build.Parts)
        {
            var data = Data(part.PartId);
            var netOfPin = new int[data.Pins.Count];
            for (var pin = 1; pin <= netOfPin.Length; pin++)
                netOfPin[pin - 1] = nets.NetOf(CircuitPoint.AtPin(part.Id, pin));
            var controls = new int[data.Controls.Count];
            for (var c = 0; c < controls.Length; c++)
                controls[c] = Build.ControlValue(part.Id, data.Controls[c].Id);

            parts.Add(new TopologyPart(part, data, [.. netOfPin], [.. controls], visualOffset, readingOffset));
            visualOffset += data.VisualChannels.Count;
            readingOffset += data.Reading?.Size ?? 0;
        }

        var wires = ImmutableArray.CreateBuilder<TopologyWire>(Build.WireCount);
        foreach (var wire in Build.Wires)
            wires.Add(new TopologyWire(wire, nets.NetOf(wire.From)));

        _topology = new Topology(_topology.Version + 1, parts.MoveToImmutable(), wires.MoveToImmutable(), nets.NetCount);

        if (_engine is not null)
            Load(circuit);
    }

    /// <summary>Hands a circuit to the engine; its nets start a new window for the snapshot's fractions.</summary>
    private void Load(Circuit circuit)
    {
        var engine = _engine!;
        engine.Load(circuit);
        _timeAtOneAtSnapshot = new long[engine.NetCount];
        _simulatedTimeAtSnapshot = engine.Now;
        TakeReports();
    }

    private Circuit CircuitOf(Build build, bool withChips)
    {
        var parts = new List<CircuitPart>(build.PartCount);
        foreach (var part in build.Parts)
        {
            var chip = withChips ? _chips.GetValueOrDefault(part.Id) : null;
            parts.Add(new CircuitPart(part.Id, Data(part.PartId), chip, part.PlantedPins));
        }

        var wires = new List<CircuitWire>(build.WireCount);
        foreach (var wire in build.Wires)
            wires.Add(new CircuitWire(wire.Id, wire.From, wire.To, wire.Bends));
        return new Circuit(parts, wires);
    }

    private PartData Data(string partId) =>
        _registry.TryGet(partId, out var registered)
            ? registered.Data
            : throw new InvalidOperationException($"The part '{partId}' is in the build but not in the registry.");

    /// <summary>Starts a new run from the current seed: new chips, a new engine, the circuit handed to it.</summary>
    private void PowerOn(bool replayed)
    {
        _chips.Clear();
        foreach (var part in Build.Parts)
            _chips[part.Id] = _registry.TryGet(part.PartId, out var registered) ? registered.CreateChip() : null;

        _engine = new SimulationEngine(_seed);
        BreakStreak();
        _events.Enqueue(new PoweredOn(_seed, replayed));

        _paceStart = _speedWindowStart = _time.GetTimestamp();
        _paceStartSimulatedTime = _speedWindowSimulatedTime = 0;
        _late = false;
        _achievedSpeed = 0;
        Load(CircuitOf(Build, withChips: true));
    }

    private void PowerOff()
    {
        if (_engine is null) return;
        _engine = null;
        _chips.Clear();
        _achievedSpeed = 0;
        BreakStreak();
    }

    // ---- The snapshot. ----

    private void Publish()
    {
        var snapshot = _snapshots.WriteBuffer;
        snapshot.Sequence = ++_sequence;
        snapshot.LastCommandId = _lastCommandId;
        snapshot.IsPowered = _engine is not null;
        snapshot.IsRunning = _engine is not null && TargetSpeed > 0;
        snapshot.Seed = _hasSeed ? _seed : 0;
        snapshot.SimulatedTime = _engine?.Now ?? 0;
        snapshot.EventCount = _engine?.EventCount ?? 0;
        snapshot.TargetSpeed = TargetSpeed;
        snapshot.AchievedSpeed = _achievedSpeed;
        snapshot.Topology = _topology;
        snapshot.Career = _careerSummary;
        snapshot.StreakProgress = _streakProgress;
        snapshot.Size(_topology);

        var values = snapshot.WritableNetValues;
        var fractions = snapshot.WritableNetFractionsAtOne;
        if (_engine is { } engine)
        {
            var window = engine.Now - _simulatedTimeAtSnapshot;
            for (var net = 0; net < values.Length; net++)
            {
                var value = engine.ValueOfNet(net);
                var atOne = engine.TimeAtOne(net);
                values[net] = value;
                fractions[net] = window > 0
                    ? (float)((double)(atOne - _timeAtOneAtSnapshot[net]) / window)
                    : value.IsHigh() ? 1 : 0;
                _timeAtOneAtSnapshot[net] = atOne;
            }
            _simulatedTimeAtSnapshot = engine.Now;
        }
        else
        {
            values.Fill(NetValue.Z);
            fractions.Clear();
        }
        snapshot.WritablePartVisuals.Clear();
        snapshot.WritableReadings.Clear();

        _snapshots.Publish();
    }
}
