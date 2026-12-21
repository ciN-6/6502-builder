using System.Collections.Immutable;

namespace RetroComputer.Game;

/// <summary>
/// What a career keeps of one tech's success conditions: the success conditions met, and the records, the value each
/// metric took over the trial that met them. Both are written once and never change afterwards.
/// </summary>
/// <param name="Values">The records, by validation and metric.</param>
/// <param name="Met">The success conditions met, each named by the validation and metric it is on.</param>
public sealed record TechRecords(ImmutableSortedDictionary<RecordId, double> Values, ImmutableSortedSet<RecordId> Met)
{
    /// <summary>A tech with no condition met and no record.</summary>
    public static TechRecords None { get; } = new(
        ImmutableSortedDictionary.Create<RecordId, double>(RecordId.Comparer), ImmutableSortedSet.Create(RecordId.Comparer));

    /// <summary>Whether the success condition is met.</summary>
    public bool IsMet(SuccessCondition condition) => Met.Contains(condition.Key);

    /// <summary>Whether the tech has succeeded: it has success conditions, and all are met.</summary>
    public bool HasSucceeded(TechData tech)
    {
        ArgumentNullException.ThrowIfNull(tech);
        if (tech.SuccessConditions.Count == 0)
            return false;
        foreach (var condition in tech.SuccessConditions)
        {
            if (!IsMet(condition))
                return false;
        }
        return true;
    }
}
