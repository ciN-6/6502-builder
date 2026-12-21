using System.Collections.Immutable;

namespace RetroComputer.Game;

/// <summary>
/// What a career keeps of one tech's success conditions: the success conditions met, and the records, the value each
/// metric took over the trial that met them. Both are written once and never change afterwards.
/// </summary>
/// <param name="Values">The records, by validation and metric.</param>
/// <param name="Met">The success conditions met.</param>
public sealed record TechRecords(ImmutableSortedDictionary<RecordId, double> Values, ImmutableSortedSet<SuccessConditionId> Met) : IMetConditions
{
    /// <summary>A tech with no condition met and no record.</summary>
    public static TechRecords None { get; } = new(
        ImmutableSortedDictionary.Create<RecordId, double>(RecordId.Comparer), ImmutableSortedSet.Create(SuccessConditionId.Comparer));

    /// <inheritdoc/>
    public bool IsMet(SuccessConditionId condition) => Met.Contains(condition);
}
