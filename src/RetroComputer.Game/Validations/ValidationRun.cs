using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Validations;

/// <summary>
/// One validation running on one interface part of the running main build, or on every copy of it for a validation that
/// reads them all (<see cref="IValidation.ReadsEveryCopy"/>): its judge, its generator if any, and the streak the judge's
/// answers make. Made at power-on and each time the build changes, which breaks the streak; the engine calls it after
/// each call to one of its parts' chips. Allocates nothing once made.
/// </summary>
internal sealed class ValidationRun : IPartObserver, IJudgeContext, IGeneratorContext
{
    private readonly IJudge _judge;
    private readonly IGenerator? _generator;
    private readonly IStreakListener _listener;
    private readonly IObservedPart?[] _copies;
    private IObservedPart? _part;

    /// <param name="validation">The validation.</param>
    /// <param name="partIds">The ids of the copies of its interface part it reads, in the order its judge sees them: one unless it reads every copy.</param>
    /// <param name="listener">Told of each complete streak.</param>
    public ValidationRun(IValidation validation, IReadOnlyList<int> partIds, IStreakListener listener)
    {
        Validation = validation;
        PartIds = [.. partIds];
        _copies = new IObservedPart?[PartIds.Length];
        StreakLength = Math.Max(1, validation.StreakLength);
        _listener = listener;
        _judge = validation.CreateJudge();
        _generator = validation.CreateGenerator();
    }

    public IValidation Validation { get; }

    /// <summary>The ids of the copies of its interface part it reads, in the build.</summary>
    public int[] PartIds { get; }

    /// <summary>How many work units make a complete streak.</summary>
    public int StreakLength { get; }

    /// <summary>Whether a streak is open: the judge started one and nothing broke it since.</summary>
    public bool IsStreakOpen { get; private set; }

    /// <summary>The open streak's work units so far; 0 when none is open.</summary>
    public int Progress { get; private set; }

    /// <summary>When the open streak started, in simulated nanoseconds since power-on.</summary>
    public long StreakStart { get; private set; }

    /// <summary>How many streaks completed since the run was made.</summary>
    public int CompleteStreaks { get; private set; }

    /// <summary>What the judge expected and received when it last broke a streak, for the hints; none yet.</summary>
    public Gap? LastGap { get; private set; }

    /// <summary>When the judge last broke a streak.</summary>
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

    public ReadOnlySpan<double> Reading => Part.Reading;

    public int Copies => _copies.Length;

    public NetValue ReadCopy(int copy, int pin)
    {
        if ((uint)copy >= (uint)_copies.Length)
            throw new ArgumentOutOfRangeException(nameof(copy), copy, $"The judge reads {_copies.Length} copies.");
        _ = Part;
        return _copies[copy] is { } part ? part.Read(pin) : NetValue.Z;
    }

    public SeededRandom Random => Part.Random;

    public void Drive(int pin, NetValue value) => Part.Drive(pin, value);

    // ---- What the judge says. ----

    public void StartStreak()
    {
        if (IsStreakOpen) return;
        IsStreakOpen = true;
        Progress = 0;
        StreakStart = Now;
    }

    public void WorkUnit()
    {
        if (!IsStreakOpen) return;
        if (++Progress < StreakLength) return;

        var now = Now;
        var streak = new StreakMeasure(Progress, StreakStart, now);
        CompleteStreaks++;
        Progress = 0;
        StreakStart = now;
        _listener.StreakCompleted(this, streak);
    }

    public void Break(in Gap gap)
    {
        LastGap = gap;
        LastGapTime = Now;
        IsStreakOpen = false;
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

/// <summary>Hears of each complete streak, to take its metrics.</summary>
internal interface IStreakListener
{
    /// <summary>A streak completed; the next one has started.</summary>
    void StreakCompleted(ValidationRun run, StreakMeasure streak);
}
