namespace RetroComputer.Modding;

/// <summary>
/// A validation: a continuous check the game runs on the build whenever it is running, through one interface part. It
/// has a judge, which reads only that part, and may have a generator, which draws inputs from the seed and sends them
/// through the part; a validation that only watches has none. A mod's class gives its validations
/// (<see cref="IModClass.Validations"/>); a tech carries them by id.
/// </summary>
/// <remarks>
/// It runs live as soon as its interface part is on the running main build, with nothing to start: a judge is made at
/// power-on and each time the build changes, which also breaks the trial. Operating a control makes no new judge.
/// </remarks>
public interface IValidation
{
    /// <summary>The id, prefixed with the mod's id and a dot: <c>core.nop</c>.</summary>
    string Id { get; }

    /// <summary>
    /// The key of its translated name, which the Tech tree shows beside its records: <c>core.validation.nop</c>. Its id
    /// unless the validation gives one, so a missing name still shows.
    /// </summary>
    string NameKey => Id;

    /// <summary>The id of the interface part, the only part its judge reads: <c>core.arduino-mega</c>.</summary>
    string InterfacePart { get; }

    /// <summary>
    /// Whether one judge reads every copy of the interface part on the main build at once, such as the eight LEDs of
    /// port B, rather than a judge for each copy, as the Arduino Mega has. Its judge then sees them as
    /// <see cref="IInterfacePart.Copies"/>, ordered along the workbench, and is made even for a count it refuses.
    /// <see langword="false"/> by default.
    /// </summary>
    bool ReadsEveryCopy => false;

    /// <summary>How many work units in a row make a complete trial, at least one.</summary>
    int TrialLength { get; }

    /// <summary>The metrics taken over each complete trial, ids unique; a record is kept for each.</summary>
    IReadOnlyList<Metric> Metrics { get; }

    /// <summary>A new judge, which nothing has told anything yet: called when the build is compiled, never in the simulation loop.</summary>
    IJudge CreateJudge();

    /// <summary>A new generator, or <see langword="null"/> for a validation that only watches. None by default.</summary>
    IGenerator? CreateGenerator() => null;
}

/// <summary>
/// What a validation sees of its interface part during a call: its pins, its reading and simulated time. It reads and
/// changes nothing else; valid only during the call it is handed to. No member allocates.
/// </summary>
public interface IInterfacePart
{
    /// <summary>The simulated time, in nanoseconds since the build was powered on.</summary>
    long Now { get; }

    /// <summary>
    /// The value of the net the pin is on, as it is: <see cref="NetValue.Z"/> for a pin floating or on no net. It draws
    /// no noise, so reading changes nothing in the run.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    NetValue Read(int pin);

    /// <summary>
    /// The voltage of the net the pin is on, as the part's chip reads it (<see cref="IChipContext.Voltage"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    double Voltage(int pin) => AnalogNets.NominalVolts(Read(pin));

    /// <summary>
    /// The current of one of the part's analog elements, as its chip reads it (<see cref="IChipContext.Current"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such element.</exception>
    double Current(int element) => throw new ArgumentOutOfRangeException(nameof(element), element, "This part has no analog elements.");

    /// <summary>The part's reading as its chip last wrote it (<see cref="IChipContext.Reading"/>); empty for a part with none.</summary>
    ReadOnlySpan<double> Reading { get; }

    /// <summary>
    /// How many copies of the interface part the judge reads: 1, unless its validation reads every copy
    /// (<see cref="IValidation.ReadsEveryCopy"/>), when it is how many the main build holds.
    /// </summary>
    int Copies => 1;

    /// <summary>
    /// The value of the net a pin of one copy is on, as <see cref="Read"/> gives it. Copies are ordered along the
    /// workbench by where their first pin is: left to right, then top to bottom at the same place across. Copy 0 is the
    /// part itself for a validation that does not read every copy.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such copy, or the part has no such pin.</exception>
    NetValue ReadCopy(int copy, int pin) =>
        copy == 0 ? Read(pin) : throw new ArgumentOutOfRangeException(nameof(copy), copy, "The judge reads one copy.");

    /// <summary>The voltage of the net a pin of one copy is on, as <see cref="Voltage"/> gives it; copies are ordered as for <see cref="ReadCopy"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such copy, or the part has no such pin.</exception>
    double VoltageOfCopy(int copy, int pin) =>
        copy == 0 ? Voltage(pin) : throw new ArgumentOutOfRangeException(nameof(copy), copy, "The judge reads one copy.");

    /// <summary>The current of an analog element of one copy, as <see cref="Current"/> gives it; copies are ordered as for <see cref="ReadCopy"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such copy, or the part has no such element.</exception>
    double CurrentOfCopy(int copy, int element) =>
        copy == 0 ? Current(element) : throw new ArgumentOutOfRangeException(nameof(copy), copy, "The judge reads one copy.");
}

/// <summary>
/// The judge of a validation: reads its interface part as the build runs and says what it sees, through its context.
/// It is silent: what it says goes to the rules layer, never to the player. Called in the simulation loop: it must not
/// allocate, and takes time from the context alone.
/// </summary>
public interface IJudge
{
    /// <summary>
    /// The judge starts watching: at power-on, or after the build changed. No trial is open; whatever the part read
    /// before counts for nothing. Does nothing by default.
    /// </summary>
    void Begin(IJudgeContext context) { }

    /// <summary>
    /// Called after the interface part's chip was called (it read its inputs, ran an event it scheduled or heard of a
    /// control) and, for a part with no chip, when one of its nets changed.
    /// </summary>
    void Observe(IJudgeContext context);
}

/// <summary>What a judge sees and says during a call. Valid only during the call; no member allocates.</summary>
public interface IJudgeContext : IInterfacePart
{
    /// <summary>
    /// A trial may start now: the judge saw what a trial starts from, such as a reset. A trial already open goes on.
    /// Until a trial is open, work units count for nothing.
    /// </summary>
    void StartTrial();

    /// <summary>One correct answer, now. It counts only while a trial is open.</summary>
    void WorkUnit();

    /// <summary>
    /// A wrong or missing answer, now: the trial open, if any, breaks, and nothing counts until the judge starts one
    /// again. The gap is kept for the hints, never shown on its own.
    /// </summary>
    void Break(in Gap gap);
}

/// <summary>What a judge expected and what it received when it broke a trial: what a hint shows first.</summary>
/// <param name="Key">The message key that says what was compared, prefixed with the mod's id: <c>core.nop.gap.opcode</c>.</param>
/// <param name="Expected">What the judge expected, such as an address or a byte.</param>
/// <param name="Received">What it received instead.</param>
public readonly record struct Gap(string Key, long Expected, long Received);

/// <summary>
/// The generator of a validation that sends inputs: drawn from the seed, always through its interface part. Called,
/// before the judge, each time the judge is. Called in the simulation loop: it must not allocate.
/// </summary>
public interface IGenerator
{
    /// <summary>The interface part was called, as for <see cref="IJudge.Observe"/>.</summary>
    void Observe(IGeneratorContext context);
}

/// <summary>What a generator sees and does during a call. Valid only during the call; no member allocates.</summary>
public interface IGeneratorContext : IInterfacePart
{
    /// <summary>The random source drawn from the seed. Draw from nothing else.</summary>
    SeededRandom Random { get; }

    /// <summary>Drives one of the interface part's pins, as its chip would (<see cref="IChipContext.Drive"/>).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    void Drive(int pin, NetValue value);
}

/// <summary>
/// A metric: a measure taken over a complete trial, in simulated time, whose record is the best value it reached.
/// Higher is better.
/// </summary>
public sealed class Metric
{
    private readonly Func<TrialMeasure, double> _measure;

    /// <param name="id">Its id, with no space: <c>work-units-per-second</c>.</param>
    /// <param name="measure">Its value over a complete trial; it must not allocate.</param>
    /// <param name="valueKey">
    /// The key of how one of its values is written, its <c>{value}</c> a number: <c>{value} work units per second</c>.
    /// Its id unless given.
    /// </param>
    public Metric(string id, Func<TrialMeasure, double> measure, string? valueKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(measure);
        if (id.Any(char.IsWhiteSpace))
            throw new ArgumentException($"A metric id has no space: '{id}'.", nameof(id));
        Id = id;
        ValueKey = string.IsNullOrWhiteSpace(valueKey) ? id : valueKey;
        _measure = measure;
    }

    /// <summary>
    /// Work units per simulated second: the work units of the trial over the time from its start to its last work unit.
    /// Its values are written as <c>core.metric.work-units-per-second</c> says, a text of the core mod.
    /// </summary>
    public static Metric WorkUnitsPerSecond { get; } = new("work-units-per-second",
        trial => trial.Duration > 0 ? trial.WorkUnits * 1e9 / trial.Duration : 0, "core.metric.work-units-per-second");

    /// <summary>Its id: <c>work-units-per-second</c>.</summary>
    public string Id { get; }

    /// <summary>
    /// The key of how one of its values, a record or a threshold, is written, its <c>{value}</c> a number:
    /// <c>core.metric.work-units-per-second</c>.
    /// </summary>
    public string ValueKey { get; }

    /// <summary>Its value over a complete trial.</summary>
    public double Measure(TrialMeasure trial) => _measure(trial);

    /// <inheritdoc/>
    public override string ToString() => Id;
}

/// <summary>A complete trial, as metrics measure it.</summary>
/// <param name="WorkUnits">Its work units: the validation's trial length.</param>
/// <param name="Start">When it started, in simulated nanoseconds since power-on.</param>
/// <param name="End">When its last work unit came.</param>
public readonly record struct TrialMeasure(int WorkUnits, long Start, long End)
{
    /// <summary>How long it lasted, in simulated nanoseconds.</summary>
    public long Duration => End - Start;
}
