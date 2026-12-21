using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// The copies of parts the player owns but has not placed, each at its grade, counted by part and grade.
/// Placing a part takes one copy out at the grade it is placed at; removing an intact part puts it back at its grade.
/// </summary>
public sealed class Inventory
{
    private readonly SortedDictionary<PartAtGrade, int> _copies = [];

    /// <summary>How many copies of the part are in it at the grade; a <see langword="null"/> grade is the standard one.</summary>
    public int Count(string partId, string? grade) => _copies.GetValueOrDefault(new PartAtGrade(partId, grade));

    /// <summary>How many copies of the part are in it, whatever their grade.</summary>
    public int Count(string partId)
    {
        var count = 0;
        foreach (var (copies, n) in _copies)
        {
            if (copies.PartId == partId) count += n;
        }
        return count;
    }

    /// <summary>Every part and grade with at least one copy, in order of part id then grade, and its count.</summary>
    public IEnumerable<KeyValuePair<PartAtGrade, int>> Copies => _copies;

    /// <summary>Puts copies of a part at its standard grade in.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The count is not positive.</exception>
    public void Add(string partId, int count = 1) => Add(partId, null, count);

    /// <summary>Puts copies of a part in at a grade; a <see langword="null"/> grade is the standard one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The count is not positive.</exception>
    public void Add(string partId, string? grade, int count = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partId);
        if (grade is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(grade);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var key = new PartAtGrade(partId, grade);
        _copies[key] = _copies.GetValueOrDefault(key) + count;
    }

    /// <summary>Takes one copy of a part out at a grade, if there is one.</summary>
    public bool TryTake(string partId, string? grade)
    {
        var key = new PartAtGrade(partId, grade);
        var count = _copies.GetValueOrDefault(key);
        if (count == 0) return false;
        if (count == 1) _copies.Remove(key);
        else _copies[key] = count - 1;
        return true;
    }
}

/// <summary>A part at one of its grades, as the Inventory counts its copies; ordered by part id, then grade.</summary>
/// <param name="PartId">The part's id: <c>core.clock-module</c>.</param>
/// <param name="Grade">
/// The grade's id. A <see langword="null"/> one is taken for <see cref="PartData.StandardGradeId"/>, the grade a part
/// that declares none has, so the <see cref="Grade"/> of a part at a grade is never <see langword="null"/>.
/// </param>
public readonly record struct PartAtGrade(string PartId, string? Grade) : IComparable<PartAtGrade>
{
    /// <summary>The grade's id, never <see langword="null"/>: <see cref="PartData.StandardGradeId"/> when none was given.</summary>
    public string? Grade { get; init; } = Grade ?? PartData.StandardGradeId;

    public int CompareTo(PartAtGrade other)
    {
        var byPart = string.CompareOrdinal(PartId, other.PartId);
        return byPart != 0 ? byPart : string.CompareOrdinal(Grade, other.Grade);
    }
}
