using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Validations;

/// <summary>
/// One validation running on one interface part of the running main build: its judge, its generator if any, and the
/// streak the judge's answers make. Made at power-on and each time the build changes, which breaks the streak; the
/// engine calls it after each call to the part's chip. Allocates nothing once made.
/// </summary>
internal sealed class ValidationRun : IPartObserver, IJudgeContext, IGeneratorContext
{
    private readonly IJudge _judge;
    private readonly IGenerator? _generator;
    private readonly IStreakListener _listener;
    private IObservedPart? _part;

    /// <param name="validation">The validation.</param>
    /// <param name="partId">The id of its interface part in the build.</param>
    /// <param name="listener">Told of each complete streak.</param>
    public ValidationRun(IValidation validation, int partId, IStreakListener listener)
    {
        Validation = validation;
        PartId = partId;
        StreakLength = Math.Max(1, validation.StreakLength);
        _listener = listener;
        _judge = validation.CreateJudge();
        _generator = validation.CreateGenerator();
    }

    public IValidation Validation { get; }

    /// <summary>The id of its interface part in the build.</summary>
    public int PartId { get; }

    /// <summary>How many work units make a complete streak.</summary>
    public int StreakLength { get; }

    /// <summary>The next validation watching the same part, called after this one.</summary>
    public ValidationRun? Next { get; set; }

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

    /// <summary>The run starts watching its part, which the engine just handed to it.</summary>
    public void Begin(IObservedPart part)
    {
        _part = part;
        _judge.Begin(this);
        _part = null;
        Next?.Begin(part);
    }

    public void Observe(IObservedPart part)
    {
        _part = part;
        _generator?.Observe(this);
        _judge.Observe(this);
        _part = null;
        Next?.Observe(part);
    }

    // ---- What the judge and the generator see of the part. ----

    private IObservedPart Part => _part ?? throw new InvalidOperationException("A judge's context is valid only during its call.");

    public long Now => Part.Now;

    public NetValue Read(int pin) => Part.Read(pin);

    public ReadOnlySpan<double> Reading => Part.Reading;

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

/// <summary>Hears of each complete streak, to take its metrics.</summary>
internal interface IStreakListener
{
    /// <summary>A streak completed; the next one has started.</summary>
    void StreakCompleted(ValidationRun run, StreakMeasure streak);
}
