using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Game.Logic;

/// <summary>
/// What the view shows of the career: its money, inventory, unlocked techs, records and the Editor's image and source.
/// Immutable and shared by reference between snapshots, like the <see cref="Topology"/>: a new one, with
/// a higher <see cref="Version"/>, only when one of them changes.
/// </summary>
/// <param name="Version">Its number, higher at each change.</param>
/// <param name="Money">The money.</param>
/// <param name="Inventory">The copies in the inventory, by part and grade; a part and grade with none is absent.</param>
/// <param name="UnlockedTechs">The ids of the unlocked techs.</param>
/// <param name="Records">For each tech with a success condition met, the conditions met and its records; none unless given.</param>
public sealed record CareerSummary(
    long Version, Money Money, ImmutableSortedDictionary<PartAtGrade, int> Inventory, ImmutableSortedSet<string> UnlockedTechs,
    ImmutableSortedDictionary<string, TechRecords>? Records = null)
{
    private static readonly ImmutableSortedDictionary<string, TechRecords> NoRecords = ImmutableSortedDictionary.Create<string, TechRecords>(StringComparer.Ordinal);

    /// <summary>For each tech with a success condition met, the conditions met and its records.</summary>
    public ImmutableSortedDictionary<string, TechRecords> Records { get; init; } = Records ?? NoRecords;

    /// <summary>What the career kept of a tech's success conditions; nothing met and no record for a tech with none yet.</summary>
    public TechRecords RecordsOf(string techId) => Records.GetValueOrDefault(techId) ?? TechRecords.None;

    /// <summary>Whether the tech has succeeded: it has success conditions, and all are met.</summary>
    public bool HasSucceeded(TechData tech) => RecordsOf(tech.Id).HasSucceeded(tech);

    /// <summary>
    /// The Editor's image, 32 KiB from chip address <c>$0000</c>: the same array from one summary to the next until a write
    /// changes it. Empty before any career is played.
    /// </summary>
    public ImmutableArray<byte> Editor { get; init; } = [];

    /// <summary>The Editor's assembly source; empty in a new career.</summary>
    public string EditorSource { get; init; } = "";

    /// <summary>Whether the Editor's source and image no longer match: one changed since the source was last assembled.</summary>
    public bool IsEditorOutOfDate { get; init; }

    /// <summary>How many copies of the part the inventory holds, whatever their grade.</summary>
    public int Copies(string partId)
    {
        var count = 0;
        foreach (var (copies, n) in Inventory)
        {
            if (copies.PartId == partId) count += n;
        }
        return count;
    }

    /// <summary>How many copies of the part the inventory holds at the grade; <see langword="null"/> for a part without grades.</summary>
    public int Copies(string partId, string? grade) => Inventory.GetValueOrDefault(new PartAtGrade(partId, grade));

    /// <summary>The summary shown before any career is played: nothing, at version 0.</summary>
    internal static CareerSummary None { get; } = new(
        0, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(), ImmutableSortedSet.Create<string>(StringComparer.Ordinal));

    /// <summary>The summary of a career as it stands.</summary>
    internal static CareerSummary Of(Career career, long version) => new(
        version,
        career.Money,
        ImmutableSortedDictionary.CreateRange(career.Inventory.Copies),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, career.UnlockedTechs),
        ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, career.RecordsByTech))
    {
        Editor = career.Editor.Published,
        EditorSource = career.EditorSource,
        IsEditorOutOfDate = career.IsEditorOutOfDate,
    };
}
