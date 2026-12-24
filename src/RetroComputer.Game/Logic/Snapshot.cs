using RetroComputer.Modding;

namespace RetroComputer.Game.Logic;

/// <summary>
/// The continuous state of the workbench, on the snapshot channel: skipping one loses nothing. The logic
/// thread publishes one at the end of a slice when the view asked for it, into one of three buffers it
/// reuses; the view reads it and keeps it no longer than its next read, after which the logic thread
/// writes into it again.
/// </summary>
public sealed class Snapshot
{
    private NetValue[] _netValues = [];
    private float[] _netFractionsAtOne = [];
    private float[] _partVisuals = [];
    private double[] _readings = [];
    private float[] _overloads = [];
    private bool[] _pinConflicts = [];
    private float[] _heats = [];
    private TrialState[] _trials = [];
    private int _trialCount;
    private int _netCount;
    private int _visualCount;
    private int _readingSize;
    private int _elementCount;
    private int _pinCount;
    private int _partCount;

    internal Snapshot()
    {
    }

    /// <summary>Its number: each snapshot published has a higher one.</summary>
    public long Sequence { get; internal set; }

    /// <summary>The number of the last command applied (or refused); every command up to it is in this snapshot.</summary>
    public long LastCommandId { get; internal set; }

    /// <summary>Whether the workbench is switched on.</summary>
    public bool IsPowered { get; internal set; }

    /// <summary>Whether the simulation is advancing: switched on, at a simulation speed above zero.</summary>
    public bool IsRunning { get; internal set; }

    /// <summary>The seed of the current run, or of the last one while switched off; 0 before any power-on.</summary>
    public ulong Seed { get; internal set; }

    /// <summary>The simulated time, in nanoseconds since power-on.</summary>
    public long SimulatedTime { get; internal set; }

    /// <summary>
    /// How many events the engine delivered since power-on: the build's count of steps, until a CPU
    /// gives it a cycle count.
    /// </summary>
    public long EventCount { get; internal set; }

    /// <summary>The simulation speed asked for: simulated seconds per real second.</summary>
    public double TargetSpeed { get; internal set; }

    /// <summary>The simulation speed reached lately; 0 while switched off.</summary>
    public double AchievedSpeed { get; internal set; }

    /// <summary>The build and how its pins map to nets; the same instance as long as the build does not change.</summary>
    public Topology Topology { get; internal set; } = Topology.Empty;

    /// <summary>The career's money, inventory and unlocked techs; the same instance as long as they do not change.</summary>
    public CareerSummary Career { get; internal set; } = null!;

    /// <summary>What can be undone and redone on the workbench; the same instance as long as its steps do not change.</summary>
    public UndoSummary Undo { get; internal set; } = UndoSummary.None;

    /// <summary>The current trial of every validation the mods give and the techs use (one for each set of values of a validation's parameters), in the order of <see cref="TechTree.Validations"/>, judged or not.</summary>
    public ReadOnlySpan<TrialState> Trials => _trials.AsSpan(0, _trialCount);

    /// <summary>The current trial of one validation, by its key (<see cref="SuccessCondition.ValidationKey"/>); an empty one for a validation no mod gives.</summary>
    public TrialState TrialOf(string validationId)
    {
        foreach (var trial in Trials)
        {
            if (trial.ValidationId == validationId)
                return trial;
        }
        return new TrialState(validationId, 0, 0, 0);
    }

    /// <summary>
    /// When every trial was last broken at once, in simulated nanoseconds since power-on: at power-on, or when the build
    /// last changed while it ran. Operating a control breaks none.
    /// </summary>
    public long TrialsBrokenAt { get; internal set; }

    /// <summary>Each net's value at the end of the slice, by net number; <see cref="NetValue.Z"/> while switched off.</summary>
    public ReadOnlySpan<NetValue> NetValues => _netValues.AsSpan(0, _netCount);

    /// <summary>Each net's fraction of simulated time at 1 since the previous snapshot, from 0 to 1.</summary>
    public ReadOnlySpan<float> NetFractionsAtOne => _netFractionsAtOne.AsSpan(0, _netCount);

    /// <summary>
    /// Each part's visual values (an LED's brightness) averaged over the same window, at the offsets the
    /// <see cref="Topology"/> gives. Zero until the contract lets a part set them.
    /// </summary>
    public ReadOnlySpan<float> PartVisuals => _partVisuals.AsSpan(0, _visualCount);

    /// <summary>
    /// Each instrument's fixed-size reading as its chip last wrote it (<see cref="IChipContext.Reading"/>), at the
    /// offsets the <see cref="Topology"/> gives; zeros while switched off.
    /// </summary>
    public ReadOnlySpan<double> Readings => _readings.AsSpan(0, _readingSize);

    /// <summary>
    /// The overload of each element of each part at the end of the slice, from 0 to 1, at which it burns out, at the offsets
    /// the <see cref="Topology"/> gives, which also says which burnt out; 0 for those, for one that never burns out and
    /// while switched off.
    /// </summary>
    public ReadOnlySpan<float> Overloads => _overloads.AsSpan(0, _elementCount);

    /// <summary>
    /// Whether each pin of each part was in conflict at any time since the previous snapshot (it drove strongly a net whose
    /// strong drivers disagreed), the conflict going on now included, at the offsets the <see cref="Topology"/> gives
    /// (<see cref="TopologyPart.PinOffset"/>); so a conflict shorter than a frame is not lost. All false while switched off.
    /// </summary>
    public ReadOnlySpan<bool> PinConflicts => _pinConflicts.AsSpan(0, _pinCount);

    /// <summary>
    /// The Heat of each part, from 0 to 1, by the part's place in <see cref="Topology"/>'s parts: 0 for a part that does not heat
    /// and while switched off, 1 for a chip burnt out. The same for every chip, a mod's included.
    /// </summary>
    public ReadOnlySpan<float> Heats => _heats.AsSpan(0, _partCount);

    /// <summary>
    /// Sizes the arrays for a topology, growing them only when they are too small, which happens only
    /// after the build changed.
    /// </summary>
    internal void Size(Topology topology)
    {
        _netCount = topology.NetCount;
        _visualCount = topology.VisualCount;
        _readingSize = topology.ReadingSize;
        _elementCount = topology.ElementCount;
        _pinCount = topology.PinCount;
        _partCount = topology.PartCount;
        if (_netValues.Length < _netCount)
        {
            _netValues = new NetValue[_netCount];
            _netFractionsAtOne = new float[_netCount];
        }
        if (_partVisuals.Length < _visualCount)
            _partVisuals = new float[_visualCount];
        if (_readings.Length < _readingSize)
            _readings = new double[_readingSize];
        if (_overloads.Length < _elementCount)
            _overloads = new float[_elementCount];
        if (_pinConflicts.Length < _pinCount)
            _pinConflicts = new bool[_pinCount];
        if (_heats.Length < _partCount)
            _heats = new float[_partCount];
    }

    /// <summary>The trials to write, one per validation; the array is made once, as a loop's validations never change.</summary>
    internal Span<TrialState> WritableTrials(int count)
    {
        if (_trials.Length < count)
            _trials = new TrialState[count];
        _trialCount = count;
        return _trials.AsSpan(0, count);
    }

    internal Span<NetValue> WritableNetValues => _netValues.AsSpan(0, _netCount);

    internal Span<float> WritableNetFractionsAtOne => _netFractionsAtOne.AsSpan(0, _netCount);

    internal Span<float> WritablePartVisuals => _partVisuals.AsSpan(0, _visualCount);

    internal Span<float> WritableOverloads => _overloads.AsSpan(0, _elementCount);

    internal Span<float> WritableHeats => _heats.AsSpan(0, _partCount);

    internal Span<bool> WritablePinConflicts => _pinConflicts.AsSpan(0, _pinCount);

    internal Span<double> WritableReadings => _readings.AsSpan(0, _readingSize);
}

/// <summary>The current trial of one validation, as the snapshot gives it.</summary>
/// <param name="ValidationId">The validation's key: its id, and the values given to its parameters (<see cref="SuccessCondition.ValidationKey"/>).</param>
/// <param name="Progress">
/// The trial's work units so far: it grows with each work unit, and starts over from 0 when the trial breaks or completes.
/// 0 while none is open. With a judge per copy of the interface part, the trial is the one furthest along.
/// </param>
/// <param name="Length">How many work units the trial needs; 0 while no judge runs for the validation.</param>
/// <param name="Start">
/// When the open trial started, in simulated nanoseconds since power-on: when its judge started it, or when the one before
/// completed. 0 while none is open.
/// </param>
public readonly record struct TrialState(string ValidationId, int Progress, int Length, long Start);
