using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Validations;

/// <summary>
/// One validation running on one interface part of the running main build, or on every copy of it for a validation that
/// reads them all (<see cref="IValidation.ReadsEveryCopy"/>): its judge, its generator if any, and the trial the judge's
/// answers make. Made at power-on and each time the build changes, which breaks the trial; the engine calls it after
/// each call to one of its parts' chips. Allocates nothing once made.
/// </summary>
internal sealed class ValidationRun : IPartObserver, IJudgeContext, IGeneratorContext
{
    private readonly IJudge _judge;
    private readonly IGenerator? _generator;
    private readonly ITrialListener _listener;
    private readonly IObservedPart?[] _copies;
    private IObservedPart? _part;

    /// <param name="instance">The validation, for its values.</param>
    /// <param name="partIds">The ids of the copies of its interface part it reads, in the order its judge sees them: one unless it reads every copy.</param>
    /// <param name="listener">Told of each complete trial.</param>
    public ValidationRun(ValidationInstance instance, IReadOnlyList<int> partIds, ITrialListener listener)
    {
        Instance = instance;
        var validation = instance.Validation;
        PartIds = [.. partIds];
        _copies = new IObservedPart?[PartIds.Length];
        TrialLength = Math.Max(1, validation.TrialLength);
        _listener = listener;
        _judge = validation.CreateJudge();
        _generator = validation.CreateGenerator();
    }

    /// <summary>The validation it runs, for its values.</summary>
    public ValidationInstance Instance { get; }

    /// <summary>The validation it runs, configured for its values.</summary>
    public IValidation Validation => Instance.Validation;

    /// <summary>The key of the validation it runs, which its trials and gaps are told by.</summary>
    public string Key => Instance.Key;

    /// <summary>The ids of the copies of its interface part it reads, in the build.</summary>
    public int[] PartIds { get; }

    /// <summary>How many work units make a complete trial.</summary>
    public int TrialLength { get; }

    /// <summary>Whether a trial is open: the judge started one and nothing broke it since.</summary>
    public bool IsTrialOpen { get; private set; }

    /// <summary>The open trial's work units so far; 0 when none is open.</summary>
    public int Progress { get; private set; }

    /// <summary>When the open trial started, in simulated nanoseconds since power-on.</summary>
    public long TrialStart { get; private set; }

    /// <summary>How many trials completed since the run was made.</summary>
    public int CompleteTrials { get; private set; }

    /// <summary>What the judge expected and received when it last broke a trial, for the hints; none yet.</summary>
    public Gap? LastGap { get; private set; }

    /// <summary>When the judge last broke a trial.</summary>
    public long LastGapTime { get; private set; }

    /// <summary>What the engine handed over for one of its copies, by its place in <see cref="PartIds"/>.</summary>
    public void Watch(int copy, IObservedPart part) => _copies[copy] = part;

    /// <summary>The run starts watching its parts, which the engine handed to it (<see cref="Watch"/>).</summary>
    public void Begin()
    {
        _part = _copies.Length > 0 ? _copies[0] : null;
        if (_part is null) return;
        _judge.Begin(this);
        _part = null;
    }

    public void Observe(IObservedPart part)
    {
        _part = part;
        _generator?.Observe(this);
        _judge.Observe(this);
        _part = null;
    }

    // ---- What the judge and the generator see of the part. ----

    private IObservedPart Part => _part ?? throw new InvalidOperationException("A judge's context is valid only during its call.");

    public long Now => Part.Now;

    public NetValue Read(int pin) => Part.Read(pin);

    public double Voltage(int pin) => Part.Voltage(pin);

    public double Current(int element) => Part.Current(element);

    public ReadOnlySpan<double> Reading => Part.Reading;

    public bool SharesPieceOfMetal(int pin, string partId, int otherPin) => Part.SharesPieceOfMetal(pin, partId, otherPin);

    public int Copies => _copies.Length;

    public NetValue ReadCopy(int copy, int pin) => Copy(copy) is { } part ? part.Read(pin) : NetValue.Z;

    public double VoltageOfCopy(int copy, int pin) => Copy(copy)?.Voltage(pin) ?? 0;

    public double CurrentOfCopy(int copy, int element) => Copy(copy)?.Current(element) ?? 0;

    private IObservedPart? Copy(int copy)
    {
        if ((uint)copy >= (uint)_copies.Length)
            throw new ArgumentOutOfRangeException(nameof(copy), copy, $"The judge reads {_copies.Length} copies.");
        _ = Part;
        return _copies[copy];
    }

    public SeededRandom Random => Part.Random;

    public void Drive(int pin, NetValue value) => Part.Drive(pin, value);

    // ---- What the judge says. ----

    public void StartTrial()
    {
        if (IsTrialOpen) return;
        IsTrialOpen = true;
        Progress = 0;
        TrialStart = Now;
    }

    public void WorkUnit()
    {
        if (!IsTrialOpen) return;
        if (++Progress < TrialLength) return;

        var now = Now;
        var trial = new TrialMeasure(Progress, TrialStart, now);
        CompleteTrials++;
        Progress = 0;
        TrialStart = now;
        _listener.TrialCompleted(this, trial);
    }

    public void Break(in Gap gap)
    {
        LastGap = gap;
        LastGapTime = Now;
        IsTrialOpen = false;
        Progress = 0;
    }
}

/// <summary>Several runs watching the same part, called in turn.</summary>
internal sealed class PartObservers(IPartObserver[] observers) : IPartObserver
{
    public void Observe(IObservedPart part)
    {
        foreach (var observer in observers)
            observer.Observe(part);
    }
}

/// <summary>Hears of each complete trial, to take its metrics.</summary>
internal interface ITrialListener
{
    /// <summary>A trial completed; the next one has started.</summary>
    void TrialCompleted(ValidationRun run, TrialMeasure trial);
}
