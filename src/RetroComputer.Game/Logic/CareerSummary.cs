using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Game.Logic;

/// <summary>
/// What the view shows of the career: its money, inventory and unlocked techs (later its records).
/// Immutable and shared by reference between snapshots, like the <see cref="Topology"/>: a new one, with
/// a higher <see cref="Version"/>, only when one of them changes.
/// </summary>
/// <param name="Version">Its number, higher at each change.</param>
/// <param name="Money">The money.</param>
/// <param name="Inventory">The copies of each part in the inventory, by part id; a part with none is absent.</param>
/// <param name="UnlockedTechs">The ids of the unlocked techs.</param>
public sealed record CareerSummary(
    long Version, Money Money, ImmutableSortedDictionary<string, int> Inventory, ImmutableSortedSet<string> UnlockedTechs)
{
    /// <summary>The summary of a career as it stands.</summary>
    internal static CareerSummary Of(Career career, long version) => new(
        version,
        career.Money,
        ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, career.Inventory.Copies),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, career.UnlockedTechs));
}
