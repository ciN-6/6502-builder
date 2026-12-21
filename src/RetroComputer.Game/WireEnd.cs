using RetroComputer.Simulation;

namespace RetroComputer.Game;

/// <summary>
/// One end of a placed wire, or cable (ADR-0012): a row of plugs, one per conductor, and the Orientation of the end. The
/// row is straight, one pin pitch between plugs, on a single holder: holes of one part, or pins of one part. Plug 1 is at its
/// start and the Orientation says which way the row runs from it, as seen on the workbench: <see cref="Orientation.None"/> to
/// the right, a quarter turn clockwise downwards, and so on; turning an end flips the cable, and conductor <c>i</c> still joins
/// plug <c>i</c> to plug <c>i</c> of the other end. A wire of one conductor is an end of one plug, whose Orientation is of no
/// consequence.
/// </summary>
public sealed record WireEnd
{
    /// <param name="plugs">The plugs from plug 1, at least one.</param>
    /// <param name="orientation">The Orientation of the end, where plug 1 lies: which way the row runs from it.</param>
    /// <exception cref="ArgumentException">There is no plug.</exception>
    public WireEnd(IReadOnlyList<CircuitPoint> plugs, Orientation orientation = Orientation.None)
    {
        ArgumentNullException.ThrowIfNull(plugs);
        if (plugs.Count == 0)
            throw new ArgumentException("An end has a plug at least.", nameof(plugs));
        Plugs = [.. plugs];
        Orientation = orientation;
    }

    /// <summary>The plugs, from plug 1.</summary>
    public IReadOnlyList<CircuitPoint> Plugs { get; }

    /// <summary>Which way the row runs from plug 1.</summary>
    public Orientation Orientation { get; }

    /// <summary>Plug 1.</summary>
    public CircuitPoint First => Plugs[0];

    /// <summary>The end of a wire of one conductor, at <see cref="Orientation.None"/>.</summary>
    public static implicit operator WireEnd(CircuitPoint plug) => new([plug]);

    /// <summary>The end of a wire of one conductor, for languages with no conversion operators.</summary>
    public static WireEnd FromPoint(CircuitPoint plug) => plug;

    /// <inheritdoc/>
    public bool Equals(WireEnd? other) => other is not null && Orientation == other.Orientation && Plugs.SequenceEqual(other.Plugs);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Orientation, Plugs.Count, Plugs[0]);

    /// <inheritdoc/>
    public override string ToString() => Plugs.Count == 1 ? Plugs[0].ToString() : $"{Plugs.Count} plugs from {Plugs[0]}, {Orientation}";
}
