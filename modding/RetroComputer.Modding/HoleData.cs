namespace RetroComputer.Modding;

/// <summary>A hole of a part, where a pin or the end of a wire plugs in, such as one of a breadboard's.</summary>
/// <param name="Name">Its name, unique within the part, never translated: <c>a1</c>, <c>tp50</c>.</param>
/// <param name="XMils">Its distance to the right of the part's origin, in thousandths of an inch.</param>
/// <param name="YMils">Its distance below the part's origin, in thousandths of an inch.</param>
public sealed record HoleData(string Name, int XMils, int YMils);

/// <summary>
/// Holes of a part joined by one piece of metal, such as a breadboard's strip or rail: whatever is
/// plugged into them is on the same net.
/// </summary>
public sealed record HoleGroupData
{
    /// <param name="holes">The names of the holes it joins, at least one.</param>
    /// <exception cref="ArgumentException">It joins no hole.</exception>
    public HoleGroupData(IReadOnlyList<string> holes)
    {
        ArgumentNullException.ThrowIfNull(holes);
        if (holes.Count == 0)
            throw new ArgumentException("A hole group joins at least one hole.", nameof(holes));

        Holes = [.. holes];
    }

    /// <summary>The names of the holes it joins.</summary>
    public IReadOnlyList<string> Holes { get; }

    /// <summary>
    /// The level the metal is held at, such as a powered breadboard's rails; <see langword="null"/>, the default,
    /// for a group nothing holds. Pure data: the part has no chip and no invisible pin for it, and the game
    /// holds the net at the level while the workbench is powered.
    /// </summary>
    public HoleLevel? Level { get; init; }
}

/// <summary>The level a hole group is held at.</summary>
public enum HoleLevel
{
    /// <summary>The positive supply, 5 V.</summary>
    FiveVolts,

    /// <summary>Ground, 0 V.</summary>
    Ground,
}
