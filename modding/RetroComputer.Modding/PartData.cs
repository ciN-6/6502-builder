namespace RetroComputer.Modding;

/// <summary>
/// The data of a part: what it is called, its pins, its package, its grades and price, the controls the
/// player sets, what it shows and, for an instrument, the layout of its reading. The class that simulates
/// it is an <see cref="IChip"/>, given apart.
/// </summary>
/// <remarks>
/// Pin names and silkscreen markings are never translated; the part's name is a key, <see cref="NameKey"/>.
/// The data is checked when it is built: an invalid part never exists.
/// </remarks>
public sealed class PartData
{
    /// <param name="id">The id, prefixed with the mod's id and a dot: <c>core.w65c02s</c>.</param>
    /// <param name="nameKey">The key of the part's translated name.</param>
    /// <param name="pins">The pins, numbered from 1 in order.</param>
    /// <param name="package">The package, with as many pins as the part.</param>
    /// <param name="price">The price of the part when it has no grades; with grades, each grade has its own.</param>
    /// <param name="grades">The grades, ids unique within the part; none by default.</param>
    /// <param name="controls">The controls the player sets, ids unique within the part; none by default.</param>
    /// <param name="visualChannels">What the part shows, ids unique within the part; none by default.</param>
    /// <param name="reading">The layout of an instrument's reading; none by default.</param>
    /// <param name="holes">The holes other parts plug into, names unique within the part; none by default.</param>
    /// <param name="holeGroups">The holes joined by metal, each hole in one group at most; none by default.</param>
    /// <param name="opcodes">For a processor, its opcode table, which the assembler shares; none by default.</param>
    /// <param name="drawing">What the part draws over its package; none by default, and the package alone is drawn.</param>
    /// <exception cref="ArgumentException">The data breaks one of the rules above.</exception>
    public PartData(
        string id,
        string nameKey,
        IReadOnlyList<PinData> pins,
        Package package,
        Money price,
        IReadOnlyList<GradeData>? grades = null,
        IReadOnlyList<ControlData>? controls = null,
        IReadOnlyList<VisualChannelData>? visualChannels = null,
        ReadingLayout? reading = null,
        IReadOnlyList<HoleData>? holes = null,
        IReadOnlyList<HoleGroupData>? holeGroups = null,
        OpcodeTable? opcodes = null,
        IPartDrawing? drawing = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        ArgumentNullException.ThrowIfNull(pins);
        ArgumentNullException.ThrowIfNull(package);

        var dot = id.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot == id.Length - 1 || id.Any(char.IsWhiteSpace))
            throw new ArgumentException($"A part id is the mod's id, a dot and a name, with no space: '{id}'.", nameof(id));

        for (var i = 0; i < pins.Count; i++)
        {
            if (pins[i].Number != i + 1)
                throw new ArgumentException($"Pins of '{id}' are numbered from 1 in order: pin {pins[i].Number} is at position {i + 1}.", nameof(pins));
        }

        if (package.PinCount != pins.Count)
            throw new ArgumentException($"The package of '{id}' has {package.PinCount} pins, the part {pins.Count}.", nameof(package));

        grades ??= [];
        controls ??= [];
        visualChannels ??= [];
        RequireUniqueIds(id, grades.Select(grade => grade.Id), "grade", nameof(grades));
        RequireUniqueIds(id, controls.Select(control => control.Id), "control", nameof(controls));
        RequireUniqueIds(id, visualChannels.Select(channel => channel.Id), "visual channel", nameof(visualChannels));

        holes ??= [];
        holeGroups ??= [];
        RequireUniqueIds(id, holes.Select(hole => hole.Name), "hole", nameof(holes));
        RequireHoleGroupsOfKnownHoles(id, holes, holeGroups);

        Id = id;
        NameKey = nameKey;
        Pins = [.. pins];
        Package = package;
        Price = price;
        Grades = [.. grades];
        Controls = [.. controls];
        VisualChannels = [.. visualChannels];
        Reading = reading;
        Holes = [.. holes];
        HoleGroups = [.. holeGroups];
        Opcodes = opcodes;
        Drawing = drawing;
    }

    /// <summary>The id, prefixed with the mod's id: <c>core.w65c02s</c>.</summary>
    public string Id { get; }

    /// <summary>The id of the mod the part comes from: what comes before the first dot of <see cref="Id"/>.</summary>
    public string ModId => Id[..Id.IndexOf('.', StringComparison.Ordinal)];

    /// <summary>The key of the part's translated name.</summary>
    public string NameKey { get; }

    /// <summary>The pins; pin <c>n</c> is at index <c>n − 1</c>.</summary>
    public IReadOnlyList<PinData> Pins { get; }

    /// <summary>The package.</summary>
    public Package Package { get; }

    /// <summary>The price of the part when it has no grades.</summary>
    public Money Price { get; }

    /// <summary>The grades, each with its price.</summary>
    public IReadOnlyList<GradeData> Grades { get; }

    /// <summary>The controls the player sets.</summary>
    public IReadOnlyList<ControlData> Controls { get; }

    /// <summary>What the part shows, such as an LED's brightness.</summary>
    public IReadOnlyList<VisualChannelData> VisualChannels { get; }

    /// <summary>The layout of an instrument's reading, or <see langword="null"/> for a part that has none.</summary>
    public ReadingLayout? Reading { get; }

    /// <summary>The holes other parts plug into, such as a breadboard's; empty for most parts.</summary>
    public IReadOnlyList<HoleData> Holes { get; }

    /// <summary>The holes joined by metal, such as a breadboard's strips and rails.</summary>
    public IReadOnlyList<HoleGroupData> HoleGroups { get; }

    /// <summary>
    /// For a processor, its opcode table, which the assembler shares; <see langword="null"/> for a part
    /// that runs no program.
    /// </summary>
    public OpcodeTable? Opcodes { get; }
    /// What the part draws over its package, run by the view; <see langword="null"/> for a part whose
    /// package, declared above, is all there is to draw.
    /// </summary>
    public IPartDrawing? Drawing { get; }

    private static void RequireHoleGroupsOfKnownHoles(
        string partId, IReadOnlyList<HoleData> holes, IReadOnlyList<HoleGroupData> groups)
    {
        var known = holes.Select(hole => hole.Name).ToHashSet(StringComparer.Ordinal);
        var grouped = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            foreach (var hole in group.Holes)
            {
                if (!known.Contains(hole))
                    throw new ArgumentException($"A hole group of '{partId}' names the hole '{hole}', which it does not have.", "holeGroups");
                if (!grouped.Add(hole))
                    throw new ArgumentException($"The hole '{hole}' of '{partId}' is in two hole groups.", "holeGroups");
            }
        }
    }

    private static void RequireUniqueIds(string partId, IEnumerable<string> ids, string what, string parameter)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (!seen.Add(id))
                throw new ArgumentException($"Two {what}s of '{partId}' have the id '{id}'.", parameter);
        }
    }
}

/// <summary>A pin of a part.</summary>
/// <param name="Number">Its number, from 1, as on the datasheet.</param>
/// <param name="Name">Its name, as on the datasheet, never translated; several pins may share one (GND, NC).</param>
/// <param name="Kind">What it does electrically.</param>
public sealed record PinData(int Number, string Name, PinKind Kind);

/// <summary>What a pin does electrically.</summary>
public enum PinKind
{
    /// <summary>A logic input.</summary>
    Input,

    /// <summary>A logic input with hysteresis.</summary>
    SchmittInput,

    /// <summary>An output that always drives 0 or 1.</summary>
    PushPull,

    /// <summary>An output that drives 0, 1 or releases the net.</summary>
    TriState,

    /// <summary>An output that drives 0 or releases the net.</summary>
    OpenDrain,

    /// <summary>An input and a tri-state output on the same pin.</summary>
    Bidirectional,

    /// <summary>A positive supply pin: the part is powered while it is at 1 and its ground pins at 0.</summary>
    Power,

    /// <summary>Not connected inside the part.</summary>
    NotConnected,

    /// <summary>An analog pin.</summary>
    Analog,

    /// <summary>A ground supply pin: the part is powered while it is at 0 and its power pins at 1.</summary>
    Ground,
}

/// <summary>A grade of a part: a better or worse version of it, at its own price.</summary>
/// <param name="Id">Its id, unique within the part.</param>
/// <param name="NameKey">The key of its translated name.</param>
/// <param name="Price">The price of the part at this grade.</param>
public sealed record GradeData(string Id, string NameKey, Money Price);

/// <summary>What a part shows that changes as it runs, such as an LED's brightness.</summary>
/// <param name="Id">Its id, unique within the part.</param>
public sealed record VisualChannelData(string Id);
