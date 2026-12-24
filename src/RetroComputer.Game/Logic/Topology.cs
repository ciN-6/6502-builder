using System.Collections.Immutable;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Logic;

/// <summary>
/// The build as the view draws it, and how its pins and wires map to the snapshot's nets. Immutable and
/// shared by reference between snapshots: a new one, with a higher <see cref="Version"/>, only when the
/// build changes, so the view redraws the build only then.
/// </summary>
public sealed class Topology
{
    internal Topology(long version, ImmutableArray<TopologyPart> parts, ImmutableArray<TopologyWire> wires, int netCount, CircuitNets? nets = null)
    {
        Nets = nets;
        Version = version;
        Parts = parts;
        Wires = wires;
        NetCount = netCount;
        var visuals = 0;
        var readings = 0;
        var elements = 0;
        var pins = 0;
        foreach (var part in parts)
        {
            visuals += part.Data.VisualChannels.Count;
            readings += part.Data.Reading?.Size ?? 0;
            elements += part.Data.ElementCount;
            pins += part.Data.Pins.Count;
        }
        VisualCount = visuals;
        ReadingSize = readings;
        ElementCount = elements;
        PinCount = pins;
    }

    /// <summary>The nets of the circuit this was made from, kept to tell which net a hole is on; none for the empty build.</summary>
    internal CircuitNets? Nets { get; }

    /// <summary>
    /// The number of the net a hole or pin is on, as the pins and wires of this topology number them, or −1 if no pin is on it.
    /// Contacts a control makes are not in it. Answers from the circuit compiled with the build, never from the simulation.
    /// </summary>
    /// <exception cref="ArgumentException">The part, the pin or the hole does not exist.</exception>
    public int NetOf(CircuitPoint point) => Nets?.NetOf(point) ?? -1;

    /// <summary>Its number, higher at each change of the build.</summary>
    public long Version { get; }

    /// <summary>The parts placed, wires aside, in the order of their ids.</summary>
    public ImmutableArray<TopologyPart> Parts { get; }

    /// <summary>The wires, in the order of their ids.</summary>
    public ImmutableArray<TopologyWire> Wires { get; }

    /// <summary>How many nets the build has: the length of the snapshot's net arrays.</summary>
    public int NetCount { get; }

    /// <summary>How many visual values the parts have: the length of <see cref="Snapshot.PartVisuals"/>.</summary>
    public int VisualCount { get; }

    /// <summary>How many values the instruments' readings hold: the length of <see cref="Snapshot.Readings"/>.</summary>
    public int ReadingSize { get; }

    /// <summary>How many elements the parts have: the length of <see cref="Snapshot.Overloads"/>.</summary>
    public int ElementCount { get; }

    /// <summary>How many parts the build has: the length of <see cref="Snapshot.Heats"/>.</summary>
    public int PartCount => Parts.Length;

    /// <summary>How many pins the parts have: the length of <see cref="Snapshot.PinConflicts"/>.</summary>
    public int PinCount { get; }

    /// <summary>The empty build's, version 0.</summary>
    internal static Topology Empty { get; } = new(0, [], [], 0);
}

/// <summary>A part of the <see cref="Topology"/>.</summary>
/// <param name="Part">The part as placed.</param>
/// <param name="Data">Its data.</param>
/// <param name="NetOfPin">The net of each of its pins (pin <c>n</c> at index <c>n − 1</c>), or −1 for a pin on no net.</param>
/// <param name="ControlValues">The value of each of its controls, in the order its data declares them.</param>
/// <param name="VisualOffset">Where its visual values start in <see cref="Snapshot.PartVisuals"/>, one per visual channel.</param>
/// <param name="ReadingOffset">Where its reading starts in <see cref="Snapshot.Readings"/>, if it has one.</param>
/// <param name="Standing">Whether it is installed, or a ghost part or a pending part.</param>
public sealed record TopologyPart(
    PlacedPart Part, PartData Data, ImmutableArray<int> NetOfPin, ImmutableArray<int> ControlValues, int VisualOffset, int ReadingOffset,
    PartStanding Standing = PartStanding.Installed)
{
    /// <summary>Where the overloads of its elements start in <see cref="Snapshot.Overloads"/>, one per element (<see cref="PartData.ElementCount"/>).</summary>
    public int ElementOffset { get; init; }

    /// <summary>Where its pins start in <see cref="Snapshot.PinConflicts"/>, one per pin: pin <c>n</c> at <c>PinOffset + n − 1</c>.</summary>
    public int PinOffset { get; init; }

    /// <summary>The numbers of its elements that burnt out, in order, the power on or off; empty for an intact part.</summary>
    public ImmutableArray<int> BurntElements { get; init; } = [];

    /// <summary>Whether the part burnt out as a whole (a chip from heat, a supply from a short circuit): inert, drawn with the mark of a burnt part.</summary>
    public bool IsWholeBurnt { get; init; }

    /// <summary>
    /// The step of damage the chip reached from heat, 0 (healthy) to 3, for the view to draw a crack that grows with it; it says
    /// nothing in words. A chip burnt out has the burn mark in its place.
    /// </summary>
    public int DamageStep { get; init; }

    /// <summary>Whether the part counts as burnt out: one of its elements did, or the whole part did.</summary>
    public bool IsBurnt => !BurntElements.IsEmpty || IsWholeBurnt;
}

/// <summary>How a part of the <see cref="Topology"/> stands in the build. Every part is installed until the rules layer makes the others.</summary>
public enum PartStanding
{
    /// <summary>A part as the game knows it, working or burnt out.</summary>
    Installed,

    /// <summary>A ghost part: the game no longer knows it as it was placed.</summary>
    Ghost,

    /// <summary>A pending part: a blueprint placed it before its tech unlocked.</summary>
    Pending,
}

/// <summary>A wire of the <see cref="Topology"/>.</summary>
/// <param name="Wire">The wire as placed.</param>
/// <param name="Nets">The net of each conductor, conductor <c>i</c> at index <c>i</c> (the one plug <c>i + 1</c> of both ends is on), or −1 if no pin is on it.</param>
public sealed record TopologyWire(PlacedWire Wire, ImmutableArray<int> Nets)
{
    /// <summary>The net of its first conductor, which is its only one for a wire of one conductor; −1 if no pin is on it.</summary>
    public int Net => Nets[0];
}
