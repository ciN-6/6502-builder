using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// The data of a tech, read from a mod's <c>techs/*.json</c>: what it waits for, what it gives when it
/// unlocks, and what it carries once unlocked.
/// </summary>
public sealed class TechData
{
    /// <param name="id">The id, prefixed with the mod's id and a dot: <c>core.the-bare-processor</c>.</param>
    /// <param name="nameKey">The key of the tech's translated name.</param>
    /// <param name="unlockConditions">Its unlock conditions, all required; none for a tech unlocked when the career starts.</param>
    /// <param name="batch">The batch of parts it adds to the inventory when it unlocks; none by default.</param>
    /// <param name="money">The money it pays when it unlocks; nothing by default.</param>
    /// <param name="panels">The ids of the desktop's panels it opens; none by default.</param>
    /// <param name="simulationSpeedCeiling">The highest simulation speed it allows; real time by default.</param>
    /// <param name="successConditions">Its success conditions, all required for it to succeed; none by default.</param>
    /// <param name="hints">The keys of its hints' written pointers, each more precise than the last; none by default.</param>
    /// <param name="unlockedParts">The parts it unlocks, each at a grade, which go on sale in the Shop once it completes; none by default.</param>
    /// <param name="partsToPlace">Its parts to place, and how many the main build should hold in all; none by default.</param>
    /// <param name="source">The file it was read from, which errors name.</param>
    /// <exception cref="ArgumentException">The data breaks one of the rules above.</exception>
    public TechData(
        string id,
        string nameKey,
        IReadOnlyList<UnlockCondition> unlockConditions,
        IReadOnlyList<BatchPart>? batch = null,
        Money money = default,
        IReadOnlyList<string>? panels = null,
        double simulationSpeedCeiling = 1,
        IReadOnlyList<SuccessCondition>? successConditions = null,
        IReadOnlyList<string>? hints = null,
        IReadOnlyList<UnlockedPart>? unlockedParts = null,
        IReadOnlyList<PartToPlace>? partsToPlace = null,
        string source = "")
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        ArgumentNullException.ThrowIfNull(unlockConditions);
        ArgumentNullException.ThrowIfNull(source);

        var dot = id.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot == id.Length - 1 || id.Any(char.IsWhiteSpace))
            throw new ArgumentException($"A tech id is the mod's id, a dot and a name, with no space: '{id}'.", nameof(id));
        if (simulationSpeedCeiling <= 0 || !double.IsFinite(simulationSpeedCeiling))
            throw new ArgumentOutOfRangeException(nameof(simulationSpeedCeiling), simulationSpeedCeiling, "A simulation speed ceiling is a positive number.");

        Id = id;
        NameKey = nameKey;
        UnlockConditions = [.. unlockConditions];
        Batch = [.. batch ?? []];
        Money = money;
        Panels = [.. panels ?? []];
        SimulationSpeedCeiling = simulationSpeedCeiling;
        SuccessConditions = [.. successConditions ?? []];
        foreach (var condition in SuccessConditions)
        {
            if (SuccessConditions.Count(other => other.Id == condition.Id) > 1)
                throw new ArgumentException($"'{id}' has two success conditions on the metric '{condition.Metric}' of '{condition.ValidationId}'.", nameof(successConditions));
        }
        Validations = [.. SuccessConditions.Select(condition => condition.ValidationId).Distinct(StringComparer.Ordinal)];
        Hints = [.. hints ?? []];
        if (Hints.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException($"A hint of '{id}' is the key of its text.", nameof(hints));
        UnlockedParts = [.. unlockedParts ?? []];
        PartsToPlace = [.. partsToPlace ?? []];
        Source = source;
    }

    /// <summary>The id, prefixed with the mod's id: <c>core.the-bare-processor</c>.</summary>
    public string Id { get; }

    /// <summary>The key of the tech's translated name.</summary>
    public string NameKey { get; }

    /// <summary>What it waits for, all required; empty for a tech unlocked when the career starts.</summary>
    public IReadOnlyList<UnlockCondition> UnlockConditions { get; }

    /// <summary>The parts it adds to the inventory when it unlocks.</summary>
    public IReadOnlyList<BatchPart> Batch { get; }

    /// <summary>The money it pays once, when it unlocks; it may be nothing.</summary>
    public Money Money { get; }

    /// <summary>The ids of the desktop's panels it opens, such as <c>editor</c>.</summary>
    public IReadOnlyList<string> Panels { get; }

    /// <summary>The highest simulation speed it allows.</summary>
    public double SimulationSpeedCeiling { get; }

    /// <summary>
    /// Its success conditions, all required for it to succeed: for one of its validations, one metric reaching a
    /// threshold over a complete trial. A tech with none never succeeds.
    /// </summary>
    public IReadOnlyList<SuccessCondition> SuccessConditions { get; }

    /// <summary>
    /// The ids of the validations its success conditions name, each once, in the order they first appear. Read once here
    /// because hints, the Instruction panel and the tech tree all walk the validations, not the conditions.
    /// </summary>
    public IReadOnlyList<string> Validations { get; }

    /// <summary>Whether the tech has succeeded: it has success conditions, and all are met.</summary>
    public bool HasSucceeded(IMetConditions met)
    {
        ArgumentNullException.ThrowIfNull(met);
        if (SuccessConditions.Count == 0)
            return false;
        for (var i = 0; i < SuccessConditions.Count; i++)
        {
            if (!met.IsMet(SuccessConditions[i].Id))
                return false;
        }
        return true;
    }

    /// <summary>Whether the tech has a success condition on the validation that is not met.</summary>
    public bool HasUnmetConditionOn(string validationId, IMetConditions met)
    {
        ArgumentNullException.ThrowIfNull(met);
        for (var i = 0; i < SuccessConditions.Count; i++)
        {
            if (SuccessConditions[i].ValidationId == validationId && !met.IsMet(SuccessConditions[i].Id))
                return true;
        }
        return false;
    }

    /// <summary>Whether the tech has a success condition on the validation that is met.</summary>
    public bool HasMetConditionOn(string validationId, IMetConditions met)
    {
        ArgumentNullException.ThrowIfNull(met);
        for (var i = 0; i < SuccessConditions.Count; i++)
        {
            if (SuccessConditions[i].ValidationId == validationId && met.IsMet(SuccessConditions[i].Id))
                return true;
        }
        return false;
    }

    /// <summary>
    /// The keys of its hints' written pointers, in the order the player asks for them, each more precise than the last:
    /// texts of <c>lang/&lt;language&gt;.json</c> in the inline subset of an explanation's markup, with its named values.
    /// </summary>
    public IReadOnlyList<string> Hints { get; }

    /// <summary>
    /// The parts it unlocks, each at a grade, such as a clock module's 500 Hz: they go on sale in the Shop once the tech
    /// is completed, that is once a tech that follows it in the tech tree has unlocked. A part its batch holds is on
    /// sale at its lowest grade from the unlock, whether listed here or not.
    /// </summary>
    public IReadOnlyList<UnlockedPart> UnlockedParts { get; }

    /// <summary>
    /// The parts its explanation has the player place, in the order the Instruction panel counts them; none for a tech
    /// that asks for none. Not its batch, which may hold spares.
    /// </summary>
    public IReadOnlyList<PartToPlace> PartsToPlace { get; }

    /// <summary>The file it was read from, which errors name.</summary>
    public string Source { get; }

    /// <inheritdoc/>
    public override string ToString() => Id;
}

/// <summary>Copies of one part in a tech's batch.</summary>
/// <param name="PartId">The part's id: <c>core.w65c02s</c>.</param>
/// <param name="Count">How many copies, at least one.</param>
public sealed record BatchPart(string PartId, int Count)
{
    /// <summary>How many copies, at least one.</summary>
    public int Count { get; } = Count > 0 ? Count : throw new ArgumentOutOfRangeException(nameof(Count), Count, "A batch holds at least one copy of each of its parts.");
}

/// <summary>A part a tech has the player place, wires aside.</summary>
/// <param name="PartId">The part's id: <c>core.resistor-1k</c>.</param>
/// <param name="Count">How many the main build should hold in all, those placed for earlier techs included; at least one.</param>
public sealed record PartToPlace(string PartId, int Count)
{
    /// <summary>How many the main build should hold in all, at least one.</summary>
    public int Count { get; } = Count > 0 ? Count : throw new ArgumentOutOfRangeException(nameof(Count), Count, $"A tech has the player place at least one '{PartId}'.");
}

/// <summary>A part a tech unlocks, at a grade, for the Shop to sell once the tech is completed.</summary>
/// <param name="PartId">The part's id: <c>core.clock-module</c>.</param>
/// <param name="Grade">The grade's id: <c>fast</c>; <see langword="null"/> for the part's lowest.</param>
public sealed record UnlockedPart(string PartId, string? Grade = null);

/// <summary>
/// What a tech asks of one of its validations to succeed: a metric reaching a threshold over a complete trial. It is met
/// once, for good.
/// </summary>
/// <param name="ValidationId">The validation's id.</param>
/// <param name="Metric">The metric's id, such as <c>work-units-per-second</c>.</param>
/// <param name="Threshold">The value the metric must reach.</param>
public sealed record SuccessCondition(string ValidationId, string Metric, double Threshold)
{
    /// <summary>Which condition it is among its tech's: the metric of the validation it is on.</summary>
    public SuccessConditionId Id => new(ValidationId, Metric);

    /// <summary>Whether a metric's value over a complete trial meets it.</summary>
    public bool IsReachedBy(double value) => value >= Threshold;
}

/// <summary>What a tech waits for before it unlocks: another tech succeeded, or a part placed on the main build.</summary>
public abstract record UnlockCondition
{
    private protected UnlockCondition() { }
}

/// <summary>An unlock condition met once the tech has succeeded. That tech is a prerequisite.</summary>
/// <param name="TechId">The tech's id: <c>core.bus-monitor</c>.</param>
public sealed record SucceededTech(string TechId) : UnlockCondition;

/// <summary>
/// An unlock condition met for good when the part is placed on the main build, whatever its grade, even
/// if it is removed afterwards; for the first steps of a career only. The techs whose batch holds the
/// part are prerequisites.
/// </summary>
/// <param name="PartId">The part's id: <c>core.w65c02s</c>.</param>
public sealed record PartPlaced(string PartId) : UnlockCondition;
