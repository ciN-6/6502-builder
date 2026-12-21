using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Game.Logic;

/// <summary>
/// What the view shows of the career: its money, inventory, unlocked techs, equipment grades, records and the Editor's image and source.
/// Immutable and shared by reference between snapshots, like the <see cref="Topology"/>: a new one, with
/// a higher <see cref="Version"/>, only when one of them changes.
/// </summary>
/// <param name="Version">Its number, higher at each change.</param>
/// <param name="Money">The money.</param>
/// <param name="Inventory">The copies of each part in the inventory, by part id; a part with none is absent.</param>
/// <param name="UnlockedTechs">The ids of the unlocked techs.</param>
/// <param name="EquipmentGrades">The grade of each piece of equipment owned, by part id, which it is placed at.</param>
/// <param name="Records">The best value each metric of each validation reached over a complete trial; none unless given.</param>
public sealed record CareerSummary(
    long Version, Money Money, ImmutableSortedDictionary<string, int> Inventory, ImmutableSortedSet<string> UnlockedTechs,
    ImmutableSortedDictionary<string, string> EquipmentGrades, ImmutableSortedDictionary<RecordId, double>? Records = null)
{
    private static readonly ImmutableSortedDictionary<RecordId, double> NoRecords = ImmutableSortedDictionary.Create<RecordId, double>(RecordId.Comparer);

    /// <summary>The best value each metric of each validation reached over a complete trial.</summary>
    public ImmutableSortedDictionary<RecordId, double> Records { get; init; } = Records ?? NoRecords;

    /// <summary>
    /// Whether the tech has succeeded: it has validations and each has a record. Read from the records, never stored; a
    /// tech without a validation never succeeds.
    /// </summary>
    public bool HasSucceeded(TechData tech)
    {
        ArgumentNullException.ThrowIfNull(tech);
        return Records.HasSucceeded(tech);
    }

    /// <summary>
    /// The Editor's image, 32 KiB from chip address <c>$0000</c>: the same array from one summary to the next until a write
    /// changes it. Empty before any career is played.
    /// </summary>
    public ImmutableArray<byte> Editor { get; init; } = [];

    /// <summary>The Editor's assembly source; empty in a new career.</summary>
    public string EditorSource { get; init; } = "";

    /// <summary>Whether the Editor's source and image no longer match: one changed since the source was last assembled.</summary>
    public bool IsEditorOutOfDate { get; init; }

    /// <summary>The summary shown before any career is played: nothing, at version 0.</summary>
    internal static CareerSummary None { get; } = new(
        0, default, ImmutableSortedDictionary.Create<string, int>(StringComparer.Ordinal), ImmutableSortedSet.Create<string>(StringComparer.Ordinal),
        ImmutableSortedDictionary.Create<string, string>(StringComparer.Ordinal));

    /// <summary>The summary of a career as it stands.</summary>
    internal static CareerSummary Of(Career career, long version) => new(
        version,
        career.Money,
        ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, career.Inventory.Copies),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, career.UnlockedTechs),
        ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, career.EquipmentGrades),
        ImmutableSortedDictionary.CreateRange(RecordId.Comparer, career.Records))
    {
        Editor = career.Editor.Published,
        EditorSource = career.EditorSource,
        IsEditorOutOfDate = career.IsEditorOutOfDate,
    };
}
