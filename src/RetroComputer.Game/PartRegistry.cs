using System.Diagnostics.CodeAnalysis;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// The parts the rules layer knows: each part's data and how to make the instance of its class. The mod
/// loader fills it; tests register parts of their own. Filled before the logic thread starts, then only
/// read.
/// </summary>
public sealed class PartRegistry
{
    private readonly Dictionary<string, RegisteredPart> _parts = new(StringComparer.Ordinal);

    /// <summary>
    /// Registers a part. A part registered again under the same id replaces the first, as the last mod
    /// loaded wins on a conflict.
    /// </summary>
    /// <param name="data">Its data.</param>
    /// <param name="createChip">Makes a new instance of its class, one per placed part; <see langword="null"/> for a part with none, such as a breadboard or a wire.</param>
    public void Register(PartData data, Func<IChip>? createChip = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        _parts[data.Id] = new RegisteredPart(data, createChip);
    }

    /// <summary>Every part registered, in the order of their ids.</summary>
    public IEnumerable<RegisteredPart> Parts => _parts.Values.OrderBy(part => part.Data.Id, StringComparer.Ordinal);

    /// <summary>The part registered under <paramref name="id"/>, such as <c>core.w65c02s</c>.</summary>
    public bool TryGet(string id, [NotNullWhen(true)] out RegisteredPart? part) => _parts.TryGetValue(id, out part);
}

/// <summary>A part the rules layer knows: its data, and how to make the instance of its class.</summary>
public sealed class RegisteredPart
{
    private readonly HashSet<string> _holes;
    private readonly Dictionary<string, HashSet<string>>? _holesOfGrade;
    private readonly Func<IChip>? _createChip;

    internal RegisteredPart(PartData data, Func<IChip>? createChip)
    {
        Data = data;
        _createChip = createChip;
        _holes = NamesOf(data.Holes);
        foreach (var grade in data.Grades)
        {
            if (grade.Holes is not null)
                (_holesOfGrade ??= []).Add(grade.Id, NamesOf(grade.Holes));
        }
    }

    private static HashSet<string> NamesOf(IReadOnlyList<HoleData> holes)
    {
        var names = new HashSet<string>(holes.Count, StringComparer.Ordinal);
        foreach (var hole in holes)
            names.Add(hole.Name);
        return names;
    }

    /// <summary>Its data.</summary>
    public PartData Data { get; }

    /// <summary>Whether it has a hole of that name, at the grade it is placed at (none: the part's own holes).</summary>
    public bool HasHole(string hole, string? grade = null) =>
        (grade is not null && _holesOfGrade is not null && _holesOfGrade.TryGetValue(grade, out var ofGrade) ? ofGrade : _holes).Contains(hole);

    /// <summary>Whether it has a grade of that id.</summary>
    public bool HasGrade(string grade)
    {
        foreach (var each in Data.Grades)
        {
            if (each.Id == grade) return true;
        }
        return false;
    }

    /// <summary>
    /// The grade a command means: the one it names, or, when it names none and the part's only grade is the implicit
    /// standard one, or it declares a grade called <see cref="PartData.StandardGradeId"/> (the Breadboard does, beside its
    /// powered one, so what is saved and sent without a grade keeps meaning the standard board), that grade;
    /// <see langword="null"/> when a grade has to be chosen.
    /// </summary>
    public string? ResolveGrade(string? grade) =>
        grade ?? (Data.HasImplicitGrade || Data.Grade(PartData.StandardGradeId) is not null ? PartData.StandardGradeId : null);

    /// <summary>A new instance of its class, or <see langword="null"/> for a part with none.</summary>
    public IChip? CreateChip() => _createChip?.Invoke();
}
