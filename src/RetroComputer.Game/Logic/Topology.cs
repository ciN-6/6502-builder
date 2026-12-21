using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Game.Logic;

/// <summary>
/// The build as the view draws it, and how its pins and wires map to the snapshot's nets. Immutable and
/// shared by reference between snapshots: a new one, with a higher <see cref="Version"/>, only when the
/// build changes, so the view redraws the build only then.
/// </summary>
public sealed class Topology
{
    internal Topology(long version, ImmutableArray<TopologyPart> parts, ImmutableArray<TopologyWire> wires, int netCount)
    {
        Version = version;
        Parts = parts;
        Wires = wires;
        NetCount = netCount;
        var visuals = 0;
        var readings = 0;
        foreach (var part in parts)
        {
            visuals += part.Data.VisualChannels.Count;
            readings += part.Data.Reading?.Size ?? 0;
        }
        VisualCount = visuals;
        ReadingSize = readings;
    }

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
    PartStanding Standing = PartStanding.Installed);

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
/// <param name="Net">The net it is on, or −1 if no pin is on it.</param>
public sealed record TopologyWire(PlacedWire Wire, int Net);
