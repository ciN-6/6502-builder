using RetroComputer.Game.Validations;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// The data of a tech, read from a mod's <c>techs/*.json</c>: what it waits for, what it gives when it
/// unlocks, and what it carries once unlocked.
/// </summary>
public sealed class TechData
{
    /// <param name="id">The id, prefixed with the mod's id and a dot: <c>core.hard-wired-nop</c>.</param>
    /// <param name="nameKey">The key of the tech's translated name.</param>
    /// <param name="unlockConditions">Its unlock conditions, all required; none for a tech unlocked when the career starts.</param>
    /// <param name="money">The money it pays when it unlocks; nothing by default.</param>
    /// <param name="panels">The ids of the desktop's panels it opens; none by default.</param>
    /// <param name="simulationSpeedCeiling">The highest simulation speed it allows; real time by default.</param>
    /// <param name="successConditions">Its success conditions, all required for it to succeed; none by default.</param>
    /// <param name="hints">The keys of its hints' written pointers, each more precise than the last; none by default.</param>
    /// <param name="unlockedParts">The parts it unlocks, each at a grade, which go on sale in the Shop when each entry says (see <see cref="SaleMoment"/>); none by default.</param>
    /// <param name="partsToPlace">Its parts to place, and how many the main build should hold in all; none by default.</param>
    /// <param name="expectedConnections">What its explanation's figures expect their pins to be joined to; none by default.</param>
    /// <param name="source">The file it was read from, which errors name.</param>
    /// <exception cref="ArgumentException">The data breaks one of the rules above.</exception>
    public TechData(
        string id,
        string nameKey,
        IReadOnlyList<UnlockCondition> unlockConditions,
        Money money = default,
        IReadOnlyList<string>? panels = null,
        double simulationSpeedCeiling = 1,
        IReadOnlyList<SuccessCondition>? successConditions = null,
        IReadOnlyList<string>? hints = null,
        IReadOnlyList<UnlockedPart>? unlockedParts = null,
        IReadOnlyList<PartToPlace>? partsToPlace = null,
        ExpectedConnections? expectedConnections = null,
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
        Money = money;
        Panels = [.. panels ?? []];
        SimulationSpeedCeiling = simulationSpeedCeiling;
        SuccessConditions = [.. successConditions ?? []];
        foreach (var condition in SuccessConditions)
        {
            if (SuccessConditions.Count(other => other.Id == condition.Id) > 1)
                throw new ArgumentException($"'{id}' has two success conditions on the metric '{condition.Metric}' of '{condition.ValidationId}'.", nameof(successConditions));
        }
        Validations = [.. SuccessConditions.Select(condition => condition.ValidationKey).Distinct(StringComparer.Ordinal)];
        Hints = [.. hints ?? []];
        if (Hints.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException($"A hint of '{id}' is the key of its text.", nameof(hints));
        UnlockedParts = [.. unlockedParts ?? []];
        PartsToPlace = [.. partsToPlace ?? []];
        ExpectedConnections = expectedConnections;
        Source = source;
    }

    /// <summary>The id, prefixed with the mod's id: <c>core.hard-wired-nop</c>.</summary>
    public string Id { get; }

    /// <summary>The key of the tech's translated name.</summary>
    public string NameKey { get; }

    /// <summary>What it waits for, all required; empty for a tech unlocked when the career starts.</summary>
    public IReadOnlyList<UnlockCondition> UnlockConditions { get; }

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
    /// The keys of the validations its success conditions name (<see cref="SuccessCondition.ValidationKey"/>: the id, and
    /// the values given to its parameters), each once, in the order they first appear. Read once here because hints, the
    /// Instruction panel and the tech tree all walk the validations, not the conditions.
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

    /// <summary>Whether the tech has a success condition on the validation (its key) that is not met.</summary>
    public bool HasUnmetConditionOn(string validationKey, IMetConditions met)
    {
        ArgumentNullException.ThrowIfNull(met);
        for (var i = 0; i < SuccessConditions.Count; i++)
        {
            if (SuccessConditions[i].ValidationKey == validationKey && !met.IsMet(SuccessConditions[i].Id))
                return true;
        }
        return false;
    }

    /// <summary>Whether the tech has a success condition on the validation (its key) that is met.</summary>
    public bool HasMetConditionOn(string validationKey, IMetConditions met)
    {
        ArgumentNullException.ThrowIfNull(met);
        for (var i = 0; i < SuccessConditions.Count; i++)
        {
            if (SuccessConditions[i].ValidationKey == validationKey && met.IsMet(SuccessConditions[i].Id))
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
    /// The parts it unlocks, each at a grade, such as a clock module's 500 Hz: each goes on sale in the Shop at its
    /// <see cref="UnlockedPart.Sale"/> moment, as soon as the tech unlocks or once it is completed, that is once a tech
    /// that follows it in the tech tree has unlocked.
    /// </summary>
    public IReadOnlyList<UnlockedPart> UnlockedParts { get; }

    /// <summary>
    /// The parts its explanation has the player place, in the order the Instruction panel counts them; none for a tech
    /// that asks for none.
    /// </summary>
    public IReadOnlyList<PartToPlace> PartsToPlace { get; }

    /// <summary>
    /// What the pins of the figures of its explanation should be joined to, which colours them; <see langword="null"/> for
    /// a tech that declares nothing.
    /// </summary>
    public ExpectedConnections? ExpectedConnections { get; }

    /// <summary>The file it was read from, which errors name.</summary>
    public string Source { get; }

    /// <inheritdoc/>
    public override string ToString() => Id;
}

/// <summary>A part a tech has the player place, wires aside.</summary>
/// <param name="PartId">The part's id: <c>core.resistor-1k</c>.</param>
/// <param name="Count">How many the main build should hold in all, those placed for earlier techs included; at least one.</param>
public sealed record PartToPlace(string PartId, int Count)
{
    /// <summary>How many the main build should hold in all, at least one.</summary>
    public int Count { get; } = Count > 0 ? Count : throw new ArgumentOutOfRangeException(nameof(Count), Count, $"A tech has the player place at least one '{PartId}'.");
}

/// <summary>When a part a tech unlocks goes on sale in the Shop.</summary>
public enum SaleMoment
{
    /// <summary>As soon as the tech is unlocked: what its explanation has the player build or wire.</summary>
    Unlock,

    /// <summary>Once the tech is completed: better grades and parts for later.</summary>
    Completion,
}

/// <summary>A part a tech unlocks, at a grade, for the Shop to sell at a moment.</summary>
/// <param name="PartId">The part's id: <c>core.clock-module</c>.</param>
/// <param name="Grade">The grade's id: <c>fast</c>; <see langword="null"/> for the part's lowest.</param>
/// <param name="Sale">When it goes on sale.</param>
public sealed record UnlockedPart(string PartId, string? Grade = null, SaleMoment Sale = SaleMoment.Completion);

/// <summary>
/// What a tech asks of one of its validations to succeed: a metric reaching a threshold over a complete trial. It is met
/// once, for good.
/// </summary>
/// <param name="ValidationId">The validation's id.</param>
/// <param name="Metric">The metric's id, such as <c>work-units-per-second</c>.</param>
/// <param name="Threshold">The value the metric must reach.</param>
/// <param name="Values">The values it gives the validation's parameters; none for a validation with no parameter, or by default.</param>
public sealed record SuccessCondition(string ValidationId, string Metric, double Threshold, ValidationValues? Values = null)
{
    /// <summary>The values it gives the validation's parameters, by name; none for a validation with no parameter.</summary>
    public ValidationValues Values { get; } = Values ?? ValidationValues.None;

    /// <summary>
    /// The key of the validation it is on, the id and the values given: what trials, records and hints go by. Two techs
    /// that give a validation different values are on two validations.
    /// </summary>
    public string ValidationKey { get; } = (Values ?? ValidationValues.None).KeyOf(ValidationId);

    /// <summary>Which condition it is among its tech's: the metric of the validation it is on.</summary>
    public SuccessConditionId Id => new(ValidationKey, Metric);

    /// <summary>Whether a metric's value over a complete trial meets it.</summary>
    public bool IsReachedBy(double value) => value >= Threshold;
}

/// <summary>What a tech waits for before it unlocks: another tech succeeded.</summary>
public abstract record UnlockCondition
{
    private protected UnlockCondition() { }
}

/// <summary>An unlock condition met once the tech has succeeded. That tech is a prerequisite.</summary>
/// <param name="TechId">The tech's id: <c>core.hard-wired-nop</c>.</param>
public sealed record SucceededTech(string TechId) : UnlockCondition;
