using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Persistence;
using RetroComputer.Game.Validations;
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
/// time, as much as the simulation speed owes since the last slice; save the career when it is due; publish a
/// snapshot if one was asked for. Validations judge as the simulation runs. Powered on with no command, a slice
/// allocates nothing: allocation happens only when the build changes, when the power is switched, when an event is
/// told, when a record rises, and when the career is saved, every few minutes.
/// </remarks>
public sealed class LogicLoop : ILogicChannels, ITrialListener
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
    private readonly Shop _shop;
    private readonly Func<Career> _newCareer;
    private Career? _career;
    private readonly DataFolder? _data;
    private readonly TimeSpan _saveInterval;

    /// <summary>The id the career played is saved under; <see langword="null"/> until a new career's first save.</summary>
    private string? _careerId;

    /// <summary>The career changed since it was last saved.</summary>
    private bool _unsaved;

    /// <summary>The career is saved at the end of the slice, as when a tech unlocks.</summary>
    private bool _saveNow;

    private long _lastSave;
    private readonly TimeProvider _time;
    private readonly Func<ulong> _newSeed;
    private readonly Dictionary<int, IChip?> _chips = [];
    private readonly List<int> _staleChips = [];

    private long _lastCommandId;
    private long _sequence;
    private bool _buildChanged;
    private bool _careerChanged;
    private bool _validationsStale;

    /// <summary>
    /// The success conditions of the unlocked techs not yet met, which the trials that complete are checked against: made
    /// whenever the validations start or are refreshed, never in the simulation loop; a condition met there is only marked.
    /// </summary>
    private ActiveCondition[] _active = [];

    /// <summary>Where a completing trial's metrics are measured, once each; as wide as the widest validation judged. Made at refresh.</summary>
    private KeyValuePair<string, double>[] _trialValues = [];

    /// <summary>The techs whose last success condition a trial just met; emptied and filled in the loop, never reallocated there.</summary>
    private readonly List<TechData> _succeededTechs = [];
    private Topology _topology = Topology.Empty;
    private CareerSummary _careerSummary;
    private bool _stepsChanged;
    private UndoSummary _undoSummary = UndoSummary.None;
    private long _trialsBrokenAt;

    /// <summary>The validations running on the main build, one per validation and interface part; empty while switched off.</summary>
    private readonly List<ValidationRun> _runs = [];

    /// <summary>
    /// The last gap of each validation whose runs were let go, by validation id, for the hints: kept when the build
    /// changes or the power is switched, dropped with the career.
    /// </summary>
    private readonly Dictionary<string, Gap> _lastGaps = new(StringComparer.Ordinal);

    private SimulationEngine? _engine;
    private long[] _timeAtOneAtSnapshot = [];
    private double[] _visualSumsAtSnapshot = [];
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
    /// <param name="data">
    /// Where careers are saved: every <paramref name="saveInterval"/> while it changed, when a tech unlocks, before
    /// another career takes its place, and on <see cref="Quit"/>. With none, nothing is saved and no career opens.
    /// </param>
    /// <param name="saveInterval">How often a career that changed is saved; <see cref="GameSettings.Default"/>'s unless given.</param>
    public LogicLoop(
        PartRegistry registry, Career? career, TimeProvider? time = null, Func<ulong>? newSeed = null, TechTree? techs = null,
        Func<Career>? newCareer = null, DataFolder? data = null, TimeSpan? saveInterval = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _techs = techs ?? TechTree.Empty;
        _shop = new Shop(registry, _techs);
        _time = time ?? TimeProvider.System;
        _newSeed = newSeed ?? (() => (ulong)Random.Shared.NextInt64(long.MinValue, long.MaxValue));
        _newCareer = newCareer ?? (() => new Career());
        _data = data;
        _saveInterval = saveInterval ?? GameSettings.Default.SaveInterval;
        _careerSummary = CareerSummary.None;
        if (career is not null)
            Take(career, careerId: null);
    }

    /// <summary>The simulation speed asked for: real time, the ceiling of M1.</summary>
    public double TargetSpeed => MaxSimulationSpeed;

    /// <summary>Set when a command arrives or a snapshot is asked for, to wake the logic thread.</summary>
    internal AutoResetEvent Wake { get; } = new(false);

    /// <summary>The validations running on the main build, for the tests.</summary>
    internal IReadOnlyList<ValidationRun> Runs => _runs;

    /// <summary>The career played; commands that need one are refused before.</summary>
    private Career PlayedCareer => _career ?? throw new InvalidOperationException("No career is played.");

    /// <summary>The workbench on screen: the main build's.</summary>
    private Workbench Workbench => PlayedCareer.MainWorkbench;

    private Build Build => Workbench.Build;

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

        if (_data is not null)
            wait = SaveIfDue(wait);

        if (Interlocked.Exchange(ref _snapshotRequested, 0) == 1)
            Publish();

        return wait;
    }

    /// <summary>
    /// The game is quitting, which cuts the power: the commands already sent are applied, then the career played
    /// is switched off and saved if it changed. The loop runs no more slices after it.
    /// </summary>
    public void Quit()
    {
        ApplyCommands();
        PowerOff();
        SaveIfUnsaved();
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
        RefreshValidations();
        if (_careerChanged)
        {
            // A record rose during the slice, and may have unlocked a tech.
            _careerChanged = false;
            _unsaved = true;
            _careerSummary = CareerSummary.Of(PlayedCareer, _careerSummary.Version + 1);
        }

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
                _events.Enqueue(new ShortCircuit(report.Time, report.PartId, report.Pin, report.Hole));
            else if (report.Kind == SimulationReportKind.BurnOut)
                BurnOut(report);
            else if (report.Kind == SimulationReportKind.ChipBurnOut)
                BurnChip(report);
            else if (report.Kind == SimulationReportKind.SupplyBurnOut)
                BurnSupply(report);
            else if (report.Kind == SimulationReportKind.ChipDamaged)
                DamageChip(report.PartId, report.Element);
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

        if (_buildChanged || _careerChanged)
            _unsaved = true;
        if (_buildChanged)
        {
            _buildChanged = false;
            BreakTrials();
            Recompile();
        }
        RefreshValidations();
        if (_careerChanged)
        {
            _careerChanged = false;
            _careerSummary = CareerSummary.Of(PlayedCareer, _careerSummary.Version + 1);
        }
        if (_stepsChanged)
        {
            _stepsChanged = false;
            _undoSummary = UndoSummary.Of(Workbench, _undoSummary.Version + 1);
        }
    }

    private void Apply(Command command)
    {
        if (command is NewCareer)
        {
            Take(_newCareer(), careerId: null);
            return;
        }
        if (command is OpenCareer open)
        {
            Open(open);
            return;
        }
        if (_career is null)
        {
            Reject(command, RejectionKeys.NoCareer);
            return;
        }

        // A command that changes the build is journaled: what it changed, if anything, is a step to undo, and leaves
        // nothing to redo; refused or changing nothing, it leaves the steps as they are.
        var step = StepOf(command);
        if (step is not null)
            Build.OpenJournal();
        try
        {
            ApplyToCareer(command);
        }
        catch
        {
            // A command that threw leaves a partial change: close the journal, but stack no step and keep the redo.
            if (step is not null)
                Build.CloseJournal(step);
            throw;
        }
        if (step is not null && Build.CloseJournal(step) is { } taken)
        {
            Workbench.Changed(taken);
            _stepsChanged = true;
        }
    }

    private void ApplyToCareer(Command command)
    {
        switch (command)
        {
            case PlacePart place: Place(place); break;
            case RemovePart remove: Remove(remove); break;
            case MovePart move: Move(move); break;
            case AddWire wire: Add(wire); break;
            case RemoveWire remove: Remove(remove); break;
            case BendWire bend: Bend(bend); break;
            case MoveWireEnd end: Move(end); break;
            case SetPower power: SetPower(power); break;
            case SetControl control: Set(control); break;
            case PlaceProbe probe: Place(probe); break;
            case RenamePart rename: Rename(rename); break;
            case SetDrawerLayout layout: SetDrawerLayout(layout); break;
            case SetInstructionPanel panel: SetInstructionPanel(panel); break;
            case SetOpcodeSheetPanel opcodeSheet: SetOpcodeSheetPanel(opcodeSheet); break;
            case AskHint hint: Answer(hint); break;
            case Buy buy: Buy(buy); break;
            case BuyMissingParts missing: BuyMissing(missing); break;
            case WriteEditorBytes write: Write(write); break;
            case FillEditorImage fill: Fill(fill); break;
            case SetEditorSource source: Set(source); break;
            case AssembleEditorSource assemble: Assemble(assemble); break;
            case MoveChipToProgrammer move: Move(move); break;
            case PlaceChipInProgrammer place: Place(place); break;
            case ReadChipToEditor read: Read(read); break;
            case WriteChipFromEditor write: Write(write); break;
            case Undo undo: Play(undo, forward: false, undo.BuyMissing); break;
            case Redo redo: Play(redo, forward: true, redo.BuyMissing); break;
            default: throw new ArgumentException($"Unknown command: {command.GetType().Name}.", nameof(command));
        }
    }

    /// <summary>What the step a command takes would be, if it changes the build; <see langword="null"/> for a command that never does.</summary>
    private UndoStepDescription? StepOf(Command command) => command switch
    {
        PlacePart place => Step(UndoKeys.PlacePart, PartName(place.PartId)),
        AddWire wire => Step(UndoKeys.AddWire, PartName(wire.PartId)),
        RemovePart remove => Step(UndoKeys.RemovePart, PlacedName(remove.PlacedId)),
        MovePart move => Step(IsTurn(move) ? UndoKeys.RotatePart : UndoKeys.MovePart, PlacedName(move.PlacedId)),
        RemoveWire remove => Step(UndoKeys.RemoveWire, PlacedName(remove.PlacedId)),
        BendWire bend => Step(UndoKeys.BendWire, PlacedName(bend.PlacedId)),
        MoveWireEnd end => Step(UndoKeys.MoveWireEnd, PlacedName(end.PlacedId)),
        MoveChipToProgrammer move => Step(UndoKeys.MoveChipToProgrammer, PlacedName(move.ChipId)),
        PlaceChipInProgrammer place => Step(UndoKeys.MoveChipToProgrammer, PartName(place.PartId)),
        PlaceProbe probe => Step(UndoKeys.PlaceProbe, PlacedName(probe.PlacedId)),
        WriteChipFromEditor write => Step(UndoKeys.WriteChipFromEditor, PlacedName(Build.TryGetSocketed(write.ProgrammerId, out var chip) ? chip.Id : write.ProgrammerId)),
        _ => null,
    };

    /// <summary>Whether a move turns its part to another Orientation (a turn about the body's centre may shift its origin too).</summary>
    private bool IsTurn(MovePart move) =>
        Build.TryGetPart(move.PlacedId, out var part) && move.Orientation != part.Orientation
        && _registry.TryGet(part.PartId, out var registered) && registered.Data.Package is not TwoLeadPackage;

    private static UndoStepDescription Step(string key, EventArgument part) => new(key, [part]);

    private static UndoStepDescription Step(string key, EventArgument[] part) => new(key, part);

    /// <summary>
    /// The name of the part or wire with this id in the build, or its id when there is none: its model's name key and, for a part
    /// the player named, that Name beside it (<see cref="EventArgument.PartNameArgument"/>), raw.
    /// </summary>
    private EventArgument[] PlacedName(int placedId)
    {
        if (Build.TryGetPart(placedId, out var part)) return PlacedArguments(part);
        if (Build.TryGetWire(placedId, out var wire)) return [PartName(wire.PartId)];
        return [EventArgument.Raw("part", placedId.ToString(System.Globalization.CultureInfo.InvariantCulture))];
    }

    /// <summary>The arguments that name a part placed: its model's name key, then its Name when it has one.</summary>
    private EventArgument[] PlacedArguments(PlacedPart part) =>
        part.Name is { } name ? [PartName(part.PartId), EventArgument.PlayerName(name)] : [PartName(part.PartId)];

    /// <summary>
    /// Undoes the last step of the workbench on screen, or redoes the last one undone: the build as the step left it, or
    /// as it found it, copies moving between it and the inventory. Nothing to play, nothing happens and nothing is said.
    /// </summary>
    private void Play(Command command, bool forward, bool buyMissing)
    {
        var workbench = Workbench;
        if ((forward ? workbench.NextRedo : workbench.NextUndo) is not { } step) return;
        var bought = false;
        if (step.MissingCopy(forward, PlayedCareer.Inventory) is { } missing)
        {
            if (!buyMissing)
            {
                var refusal = _shop.CanBuy(PlayedCareer, missing.PartId, missing.Grade);
                if (_shop.PriceOf(missing.PartId, missing.Grade) is not { } price)
                {
                    // No price at all (an unknown part or grade): nothing to offer, so say why.
                    refusal ??= new Refusal(RejectionKeys.UnknownPart, EventArgument.Raw("part", missing.PartId));
                    Reject(command, refusal.Key, refusal.Arguments);
                    return;
                }
                // The balance is the view's to follow, so a refusal for money alone is not carried.
                var key = refusal is null || refusal.Key == RejectionKeys.MoneyNotPositive ? null : refusal.Key;
                _events.Enqueue(new CopyNeeded(forward ? UndoDirection.Redo : UndoDirection.Undo, step.Description, missing.PartId, missing.Grade, price, key));
                return;
            }
            if (!BuyMissingCopies(command, step, forward)) return;
            bought = true;
        }

        step.Play(forward, Build, PlayedCareer.Inventory);
        if (forward) workbench.Redone();
        else workbench.Undone();
        if (_engine is not null)
            MatchChipsToBuild();
        _buildChanged = _stepsChanged = true;
        _careerChanged |= step.MovesCopies | bought;
        _events.Enqueue(forward ? new Redone(command.Id, step.Description) : new Undone(command.Id, step.Description));
    }

    /// <summary>
    /// Buys every copy the step lacks, one at a time, as the Shop sells it. All or nothing: a refusal puts back what was
    /// bought and the money, and rejects the command with the Shop's reason.
    /// </summary>
    /// <returns>Whether the inventory now holds everything the step takes.</returns>
    private bool BuyMissingCopies(Command command, UndoStep step, bool forward)
    {
        var career = PlayedCareer;
        var money = career.Money;
        var bought = new List<PartAtGrade>();
        while (step.MissingCopy(forward, career.Inventory) is { } copy)
        {
            if (_shop.Buy(career, copy.PartId, copy.Grade, 1) is { } refusal)
            {
                foreach (var undone in bought)
                    career.Inventory.TryTake(undone.PartId, undone.Grade);
                career.Money = money;
                Reject(command, refusal.Key, refusal.Arguments);
                return false;
            }
            bought.Add(copy);
        }
        return true;
    }

    /// <summary>While switched on, a new chip for each part a step put on the build, and none for a part it took off.</summary>
    private void MatchChipsToBuild()
    {
        foreach (var part in Build.Parts)
        {
            if (!_chips.ContainsKey(part.Id))
                _chips[part.Id] = _registry.TryGet(part.PartId, out var registered) ? registered.CreateChip() : null;
        }
        _staleChips.Clear();
        foreach (var id in _chips.Keys)
        {
            if (!Build.TryGetPart(id, out _))
                _staleChips.Add(id);
        }
        foreach (var id in _staleChips)
            _chips.Remove(id);
    }

    private void Place(PlacePart command)
    {
        command = command with { Grade = GradeFor(command.PartId, command.Grade) };
        if (!CanTakeNewPart(command, command.PlacedId, command.PartId, command.Grade, out var registered)) return;

        var pins = command.PlantedPins ?? [];
        if (!CheckPlantedPins(command, registered.Data, pins)) return;
        if (registered.Data.Package is TwoLeadPackage { MaxSpan: { } maxSpan } && pins.Count == 2
            && Distance(pins[0], pins[1]) > maxSpan * Package.PinPitchMils)
        {
            Reject(command, RejectionKeys.LeadsTooFar, EventArgument.Key("part", registered.Data.NameKey), EventArgument.Integer("span", maxSpan));
            return;
        }

        PlayedCareer.Inventory.TryTake(command.PartId, command.Grade);
        Workbench.IdGiven(command.PlacedId);
        var orientation = registered.Data.Package is TwoLeadPackage ? Orientation.None : command.Orientation;
        Build.Add(new PlacedPart(command.PlacedId, command.PartId, command.Grade, command.Position, [.. pins], Orientation: orientation));
        // A control starts where its part says, a knob at its middle: only operating it moves it, and that is no undo step.
        foreach (var control in registered.Data.Controls)
        {
            if (control.InitialValue != 0)
                Build.SetControl(command.PlacedId, control.Id, control.InitialValue);
        }
        if (_engine is not null)
            _chips[command.PlacedId] = registered.CreateChip();
        _buildChanged = _careerChanged = true;
    }

    private void Place(PlaceProbe command)
    {
        if (!Build.TryGetPart(command.PlacedId, out var part) || !_registry.TryGet(part.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", command.PlacedId));
            return;
        }
        var data = registered.Data;
        if ((uint)command.Probe >= (uint)data.Probes.Count)
        {
            Reject(command, RejectionKeys.NoSuchProbe, EventArgument.Key("part", data.NameKey));
            return;
        }

        var probe = data.Probes[command.Probe];
        var pins = part.PlantedPins.Where(pin => pin.Pin != probe.TipPin && pin.Pin != probe.GroundPin).ToList();
        foreach (var (pin, end) in ((int, CircuitPoint?)[])[(probe.TipPin, command.Tip), (probe.GroundPin, command.Ground)])
        {
            if (end is not { } point) continue;
            if (point.Hole is null)
            {
                Reject(command, RejectionKeys.ProbeNotInHole);
                return;
            }
            // The holes this probe already takes count as free; the other probe's do not.
            var own = part.PlantedPins.Any(planted => (planted.Pin == probe.TipPin || planted.Pin == probe.GroundPin)
                && planted.HolderId == point.PartId && planted.Hole == point.Hole);
            if (!own && !CheckFreeHole(command, point.PartId, point.Hole)) return;
            if (pins.Any(planted => planted.HolderId == point.PartId && planted.Hole == point.Hole))
            {
                Reject(command, RejectionKeys.HoleOccupied, EventArgument.Raw("hole", point.Hole));
                return;
            }
            pins.Add(new PlantedPin(pin, point.PartId, point.Hole));
        }

        pins.Sort((first, second) => first.Pin.CompareTo(second.Pin));
        if (pins.SequenceEqual(part.PlantedPins)) return;
        Build.Move(part with { PlantedPins = pins });
        _buildChanged = _careerChanged = true;
    }

    private void Buy(Buy command)
    {
        if (_shop.Buy(PlayedCareer, command.PartId, GradeFor(command.PartId, command.Grade), command.Quantity) is { } refusal)
        {
            Reject(command, refusal.Key, refusal.Arguments);
            return;
        }
        _careerChanged = true;
    }

    /// <summary>
    /// Buys what the main build lacks of a tech's parts to place, at the lowest grade on sale, all or nothing: a refusal
    /// puts back what was bought and the money, and rejects the command with the Shop's reason.
    /// </summary>
    private void BuyMissing(BuyMissingParts command)
    {
        var career = PlayedCareer;
        if (!_techs.TryGet(command.TechId, out var tech) || !career.IsUnlocked(tech.Id))
        {
            Reject(command, RejectionKeys.NoSuchTech, EventArgument.Raw("tech", command.TechId));
            return;
        }

        var money = career.Money;
        var bought = new List<PartAtGrade>();
        foreach (var wanted in tech.PartsToPlace)
        {
            var missing = wanted.Count - Build.Parts.Count(part => part.PartId == wanted.PartId) - career.Inventory.Count(wanted.PartId);
            for (; missing > 0; missing--)
            {
                if (_shop.BuyAtLowestGrade(career, wanted.PartId, out var grade) is { } refusal)
                {
                    foreach (var undone in bought)
                        career.Inventory.TryTake(undone.PartId, undone.Grade);
                    career.Money = money;
                    Reject(command, refusal.Key, refusal.Arguments);
                    return;
                }
                bought.Add(new PartAtGrade(wanted.PartId, grade));
            }
        }
        _careerChanged |= bought.Count > 0;
    }

    /// <summary>Writes bytes into the Editor's image; the build is untouched, so the trial runs on.</summary>
    private void Write(WriteEditorBytes command)
    {
        if (!EditorImage.Holds(command.Offset, command.Bytes.Length))
        {
            Reject(command, RejectionKeys.OutsideEditorImage,
                EventArgument.Integer("offset", command.Offset), EventArgument.Integer("count", command.Bytes.Length));
            return;
        }
        if (PlayedCareer.Editor.Write(command.Offset, command.Bytes.AsSpan()))
            EditorImageChanged();
    }

    /// <summary>Fills the Editor's image with one byte; the build is untouched.</summary>
    private void Fill(FillEditorImage command)
    {
        if (PlayedCareer.Editor.Fill(command.Value))
            EditorImageChanged();
    }

    /// <summary>The Editor's image changed by hand or from a chip: it no longer comes from the source.</summary>
    private void EditorImageChanged()
    {
        PlayedCareer.IsEditorOutOfDate = true;
        _careerChanged = true;
    }

    /// <summary>Gives the Editor a new source; the build is untouched.</summary>
    private void Set(SetEditorSource command)
    {
        if (PlayedCareer.SetEditorSource(command.Source ?? ""))
            _careerChanged = true;
    }

    /// <summary>
    /// Assembles the Editor's source with the assembler of the first part placed on the main build that has one, in the
    /// order of their ids: its image takes the place of the Editor's, or its errors come back and the image stays.
    /// </summary>
    private void Assemble(AssembleEditorSource command)
    {
        IAssembler? assembler = null;
        foreach (var part in PlayedCareer.MainWorkbench.Build.Parts)
        {
            if (_registry.TryGet(part.PartId, out var registered) && registered.Data.Assembler is { } found)
            {
                assembler = found;
                break;
            }
        }
        if (assembler is null)
        {
            Reject(command, RejectionKeys.NoAssembler);
            return;
        }

        var errors = EditorAssembly.Assemble(assembler, PlayedCareer.EditorSource, out var image);
        if (image is not null)
        {
            if (PlayedCareer.Editor.Write(0, image) | PlayedCareer.IsEditorOutOfDate)
                _careerChanged = true;
            PlayedCareer.IsEditorOutOfDate = false;
        }
        _events.Enqueue(new SourceAssembled(command.Id, errors));
    }

    // ---- The programmer. ----

    /// <summary>Moves a programmable chip into a programmer's socket, out of the circuit, with its bytes.</summary>
    private void Move(MoveChipToProgrammer command)
    {
        if (!TryGetSocket(command, command.ProgrammerId, out _, out var socket)) return;
        if (!Build.TryGetPart(command.ChipId, out var chip) || !_registry.TryGet(chip.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", command.ChipId));
            return;
        }
        if (chip.Socket == command.ProgrammerId) return;

        var name = EventArgument.Key("part", registered.Data.NameKey);
        if (registered.Data.Content is null)
        {
            Reject(command, RejectionKeys.ChipNotProgrammable, name);
            return;
        }
        if (!socket.Fits(registered.Data))
        {
            Reject(command, RejectionKeys.ChipDoesNotFit, name);
            return;
        }
        if (Build.TryGetSocketed(command.ProgrammerId, out var held))
        {
            Reject(command, RejectionKeys.SocketOccupied, PlacedArguments(held));
            return;
        }
        if (!Build.IsFree(chip.Id))
        {
            Reject(command, RejectionKeys.PartNotFree, PlacedArguments(chip));
            return;
        }
        if (Build.IsWholeBurnt(chip.Id))
        {
            // A chip burnt out cannot be written, read or kept: its program went with it.
            Reject(command, RejectionKeys.ChipBurnt, name);
            return;
        }

        Build.TryGetPart(command.ProgrammerId, out var programmer);
        // The chip takes the programmer's Orientation, its socket turned with it.
        var offset = programmer!.Orientation.Rotate(new WorkbenchPoint(socket.XMils, socket.YMils));
        var position = new WorkbenchPoint(programmer.Position.XMils + offset.XMils, programmer.Position.YMils + offset.YMils);
        Build.Move(chip with { Position = position, PlantedPins = [], Socket = command.ProgrammerId, Orientation = programmer.Orientation });
        _buildChanged = true;
    }

    /// <summary>Puts a chip from the inventory into a programmer's socket, out of the circuit, erased: the refusals of the move, then of a placement.</summary>
    private void Place(PlaceChipInProgrammer command)
    {
        if (!TryGetSocket(command, command.ProgrammerId, out var programmer, out var socket)) return;
        var grade = GradeFor(command.PartId, command.Grade);
        if (!_registry.TryGet(command.PartId, out var registered))
        {
            Reject(command, RejectionKeys.UnknownPart, EventArgument.Raw("part", command.PartId));
            return;
        }

        var name = EventArgument.Key("part", registered.Data.NameKey);
        if (registered.Data.Content is null)
        {
            Reject(command, RejectionKeys.ChipNotProgrammable, name);
            return;
        }
        if (!socket.Fits(registered.Data))
        {
            Reject(command, RejectionKeys.ChipDoesNotFit, name);
            return;
        }
        if (Build.TryGetSocketed(command.ProgrammerId, out var held))
        {
            Reject(command, RejectionKeys.SocketOccupied, PartName(held.PartId));
            return;
        }
        if (!CanTakeNewPart(command, command.PlacedId, command.PartId, grade, out _)) return;

        PlayedCareer.Inventory.TryTake(command.PartId, grade);
        Workbench.IdGiven(command.PlacedId);
        var offset = programmer.Orientation.Rotate(new WorkbenchPoint(socket.XMils, socket.YMils));
        var position = new WorkbenchPoint(programmer.Position.XMils + offset.XMils, programmer.Position.YMils + offset.YMils);
        Build.Add(new PlacedPart(command.PlacedId, command.PartId, grade, position, [], Socket: command.ProgrammerId, Orientation: programmer.Orientation));
        if (_engine is not null)
            _chips[command.PlacedId] = registered.CreateChip();
        _buildChanged = _careerChanged = true;
    }

    /// <summary>
    /// Moves a placed part, with what it carries and the bends of the wires that move whole, or refuses and changes
    /// nothing. Every check comes before the first change.
    /// </summary>
    private void Move(MovePart command)
    {
        if (!Build.TryGetPart(command.PlacedId, out var part) || !_registry.TryGet(part.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", command.PlacedId));
            return;
        }

        // An instrument moves without its probes, whose ends stay in their holes.
        var data = registered.Data;
        var keepsPins = data.Probes.Count > 0;
        var pins = keepsPins ? part.PlantedPins : command.PlantedPins ?? [];
        if (!keepsPins && !CheckPlantedPins(command, data, pins, movedId: part.Id)) return;
        if (data.Package is TwoLeadPackage { MaxSpan: { } maxSpan } && pins.Count == 2
            && Distance(pins[0], pins[1]) > maxSpan * Package.PinPitchMils)
        {
            Reject(command, RejectionKeys.LeadsTooFar, EventArgument.Key("part", data.NameKey), EventArgument.Integer("span", maxSpan));
            return;
        }

        var orientation = data.Package is TwoLeadPackage ? Orientation.None : command.Orientation;
        if (orientation != part.Orientation && (data.HolesAt(part.Grade).Count > 0 || data.Socket is not null) && !IsEmptyCarrier(part.Id))
        {
            Reject(command, RejectionKeys.PartNotFree, EventArgument.Key("part", data.NameKey));
            return;
        }

        var (dx, dy) = (command.Position.XMils - part.Position.XMils, command.Position.YMils - part.Position.YMils);
        var moved = part with { Position = command.Position, PlantedPins = [.. pins], Socket = null, Orientation = orientation };
        if (moved.Position == part.Position && moved.PlantedPins.SequenceEqual(part.PlantedPins) && part.Socket is null
            && moved.Orientation == part.Orientation)
            return;

        // What the part carries: a chip in its socket, parts planted in its holes alone, which move with it, and parts
        // with two leads held by it and by another part, which stretch.
        var moving = new HashSet<int> { part.Id };
        var carried = new List<PlacedPart>();
        var stretched = new List<PlacedPart>();
        foreach (var other in Build.Parts)
        {
            if (other.Id == part.Id) continue;
            if (other.Socket == part.Id)
            {
                carried.Add(other with { Position = Shifted(other.Position, dx, dy) });
                moving.Add(other.Id);
                continue;
            }

            var held = other.PlantedPins.Count(pin => pin.HolderId == part.Id);
            // A probe's end stays in its hole and goes where the hole goes: the instrument is neither carried nor in the way.
            if (held == 0 || Data(other.PartId).Probes.Count > 0) continue;
            if (held == other.PlantedPins.Count)
            {
                carried.Add(other with { Position = Shifted(other.Position, dx, dy) });
                moving.Add(other.Id);
                continue;
            }

            var otherData = Data(other.PartId);
            if (otherData.Package is not TwoLeadPackage twoLeads)
            {
                Reject(command, RejectionKeys.PartStraddles, EventArgument.Key("part", otherData.NameKey));
                return;
            }
            var leads = other.PlantedPins.Select(pin => pin.HolderId == part.Id ? Shifted(At(pin), dx, dy) : At(pin)).ToList();
            if (twoLeads.MaxSpan is { } span && Math.Sqrt(Squared(leads[0].X - leads[1].X) + Squared(leads[0].Y - leads[1].Y)) > span * Package.PinPitchMils)
            {
                Reject(command, RejectionKeys.LeadsTooFar, EventArgument.Key("part", otherData.NameKey), EventArgument.Integer("span", span));
                return;
            }
            var first = other.PlantedPins.First(pin => pin.Pin == 1);
            var lead = first.HolderId == part.Id ? Shifted(At(first), dx, dy) : At(first);
            stretched.Add(other with { Position = new WorkbenchPoint((int)Math.Round(lead.X), (int)Math.Round(lead.Y)) });
        }

        // A wire's end moves with a hole of the part moved, or with a pin of a part moving whole. The ends of a cable on pins
        // of a part turned are turned with it, so that plug 1 keeps its place in the row.
        var reshaped = new List<PlacedWire>();
        var turns = (orientation.QuarterTurns() - part.Orientation.QuarterTurns() + 4) % 4;
        foreach (var wire in Build.Wires)
        {
            var (from, to) = (wire.From, wire.To);
            if (turns != 0)
            {
                if (from.First.Hole is null && from.First.PartId == part.Id) from = new WireEnd(from.Plugs, from.Orientation.Turned(turns));
                if (to.First.Hole is null && to.First.PartId == part.Id) to = new WireEnd(to.Plugs, to.Orientation.Turned(turns));
            }
            var bends = wire.Bends.Count > 0 && EndMoves(wire.From) && EndMoves(wire.To)
                ? [.. wire.Bends.Select(bend => Shifted(bend, dx, dy))]
                : wire.Bends;
            if (!ReferenceEquals(from, wire.From) || !ReferenceEquals(to, wire.To) || !ReferenceEquals(bends, wire.Bends))
                reshaped.Add(wire with { From = from, To = to, Bends = bends });
        }

        Build.Move(moved);
        foreach (var each in carried) Build.Move(each);
        foreach (var each in stretched) Build.Move(each);
        foreach (var each in reshaped) Build.Reshape(each);
        _buildChanged = _careerChanged = true;

        bool EndMoves(WireEnd end) => end.First.Hole is not null ? end.First.PartId == part.Id : moving.Contains(end.First.PartId);
    }

    /// <summary>Whether nothing is in a part's holes or socket: no pin planted, no wire's end, no chip.</summary>
    private bool IsEmptyCarrier(int partId)
    {
        if (Build.TryGetSocketed(partId, out _)) return false;
        foreach (var hole in Data(Build.TryGetPart(partId, out var part) ? part.PartId : "").HolesAt(part?.Grade))
        {
            if (!Build.IsFree(partId, hole.Name)) return false;
        }
        return true;
    }

    /// <summary>
    /// Checks the pins a part is planted with: each its own, each in a hole of its own, every hole free but those the part
    /// <paramref name="movedId"/> takes itself.
    /// </summary>
    private bool CheckPlantedPins(Command command, PartData data, IReadOnlyList<PlantedPin> pins, int? movedId = null)
    {
        var planted = new HashSet<int>();
        var holes = new HashSet<(int, string)>();
        foreach (var pin in pins)
        {
            if (pin.Pin < 1 || pin.Pin > data.Pins.Count || !data.HasLeg(pin.Pin))
            {
                Reject(command, RejectionKeys.NoSuchPin, EventArgument.Integer("pin", pin.Pin));
                return false;
            }
            if (data.IsProbePin(pin.Pin))
            {
                Reject(command, RejectionKeys.ProbePin);
                return false;
            }
            if (!planted.Add(pin.Pin))
            {
                Reject(command, RejectionKeys.PinPlantedTwice, EventArgument.Integer("pin", pin.Pin));
                return false;
            }
            if (!holes.Add((pin.HolderId, pin.Hole)) || pin.HolderId == movedId)
            {
                Reject(command, RejectionKeys.HoleOccupied, EventArgument.Raw("hole", pin.Hole));
                return false;
            }
            if (movedId is { } id && Build.Occupant(pin.HolderId, pin.Hole) == id) continue;
            if (!CheckFreeHole(command, pin.HolderId, pin.Hole)) return false;
        }
        return true;
    }

    private static WorkbenchPoint Shifted(WorkbenchPoint point, int dx, int dy) => point with { XMils = point.XMils + dx, YMils = point.YMils + dy };

    private static (double X, double Y) Shifted((double X, double Y) point, int dx, int dy) => (point.X + dx, point.Y + dy);

    private static double Squared(double value) => value * value;

    /// <summary>"Read chip → Editor": the chip's bytes, or an erased chip's, into the Editor's image from <c>$0000</c>.</summary>
    private void Read(ReadChipToEditor command)
    {
        if (!TryGetSocketed(command, command.ProgrammerId, out var chip)) return;

        var memory = Data(chip.PartId).Content!;
        var content = Build.Content(chip.Id);
        var bytes = content.IsEmpty ? memory.NewErased() : content.ToArray();
        if (PlayedCareer.Editor.Write(0, bytes.AsSpan(0, Math.Min(bytes.Length, EditorImage.Size))))
            EditorImageChanged();
        if (Build.Source(chip.Id) is { } source)
        {
            PlayedCareer.RestoreEditorSource(source.Text, source.IsOutOfDate);
            _careerChanged = true;
        }
    }

    /// <summary>
    /// "Write from Editor": the Editor's image from <c>$0000</c> into the chip, as many bytes as it holds, an image shorter
    /// than the chip leaving the rest erased. A change to the build like any other: it breaks the trial and recompiles, and
    /// bytes and source identical to the chip's change nothing.
    /// </summary>
    private void Write(WriteChipFromEditor command)
    {
        if (!TryGetSocketed(command, command.ProgrammerId, out var chip)) return;

        var memory = Data(chip.PartId).Content!;
        var bytes = memory.NewErased();
        var image = PlayedCareer.Editor.Bytes;
        image[..Math.Min(image.Length, bytes.Length)].CopyTo(bytes);
        var source = PlayedCareer.EditorSource.Length == 0 ? null : new ChipSource(PlayedCareer.EditorSource, PlayedCareer.IsEditorOutOfDate);
        var old = Build.Content(chip.Id);
        var sameBytes = old.IsEmpty ? bytes.AsSpan().SequenceEqual(memory.NewErased()) : old.Span.SequenceEqual(bytes);
        var sameSource = Equals(Build.Source(chip.Id), source);
        if (sameBytes && sameSource) return;

        if (!sameBytes) Build.SetContent(chip.Id, bytes);
        if (!sameSource) Build.SetSource(chip.Id, source);
        _buildChanged = _careerChanged = true;
    }

    /// <summary>The socket of a part of the build, or a refusal.</summary>
    private bool TryGetSocket(Command command, int programmerId, [NotNullWhen(true)] out PlacedPart? programmer, [NotNullWhen(true)] out SocketData? socket)
    {
        socket = null;
        if (!Build.TryGetPart(programmerId, out programmer) || !_registry.TryGet(programmer.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", programmerId));
            return false;
        }
        socket = registered.Data.Socket;
        if (socket is null)
        {
            Reject(command, RejectionKeys.NoSocket, EventArgument.Key("part", registered.Data.NameKey));
            return false;
        }
        return true;
    }

    /// <summary>The chip in a programmer's socket, or a refusal.</summary>
    private bool TryGetSocketed(Command command, int programmerId, [NotNullWhen(true)] out PlacedPart? chip)
    {
        chip = null;
        if (!TryGetSocket(command, programmerId, out _, out _)) return false;
        if (!Build.TryGetSocketed(programmerId, out chip))
        {
            Reject(command, RejectionKeys.SocketEmpty);
            return false;
        }
        return true;
    }

    private void Add(AddWire command)
    {
        command = command with { Grade = GradeFor(command.PartId, command.Grade) };
        if (!CanTakeNewPart(command, command.PlacedId, command.PartId, command.Grade, out var registered)) return;
        var conductors = registered.Data.Package is WirePackage cable ? cable.Conductors : 1;
        if (!CheckWireEnds(command, command.From, command.To, conductors, registered.Data.NameKey)) return;

        PlayedCareer.Inventory.TryTake(command.PartId, command.Grade);
        Workbench.IdGiven(command.PlacedId);
        Build.Add(new PlacedWire(command.PlacedId, command.PartId, command.Grade, command.From, command.To, [.. command.Bends ?? []]));
        _buildChanged = _careerChanged = true;
    }

    /// <summary>Opens a saved career in place of the one played, saved first, or refuses and keeps it.</summary>
    private void Open(OpenCareer command)
    {
        if (_data is null)
        {
            Reject(command, RejectionKeys.NoSuchCareer, EventArgument.Raw("career", command.CareerId));
            return;
        }

        // The career played may be the one asked for: what changed since its last save is saved first.
        SaveIfUnsaved();
        Career career;
        try
        {
            career = _data.LoadCareer(command.CareerId, _registry);
        }
        catch (SaveRefusedException refused)
        {
            Reject(command, refused.MessageKey, [.. refused.Arguments]);
            return;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Reject(command, RejectionKeys.SaveUnreadable, EventArgument.Raw("file", command.CareerId));
            return;
        }

        Take(career, command.CareerId, new CareerOpened(command.Id, command.CareerId, career.DrawerLayout, career.InstructionPanel, career.OpcodeSheetPanel));
    }

    /// <summary>
    /// Takes a career to play, in place of the one played if any, which is saved if it changed, switched off and
    /// dropped: its build is drawn no more. Techs whose unlock conditions it meets unlock.
    /// </summary>
    /// <param name="career">The career.</param>
    /// <param name="careerId">The id it is saved under; <see langword="null"/> for a new career, which gets one at its first save.</param>
    /// <param name="opened">Says it was opened, before the techs that unlock as it is taken; nothing for a new career.</param>
    private void Take(Career career, string? careerId, CareerOpened? opened = null)
    {
        var replacing = _career is not null;
        PowerOff();
        if (replacing)
            SaveIfUnsaved();
        _career = career;
        _careerId = careerId;
        _lastGaps.Clear();
        _unsaved = careerId is null;
        _saveNow = false;
        _lastSave = _time.GetTimestamp();
        _chips.Clear();
        _buildChanged = false;
        if (opened is not null)
            _events.Enqueue(opened);
        UnlockReadyTechs();
        _careerChanged = false;
        _careerSummary = CareerSummary.Of(career, _careerSummary.Version + 1);
        // A career comes with no step to undo, and the ids its build holds given.
        Workbench.BuildIdsGiven();
        _stepsChanged = false;
        _undoSummary = UndoSummary.Of(Workbench, _undoSummary.Version + 1);
        if (replacing || Build.PartCount > 0 || Build.WireCount > 0)
            Recompile();
    }

    /// <summary>Unlocks every tech whose unlock conditions are met, and tells the view.</summary>
    private void UnlockReadyTechs()
    {
        foreach (var tech in PlayedCareer.UnlockReadyTechs(_techs))
            Unlocked(tech);
    }

    /// <summary>A tech just unlocked: its validations will judge, and the view is told.</summary>
    private void Unlocked(TechData tech, TechSucceeded? succeeded = null)
    {
        _events.Enqueue(new TechUnlocked(tech.Id, tech.NameKey, succeeded));
        if (tech.SuccessConditions.Count > 0)
            _validationsStale = true;
        _careerChanged = _unsaved = _saveNow = true;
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
            Reject(command, RejectionKeys.PartNotFree, PlacedArguments(part));
            return;
        }

        var lost = Build.IsBurnt(part.Id) || Build.IsDamaged(part.Id);
        Build.RemovePart(part.Id);
        _chips.Remove(part.Id);
        // An intact part goes back to the inventory, at its grade; a burnt-out one, or a damaged chip, is lost.
        if (!lost)
            PlayedCareer.Inventory.Add(part.PartId, part.Grade);
        _buildChanged = _careerChanged = true;
    }

    /// <summary>The engine burnt an element out: the build keeps it, and the view is told.</summary>
    private void BurnOut(in SimulationReport report)
    {
        // A part removed earlier in this batch of commands may still be in the engine.
        if (!Build.TryGetPart(report.PartId, out var part)) return;
        BurnOut(report.PartId, report.Element);
        var data = Data(part.PartId);
        _events.Enqueue(new PartBurntOut(
            report.Time, part.Id, part.PartId, data.NameKey, report.Element,
            report.Element < data.AnalogElements.Count ? data.AnalogElements[report.Element].NameKey : null, part.Name));
    }

    /// <summary>The engine burnt a chip out from heat: the build keeps it, and the view is told, the cause a short circuit.</summary>
    private void BurnChip(in SimulationReport report)
    {
        if (!Build.TryGetPart(report.PartId, out var part)) return;
        BurnWhole(report.PartId);
        _events.Enqueue(new PartBurntOut(
            report.Time, part.Id, part.PartId, Data(part.PartId).NameKey, Build.WholeBurnElement, null, part.Name, BurnOutCause.ShortCircuit));
    }

    /// <summary>
    /// The engine burnt a supply out: the build keeps it as a burnt part, as a chip is, and the view is told, the cause a short
    /// circuit and the supply's name the element's.
    /// </summary>
    private void BurnSupply(in SimulationReport report)
    {
        if (!Build.TryGetPart(report.PartId, out var part)) return;
        BurnWhole(report.PartId);
        var supply = Data(part.PartId).SupplyAt(part.Grade);
        _events.Enqueue(new PartBurntOut(
            report.Time, part.Id, part.PartId, Data(part.PartId).NameKey, Build.WholeBurnElement, supply?.NameKey, part.Name, BurnOutCause.SupplyShortCircuit));
    }

    /// <summary>
    /// Keeps in the build that a part burnt out as a whole (a chip from heat, a supply from a short circuit), as <see cref="BurnOut(int, int)"/> does an element: outside the
    /// journal, no undo step, no undo repairs it, and the trial runs on.
    /// </summary>
    internal void BurnWhole(int placedId)
    {
        if (!Build.TryGetPart(placedId, out _) || Build.IsWholeBurnt(placedId))
            return;
        Build.Burn(placedId, Build.WholeBurnElement);
        _unsaved = true;
        SetTopologyPart(placedId, part => part with { IsWholeBurnt = true });
    }

    /// <summary>
    /// Keeps in the build that a chip reached a step of damage from heat: outside the journal, no undo step and no undo repairs it,
    /// the trial runs on, and nothing is announced.
    /// </summary>
    internal void DamageChip(int placedId, int step)
    {
        if (!Build.TryGetPart(placedId, out _) || step <= Build.DamageStep(placedId))
            return;
        Build.Damage(placedId, step);
        _unsaved = true;
        SetTopologyPart(placedId, part => part with { DamageStep = step });
    }

    /// <summary>
    /// Keeps in the build that an element of a part burnt out: a change to the build outside the journal. It stacks no undo
    /// step and keeps both stacks, and no undo repairs it. It is not the player's: the engine has already opened the element,
    /// so nothing is compiled again and the trial runs on.
    /// </summary>
    internal void BurnOut(int placedId, int element = 0)
    {
        if (!Build.TryGetPart(placedId, out _) || Build.BurntElements(placedId).Contains(element))
            return;
        Build.Burn(placedId, element);
        _unsaved = true;
        SetTopologyPart(placedId, part => part with { BurntElements = [.. BurntElements(Build, placedId, part.Data)] });
    }

    private void Bend(BendWire command)
    {
        if (!Build.TryGetWire(command.PlacedId, out var wire))
        {
            Reject(command, RejectionKeys.NoSuchWire, EventArgument.Integer("id", command.PlacedId));
            return;
        }
        if (wire.Bends.SequenceEqual(command.Bends))
            return;

        Build.Bend(wire.Id, command.Bends);
        _buildChanged = _careerChanged = true;
    }

    private void Move(MoveWireEnd command)
    {
        if (!Build.TryGetWire(command.PlacedId, out var wire))
        {
            Reject(command, RejectionKeys.NoSuchWire, EventArgument.Integer("id", command.PlacedId));
            return;
        }

        var moved = command.Side == WireEndSide.From ? wire with { From = command.End } : wire with { To = command.End };
        if (moved.From == wire.From && moved.To == wire.To)
            return;
        var name = _registry.TryGet(wire.PartId, out var registered) ? registered.Data.NameKey : wire.PartId;
        // The wire's own holes count as free: two plugs in one hole, the other end's included, are refused all the same.
        if (!CheckWireEnds(command, moved.From, moved.To, wire.Conductors, name, ownWire: wire.Id))
            return;

        Build.Reshape(moved);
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
        PlayedCareer.Inventory.Add(wire.PartId, wire.Grade);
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
        var workbench = PlayedCareer.MainWorkbench;
        if (command.ReplaySameSeed && workbench.LastSeed is null)
        {
            Reject(command, RejectionKeys.NoSeedToReplay);
            return;
        }

        if (!command.ReplaySameSeed)
        {
            var seed = _newSeed();
            while (seed == workbench.LastSeed)
                seed = _newSeed();
            workbench.LastSeed = seed;
            _unsaved = true;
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

        var data = registered.Data;
        var index = data.ControlIndex(command.ControlId);
        if (index < 0)
        {
            Reject(command, RejectionKeys.NoSuchControl, EventArgument.Raw("control", command.ControlId));
            return;
        }

        // A selector opens only the positions the part's grade allows.
        var control = data.Controls[index];
        var values = control.ValueCount;
        if (control.Kind == ControlKind.Selector && data.Grade(part.Grade) is { } grade)
            values = grade.OpenPositions(control.Id, values);
        if (command.Value < 0 || command.Value >= values)
        {
            Reject(command, RejectionKeys.NoSuchControlValue, EventArgument.Integer("value", command.Value));
            return;
        }

        if (Build.ControlValue(part.Id, control.Id) == command.Value) return;

        // Operating a control is not changing the build: it is saved with it, but the circuit stays as it is and
        // the trial runs on. The chip hears of it at once, and the view gets the new value to draw.
        Build.SetControl(part.Id, control.Id, command.Value);
        _unsaved = true;
        SetTopologyControl(part.Id, index, command.Value);
        // A part placed in this batch of commands is not in the engine yet: it comes with its value at recompilation.
        if (_engine is not null && _engine.HasPart(part.Id))
        {
            _engine.SetControl(part.Id, index, command.Value);
            TakeReports();
        }
    }

    /// <summary>
    /// Gives a placed part its Name, or takes it away. Like operating a control, it is not changing the build: the circuit is not
    /// compiled again, the trial runs on, no undo step is made, and the power may be on. The view gets the new Name in the topology.
    /// </summary>
    private void Rename(RenamePart command)
    {
        if (!Build.TryGetPart(command.PlacedId, out var part))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", command.PlacedId));
            return;
        }
        // A part no mod gives any more is a Ghost part: it keeps the Name it had, and takes no other.
        if (!_registry.TryGet(part.PartId, out _))
        {
            Reject(command, RejectionKeys.UnknownPart, EventArgument.Raw("part", part.PartId));
            return;
        }

        var name = PartNames.Normalize(command.Name);
        if (name == part.Name) return;
        Build.Rename(part.Id, name);
        _unsaved = true;
        SetTopologyPart(part.Id, topologyPart => topologyPart with { Part = topologyPart.Part with { Name = name } });
    }

    /// <summary>A new topology, the same but for one control value of one part, for the view to draw it.</summary>
    private void SetTopologyControl(int placedId, int control, int value) =>
        SetTopologyPart(placedId, part => part with { ControlValues = part.ControlValues.SetItem(control, value) });

    /// <summary>A new topology, the same but for what changed of one part without recompiling.</summary>
    private void SetTopologyPart(int placedId, Func<TopologyPart, TopologyPart> change)
    {
        var parts = _topology.Parts.ToBuilder();
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Part.Id != placedId) continue;
            parts[i] = change(parts[i]);
        }
        _topology = new Topology(_topology.Version + 1, parts.ToImmutable(), _topology.Wires, _topology.NetCount, _topology.Nets);
    }

    private void SetDrawerLayout(SetDrawerLayout command)
    {
        PlayedCareer.DrawerLayout = command.Layout;
        _unsaved = true;
    }

    private void SetInstructionPanel(SetInstructionPanel command)
    {
        PlayedCareer.InstructionPanel = command.State;
        _unsaved = true;
    }

    private void SetOpcodeSheetPanel(SetOpcodeSheetPanel command)
    {
        PlayedCareer.OpcodeSheetPanel = command.State;
        _unsaved = true;
    }

    /// <summary>The grade a command names, or the standard one a part that declares no grade has when it names none.</summary>
    private string? GradeFor(string partId, string? grade) =>
        _registry.TryGet(partId, out var registered) ? registered.ResolveGrade(grade) : grade;

    /// <summary>Checks what placing any part or wire needs: a free id, a known part and grade, a copy in the inventory.</summary>
    private bool CanTakeNewPart(Command command, int placedId, string partId, string? grade, [NotNullWhen(true)] out RegisteredPart? registered)
    {
        registered = null;
        if (Build.HasId(placedId))
        {
            Reject(command, RejectionKeys.IdTaken, EventArgument.Integer("id", placedId));
            return false;
        }
        if (!Workbench.IsIdNew(placedId))
        {
            Reject(command, RejectionKeys.IdUsed, EventArgument.Integer("id", placedId));
            return false;
        }
        if (!_registry.TryGet(partId, out registered))
        {
            Reject(command, RejectionKeys.UnknownPart, EventArgument.Raw("part", partId));
            return false;
        }

        var name = EventArgument.Key("part", registered.Data.NameKey);
        if (grade is null)
        {
            Reject(command, RejectionKeys.GradeNeeded, name);
            return false;
        }
        if (grade is not null && !registered.HasGrade(grade))
        {
            Reject(command, RejectionKeys.UnknownGrade, name, EventArgument.Raw("grade", grade));
            return false;
        }
        if (PlayedCareer.Inventory.Count(partId, grade) == 0)
        {
            Reject(command, RejectionKeys.NotInInventory, name);
            return false;
        }
        return true;
    }

    /// <summary>Where a planted pin's hole is on the workbench, in thousandths of an inch.</summary>
    private (double X, double Y) At(PlantedPin pin) => BuildGeometry.At(Build, Data, pin);

    /// <summary>How far apart two holes of the build are, in thousandths of an inch.</summary>
    private double Distance(PlantedPin first, PlantedPin second)
    {
        var (a, b) = (At(first), At(second));
        return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }

    /// <summary>
    /// Checks the two ends of a wire or cable: as many plugs as it has conductors, each end on one holder (holes of one part, or
    /// pins of one part), a straight row at the pin pitch from plug 1 along the end's Orientation, no conductor from a plug to
    /// itself, every pin there, every hole free and taken once.
    /// </summary>
    private bool CheckWireEnds(Command command, WireEnd from, WireEnd to, int conductors, string partName, int? ownWire = null)
    {
        if (from.Plugs.Count != conductors || to.Plugs.Count != conductors)
        {
            Reject(command, RejectionKeys.CableWrongPlugCount, EventArgument.Key("part", partName), EventArgument.Integer("conductors", conductors));
            return false;
        }
        for (var i = 0; i < conductors; i++)
        {
            if (from.Plugs[i] == to.Plugs[i])
            {
                Reject(command, RejectionKeys.WireEndsTogether);
                return false;
            }
        }
        if (!CheckEndHolder(command, from) || !CheckEndHolder(command, to)) return false;

        var holes = new HashSet<(int, string)>();
        foreach (var plug in from.Plugs.Concat(to.Plugs))
        {
            if (plug.Hole is not null && !holes.Add((plug.PartId, plug.Hole)))
            {
                Reject(command, RejectionKeys.HoleOccupied, EventArgument.Raw("hole", plug.Hole));
                return false;
            }
        }
        foreach (var plug in from.Plugs.Concat(to.Plugs))
        {
            if (!CheckWireEnd(command, plug, ownWire)) return false;
        }
        return conductors == 1 || (CheckRow(command, from) && CheckRow(command, to));
    }

    /// <summary>An end's plugs are all holes or all pins, of a single part.</summary>
    private bool CheckEndHolder(Command command, WireEnd end)
    {
        var first = end.First;
        foreach (var plug in end.Plugs)
        {
            if ((plug.Hole is null) != (first.Hole is null))
            {
                Reject(command, RejectionKeys.CableEndMixed);
                return false;
            }
            if (plug.PartId != first.PartId)
            {
                Reject(command, RejectionKeys.CableEndStraddles);
                return false;
            }
        }
        return true;
    }

    /// <summary>Plug <c>i</c> lies <c>i</c> pin pitches from plug 1, along the way the end's Orientation runs.</summary>
    private bool CheckRow(Command command, WireEnd end)
    {
        var (dx, dy) = end.Orientation.Rotate(1, 0);
        var start = PlugAt(end.First);
        for (var i = 1; i < end.Plugs.Count; i++)
        {
            var at = PlugAt(end.Plugs[i]);
            if (Math.Abs(at.X - (start.X + i * Package.PinPitchMils * dx)) > 0.5 || Math.Abs(at.Y - (start.Y + i * Package.PinPitchMils * dy)) > 0.5)
            {
                Reject(command, RejectionKeys.CableEndNotARow);
                return false;
            }
        }
        return true;
    }

    private (double X, double Y) PlugAt(CircuitPoint plug) => BuildGeometry.PlugAt(Build, Data, plug);

    private bool CheckWireEnd(Command command, CircuitPoint end, int? ownWire)
    {
        if (end.Hole is not null)
            return CheckFreeHole(command, end.PartId, end.Hole, ownWire);

        if (!Build.TryGetPart(end.PartId, out var part) || !_registry.TryGet(part.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", end.PartId));
            return false;
        }
        if (end.Pin > registered.Data.Pins.Count || !registered.Data.HasLeg(end.Pin))
        {
            Reject(command, RejectionKeys.NoSuchPin, EventArgument.Integer("pin", end.Pin));
            return false;
        }
        if (registered.Data.IsProbePin(end.Pin))
        {
            Reject(command, RejectionKeys.ProbePin);
            return false;
        }
        return true;
    }

    private bool CheckFreeHole(Command command, int holderId, string hole, int? ownWire = null)
    {
        if (!Build.TryGetPart(holderId, out var holder) || !_registry.TryGet(holder.PartId, out var registered))
        {
            Reject(command, RejectionKeys.NoSuchPart, EventArgument.Integer("id", holderId));
            return false;
        }
        if (!registered.HasHole(hole, holder.Grade))
        {
            Reject(command, RejectionKeys.NoSuchHole, EventArgument.Raw("hole", hole));
            return false;
        }
        if (Build.Occupant(holderId, hole) is { } occupant && occupant != ownWire)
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

    /// <summary>
    /// A change to the build, or the power switched, breaks every open trial: the validations start judging again from now,
    /// with new judges once the circuit is loaded.
    /// </summary>
    private void BreakTrials()
    {
        ClearRuns();
        _trialsBrokenAt = _engine?.Now ?? 0;
    }

    /// <summary>
    /// Starts every validation whose interface part is on the build just loaded: a new judge per validation and per
    /// copy of the part, or one for every copy of it, ordered along the workbench, for a validation that reads them all;
    /// watching from now on.
    /// </summary>
    /// <param name="keepRunning">Whether the validations already judging go on with their judges and trials, as when a tech unlocks.</param>
    private void StartValidations(bool keepRunning = false)
    {
        var engine = _engine!;
        var running = keepRunning ? _runs.ToList() : [];
        ClearRuns();
        _validationsStale = false;
        var judged = JudgedValidations();
        if (_techs.Validations.Count == 0 || _career is null || judged.Count == 0)
        {
            Release(engine, running, []);
            return;
        }

        var watching = new Dictionary<int, List<(ValidationRun Run, int Copy)>>();
        var started = new List<ValidationRun>();
        foreach (var instance in _techs.Validations)
        {
            if (!judged.Contains(instance.Key)) continue;
            var validation = instance.Validation;
            var goingOn = false;
            foreach (var run in running)
            {
                if (run.Instance != instance) continue;
                goingOn = true;
                _runs.Add(run);
                for (var c = 0; c < run.PartIds.Length; c++)
                    Watching(run.PartIds[c]).Add((run, c));
            }
            if (goingOn) continue;
            var copies = new List<PlacedPart>();
            foreach (var part in Build.Parts)
            {
                if (part.PartId == validation.InterfacePart && engine.HasPart(part.Id))
                    copies.Add(part);
            }
            if (copies.Count == 0) continue;

            if (validation.ReadsEveryCopy)
            {
                copies.Sort((a, b) =>
                {
                    var (first, second) = (WhereAlong(a), WhereAlong(b));
                    var across = first.X.CompareTo(second.X);
                    return across != 0 ? across : first.Y.CompareTo(second.Y);
                });
                var ids = new int[copies.Count];
                for (var c = 0; c < ids.Length; c++)
                    ids[c] = copies[c].Id;
                var run = new ValidationRun(instance, ids, this);
                _runs.Add(run);
                started.Add(run);
                for (var c = 0; c < ids.Length; c++)
                    Watching(ids[c]).Add((run, c));
            }
            else
            {
                foreach (var part in copies)
                {
                    var run = new ValidationRun(instance, [part.Id], this);
                    _runs.Add(run);
                    started.Add(run);
                    Watching(part.Id).Add((run, 0));
                }
            }
        }

        foreach (var (partId, runs) in watching)
        {
            IPartObserver observer = runs.Count == 1 ? runs[0].Run : new PartObservers([.. runs.Select(each => (IPartObserver)each.Run)]);
            if (engine.Observe(partId, observer) is not { } observed) continue;
            foreach (var (run, copy) in runs)
                run.Watch(copy, observed);
        }
        foreach (var run in started)
            run.Begin();
        Release(engine, running, watching.Keys);

        List<(ValidationRun, int)> Watching(int partId)
        {
            if (!watching.TryGetValue(partId, out var list))
                watching[partId] = list = [];
            return list;
        }
    }

    /// <summary>
    /// Stops the engine from calling the observers of the parts only the runs let go watched: their validation has no
    /// success condition left to meet.
    /// </summary>
    private static void Release(SimulationEngine engine, List<ValidationRun> running, IEnumerable<int> stillWatched)
    {
        if (running.Count == 0) return;
        var kept = new HashSet<int>(stillWatched);
        foreach (var run in running)
        {
            foreach (var partId in run.PartIds)
            {
                if (!kept.Contains(partId))
                    engine.Observe(partId, null);
            }
        }
    }

    /// <summary>Where a part lies along the workbench, to order the copies a judge reads: its first pin's hole, or its own position.</summary>
    private (double X, double Y) WhereAlong(PlacedPart part)
    {
        foreach (var pin in part.PlantedPins)
        {
            if (pin.Pin == 1) return At(pin);
        }
        return part.PlantedPins.Count > 0 ? At(part.PlantedPins[0]) : (part.Position.XMils, part.Position.YMils);
    }

    /// <summary>
    /// The keys of the validations some unlocked tech of the career still has a success condition on, not yet met: the only
    /// ones a judge runs for. Makes the list of those conditions the trials are checked against, and everything meeting
    /// one will need: the career's room for it and the buffers, so that nothing allocates when a trial meets a condition.
    /// </summary>
    private HashSet<string> JudgedValidations()
    {
        var judged = new HashSet<string>();
        var active = new List<ActiveCondition>();
        var widest = 0;
        if (_career is not null)
        {
            foreach (var tech in _techs.Techs)
            {
                if (!_career.IsUnlocked(tech.Id)) continue;
                var unmet = 0;
                var records = 0;
                foreach (var condition in tech.SuccessConditions)
                {
                    if (_career.IsConditionMet(tech.Id, condition)) continue;
                    judged.Add(condition.ValidationKey);
                    active.Add(new ActiveCondition(tech, condition));
                    var metrics = _techs.TryGetValidation(condition.ValidationKey, out var validation) ? validation.Metrics.Count : 0;
                    unmet++;
                    records += metrics;
                    widest = Math.Max(widest, metrics);
                }
                if (unmet > 0)
                    _career.MakeRoomToMeet(tech.Id, unmet, records);
            }
        }
        _active = [.. active];
        if (_trialValues.Length < widest)
            _trialValues = new KeyValuePair<string, double>[widest];
        _succeededTechs.EnsureCapacity(active.Count);
        return judged;
    }

    /// <summary>A success condition of an unlocked tech, still to meet when the judges were last refreshed.</summary>
    private sealed class ActiveCondition(TechData tech, SuccessCondition condition)
    {
        public TechData Tech { get; } = tech;

        public SuccessCondition Condition { get; } = condition;
    }

    /// <summary>
    /// Once a tech with success conditions unlocked, its validations start judging: new judges, started now; and once
    /// the last success condition on a validation is met, its judge goes. The validations still judging go on, their
    /// trials unbroken. Done between two slices, never inside a judge's call.
    /// </summary>
    private void RefreshValidations()
    {
        if (!_validationsStale) return;
        _validationsStale = false;
        if (_engine is { IsStopped: false })
            StartValidations(keepRunning: true);
    }

    /// <summary>Lets the runs go, keeping their last gaps for the hints.</summary>
    private void ClearRuns()
    {
        foreach (var run in _runs)
        {
            if (run.LastGap is not null && LastGapOf(run.Key) is { } latest)
                _lastGaps[run.Key] = latest;
        }
        _runs.Clear();
    }

    /// <summary>The gap a run of the validation saw last, the latest of its copies; none if no run saw one.</summary>
    private Gap? LastGapOf(string validationId)
    {
        ValidationRun? latest = null;
        foreach (var run in _runs)
        {
            if (run.Key == validationId && run.LastGap is not null && (latest is null || run.LastGapTime > latest.LastGapTime))
                latest = run;
        }
        return latest?.LastGap;
    }

    // ---- Hints. ----

    /// <summary>Answers a hint with what the judges of the tech's validations saw; changes nothing.</summary>
    private void Answer(AskHint command)
    {
        if (!_techs.TryGet(command.TechId, out var tech))
        {
            Reject(command, RejectionKeys.NoSuchTech, EventArgument.Raw("tech", command.TechId));
            return;
        }

        var seen = new List<WhatTheJudgeSaw>();
        foreach (var validationId in tech.Validations)
        {
            // A judge that no longer looks at the build for this tech says no more of what it saw.
            if (!_techs.TryGetValidation(validationId, out var validation) || !PlayedCareer.HasUnmetConditionOn(tech, validationId))
                continue;
            var watching = false;
            var trialOpen = false;
            foreach (var run in _runs)
            {
                if (run.Key != validationId) continue;
                watching = true;
                trialOpen |= run.IsTrialOpen;
            }
            var gap = LastGapOf(validationId) ?? (_lastGaps.TryGetValue(validationId, out var kept) ? kept : null);
            var part = _registry.TryGet(validation.InterfacePart, out var registered) ? registered.Data.NameKey : validation.InterfacePart;
            seen.Add(new WhatTheJudgeSaw(validationId, part, watching, trialOpen, gap));
        }
        _events.Enqueue(new HintGiven(command.Id, tech.Id, seen));
    }

    /// <summary>A trial completed: it may meet success conditions, which keep its metrics as their tech's records.</summary>
    void ITrialListener.TrialCompleted(ValidationRun run, TrialMeasure trial)
    {
        // Nothing here allocates unless a tech succeeds, which tells the view: a trial may complete every few hundred cycles.
        var career = PlayedCareer;
        var active = _active;
        var metrics = run.Validation.Metrics;
        var validationId = run.Key;
        var values = _trialValues;
        var measured = 0;
        var anyMet = false;
        _succeededTechs.Clear();
        for (var a = 0; a < active.Length; a++)
        {
            var candidate = active[a];
            if (candidate.Condition.ValidationKey != validationId || career.IsConditionMet(candidate.Tech.Id, candidate.Condition)) continue;

            if (measured == 0)
            {
                // Each metric is measured once, whatever the number of conditions on the validation.
                for (var m = 0; m < metrics.Count; m++)
                    values[m] = new(metrics[m].Id, metrics[m].Measure(trial));
                measured = metrics.Count;
            }
            var value = double.NaN;
            for (var m = 0; m < measured; m++)
            {
                if (values[m].Key == candidate.Condition.Metric)
                    value = values[m].Value;
            }
            if (double.IsNaN(value) || !candidate.Condition.IsReachedBy(value)) continue;
            if (!career.MeetCondition(candidate.Tech, candidate.Condition, values.AsSpan(0, measured))) continue;

            anyMet = true;
            _careerChanged = _unsaved = true;
            // The judge leaves the main build at the next refresh, between two slices, if no condition still needs it.
            _validationsStale = true;
            if (career.HasSucceeded(candidate.Tech))
                _succeededTechs.Add(candidate.Tech);
        }
        if (anyMet && _succeededTechs.Count > 0)
            TechsSucceeded(_succeededTechs);
    }

    /// <summary>
    /// Techs just succeeded: they are announced, and the techs that unlock on it unlock. The last tech unlocked tells the
    /// first that succeeded, so one announcement says both; the others tell their own. Allocates, for the messages to the
    /// view and what an unlock hands out: once per tech, never while a trial merely completes.
    /// </summary>
    private void TechsSucceeded(List<TechData> succeededTechs)
    {
        var career = PlayedCareer;
        var succeeded = new List<TechSucceeded>(succeededTechs.Count);
        foreach (var tech in succeededTechs)
            succeeded.Add(new TechSucceeded(tech.Id, tech.NameKey));

        var ready = career.UnlockReadyTechs(_techs);
        // The first succeeded tech rides on the last unlock when there is one; the others are told on their own.
        var rides = ready.Count > 0 && succeeded.Count > 0;
        for (var s = rides ? 1 : 0; s < succeeded.Count; s++)
            _events.Enqueue(succeeded[s]);
        for (var t = 0; t < ready.Count; t++)
            Unlocked(ready[t], rides && t == ready.Count - 1 ? succeeded[0] : null);
    }

    /// <summary>Compiles the build into a new topology and, while switched on, hands the circuit to the engine.</summary>
    private void Recompile()
    {
        var circuit = CircuitOf(Build, withChips: _engine is not null);
        var nets = new CircuitNets(circuit);

        var parts = ImmutableArray.CreateBuilder<TopologyPart>(Build.PartCount);
        var visualOffset = 0;
        var readingOffset = 0;
        var elementOffset = 0;
        var pinOffset = 0;
        foreach (var part in Build.Parts)
        {
            var data = Data(part.PartId);
            var netOfPin = new int[data.Pins.Count];
            for (var pin = 1; pin <= netOfPin.Length; pin++)
                netOfPin[pin - 1] = part.IsInSocket ? -1 : nets.NetOf(CircuitPoint.AtPin(part.Id, pin));
            var controls = new int[data.Controls.Count];
            for (var c = 0; c < controls.Length; c++)
                controls[c] = Build.ControlValue(part.Id, data.Controls[c].Id);

            parts.Add(new TopologyPart(part, data, [.. netOfPin], [.. controls], visualOffset, readingOffset)
            {
                ElementOffset = elementOffset,
                PinOffset = pinOffset,
                BurntElements = [.. BurntElements(Build, part.Id, data)],
                IsWholeBurnt = Build.IsWholeBurnt(part.Id),
                DamageStep = Build.DamageStep(part.Id),
            });
            visualOffset += data.VisualChannels.Count;
            readingOffset += data.Reading?.Size ?? 0;
            elementOffset += data.ElementCount;
            pinOffset += netOfPin.Length;
        }

        var wires = ImmutableArray.CreateBuilder<TopologyWire>(Build.WireCount);
        foreach (var wire in Build.Wires)
        {
            var netOfConductor = ImmutableArray.CreateBuilder<int>(wire.Conductors);
            foreach (var plug in wire.From.Plugs)
                netOfConductor.Add(nets.NetOf(plug));
            wires.Add(new TopologyWire(wire, netOfConductor.MoveToImmutable()));
        }

        _topology = new Topology(_topology.Version + 1, parts.MoveToImmutable(), wires.MoveToImmutable(), nets.NetCount, nets);

        if (_engine is not null)
            Load(circuit);
    }

    /// <summary>Hands a circuit to the engine; its nets start a new window for the snapshot's fractions.</summary>
    private void Load(Circuit circuit)
    {
        var engine = _engine!;
        // Parts that stay in place keep their old judges' observers until new ones replace them.
        ClearRuns();
        engine.Load(circuit);
        if (!engine.IsStopped)
            StartValidations();
        _timeAtOneAtSnapshot = new long[engine.NetCount];
        _visualSumsAtSnapshot = new double[_topology.VisualCount];
        _simulatedTimeAtSnapshot = engine.Now;
        TakeReports();
    }

    private Circuit CircuitOf(Build build, bool withChips)
    {
        // Where pins lie and how long wires are only say something to a probe, a capacitor or an output whose edges may ring:
        // without one, they are not worked out.
        var measured = build.Parts.Any(part => Data(part.PartId) is var data
            && (data is { Probes.Count: > 0 } or { Decoupling: not null } || data.Pins.Any(pin => pin is { EdgeNanoseconds: > 0, OutputOhms: > 0 })));
        var parts = new List<CircuitPart>(build.PartCount);
        foreach (var part in build.Parts)
        {
            // A chip in a socket is out of the circuit.
            if (part.IsInSocket)
                continue;
            var chip = withChips ? _chips.GetValueOrDefault(part.Id) : null;
            var data = Data(part.PartId);
            var controls = new int[data.Controls.Count];
            for (var c = 0; c < controls.Length; c++)
                controls[c] = build.ControlValue(part.Id, data.Controls[c].Id);
            parts.Add(new CircuitPart(
                part.Id, data, chip, part.PlantedPins, data.Grade(part.Grade), controls, build.Content(part.Id), BurntElements(build, part.Id, data),
                Burnt: build.IsWholeBurnt(part.Id), Damage: build.DamageStep(part.Id))
            {
                PinPlaces = measured ? BuildGeometry.PinPlaces(build, Data, part) : null,
            });
        }

        var wires = new List<CircuitWire>(build.WireCount);
        foreach (var wire in build.Wires)
            wires.Add(new CircuitWire(wire.Id, wire.From.Plugs, wire.To.Plugs, wire.Bends) { LengthMils = measured ? BuildGeometry.LengthMils(build, Data, wire) : 0 });
        return new Circuit(parts, wires);
    }

    /// <summary>The elements of a part that burnt out, but those its data no longer has.</summary>
    private static IReadOnlyList<int> BurntElements(Build build, int partId, PartData data) =>
        [.. build.BurntElements(partId).Where(element => element < data.ElementCount)];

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

        var seed = PlayedCareer.MainWorkbench.LastSeed!.Value;
        _engine = new SimulationEngine(seed);
        BreakTrials();
        _events.Enqueue(new PoweredOn(seed, replayed));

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
        BreakTrials();
    }

    // ---- Saving. ----

    /// <summary>
    /// Saves the career when a tech unlocked, or when it changed and the interval has passed since the last save;
    /// otherwise wakes the thread in time for the next one.
    /// </summary>
    private TimeSpan SaveIfDue(TimeSpan wait)
    {
        if (!_unsaved && !_saveNow) return wait;

        var sinceLastSave = _time.GetElapsedTime(_lastSave);
        if (_saveNow || sinceLastSave >= _saveInterval)
        {
            Save();
            return wait;
        }

        var untilSave = _saveInterval - sinceLastSave;
        if (untilSave < ShortestWait) untilSave = ShortestWait;
        return wait == Timeout.InfiniteTimeSpan || untilSave < wait ? untilSave : wait;
    }

    private void SaveIfUnsaved()
    {
        // Commands of the batch being applied may have changed it already.
        if (_buildChanged || _careerChanged)
            _unsaved = true;
        if (_unsaved || _saveNow)
            Save();
    }

    /// <summary>Saves the career played, powered off; a failure is told, and the next save tries again.</summary>
    private void Save()
    {
        _saveNow = false;
        _lastSave = _time.GetTimestamp();
        if (_data is null || _career is null) return;

        _careerId ??= _data.NewCareerId();
        try
        {
            _data.SaveCareer(_careerId, _career, _registry, _time.GetUtcNow());
            _unsaved = false;
        }
        catch (SaveRefusedException refused)
        {
            _events.Enqueue(new SaveFailed(_careerId, refused.MessageKey, refused.Arguments));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _events.Enqueue(new SaveFailed(_careerId, SaveFailed.DiskRefusedKey, [EventArgument.Raw("reason", exception.Message)]));
        }
    }

    // ---- The snapshot. ----

    /// <summary>The trial of each validation: of its judges, one per copy of its interface part, the open one furthest along.</summary>
    private void PublishTrials(Snapshot snapshot)
    {
        var validations = _techs.Validations;
        var trials = snapshot.WritableTrials(validations.Count);
        // Indexed: a foreach over the interface boxes its enumerator.
        for (var v = 0; v < trials.Length; v++)
        {
            var validation = validations[v];
            ValidationRun? shown = null;
            foreach (var run in _runs)
            {
                if (run.Instance != validation) continue;
                if (shown is null || (run.IsTrialOpen && (!shown.IsTrialOpen || run.Progress > shown.Progress)))
                    shown = run;
            }
            trials[v] = new TrialState(
                validation.Key, shown?.Progress ?? 0, shown?.TrialLength ?? 0, shown is { IsTrialOpen: true } ? shown.TrialStart : 0);
        }
        snapshot.TrialsBrokenAt = _trialsBrokenAt;
    }

    private void Publish()
    {
        var snapshot = _snapshots.WriteBuffer;
        snapshot.Sequence = ++_sequence;
        snapshot.LastCommandId = _lastCommandId;
        snapshot.IsPowered = _engine is not null;
        snapshot.IsRunning = _engine is not null && TargetSpeed > 0;
        snapshot.Seed = _career?.MainWorkbench.LastSeed ?? 0;
        snapshot.SimulatedTime = _engine?.Now ?? 0;
        snapshot.EventCount = _engine?.EventCount ?? 0;
        snapshot.TargetSpeed = TargetSpeed;
        snapshot.AchievedSpeed = _achievedSpeed;
        snapshot.Topology = _topology;
        snapshot.Career = _careerSummary;
        snapshot.Undo = _undoSummary;
        PublishTrials(snapshot);
        snapshot.Size(_topology);

        var values = snapshot.WritableNetValues;
        var fractions = snapshot.WritableNetFractionsAtOne;
        var visuals = snapshot.WritablePartVisuals;
        visuals.Clear();
        if (_engine is { } engine)
        {
            var window = engine.Now - _simulatedTimeAtSnapshot;
            if (_visualSumsAtSnapshot.Length == visuals.Length)
            {
                foreach (var part in _topology.Parts)
                {
                    for (var c = 0; c < part.Data.VisualChannels.Count; c++)
                    {
                        var at = part.VisualOffset + c;
                        var sum = engine.VisualSum(part.Part.Id, c);
                        visuals[at] = window > 0
                            ? (float)((sum - _visualSumsAtSnapshot[at]) / window)
                            : (float)engine.Visual(part.Part.Id, c);
                        _visualSumsAtSnapshot[at] = sum;
                    }
                }
            }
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
        var readings = snapshot.WritableReadings;
        readings.Clear();
        if (_engine is { } running)
        {
            foreach (var part in _topology.Parts)
            {
                if (part.Data.Reading is not { } layout)
                    continue;
                running.ReadingOf(part.Part.Id).CopyTo(readings.Slice(part.ReadingOffset, layout.Size));
            }
        }

        var overloads = snapshot.WritableOverloads;
        overloads.Clear();
        if (_engine is { } overloaded)
        {
            foreach (var part in _topology.Parts)
            {
                for (var e = 0; e < part.Data.ElementCount; e++)
                    overloads[part.ElementOffset + e] = (float)overloaded.Overload(part.Part.Id, e);
            }
        }

        // The Heat of each chip, 1 for a burnt one.
        var heats = snapshot.WritableHeats;
        heats.Clear();
        if (_engine is { } heating)
        {
            var parts = _topology.Parts;
            for (var p = 0; p < parts.Length; p++)
                heats[p] = (float)heating.Heat(parts[p].Part.Id);
        }

        // Every pin that was in conflict since the previous snapshot, the conflict going on now included.
        var conflicts = snapshot.WritablePinConflicts;
        conflicts.Clear();
        if (_engine is { } conflicting)
        {
            foreach (var part in _topology.Parts)
                conflicting.TakePinConflicts(part.Part.Id, conflicts.Slice(part.PinOffset, part.NetOfPin.Length));
        }

        _snapshots.Publish();
    }
}
