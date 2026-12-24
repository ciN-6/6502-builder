using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Where everything of a build lies on the workbench, in thousandths of an inch: each part's origin, pins
/// and body, each hole, each wire's path. Made once per <see cref="Topology"/>, it answers what is under
/// the pointer and where a part dropped on the workbench snaps to.
/// </summary>
public sealed class WorkbenchLayout
{
    /// <summary>How close to a hole or a pin the pointer must be to take it, in thousandths of an inch: half the pin pitch.</summary>
    public const double ReachMils = Package.PinPitchMils / 2.0;

    /// <summary>How close to a wire the pointer must be to take it.</summary>
    public const double WireReachMils = 35;

    /// <summary>How far from where it is dropped a DIP looks for holes to plant its pins in.</summary>
    private const double SnapReachMils = 2.5 * Package.PinPitchMils;

    private readonly Dictionary<(long X, long Y), List<LaidHole>> _holesAt = [];
    private readonly Dictionary<int, LaidPart> _partsById = [];
    private readonly Dictionary<(int HolderId, string Hole), int> _taken = [];

    private WorkbenchLayout(Topology? topology)
    {
        Version = topology?.Version ?? 0;
        var parts = new List<LaidPart>();
        var holes = new List<LaidHole>();
        if (topology is not null)
        {
            // Parts with holes first: they hold the others, which are drawn over them.
            foreach (var part in topology.Parts)
            {
                if (part.Data.HolesAt(part.Part.Grade).Count > 0)
                    parts.Add(LayHolder(part, holes));
            }

            foreach (var part in topology.Parts)
            {
                if (part.Data.HolesAt(part.Part.Grade).Count == 0 && !part.Part.IsInSocket)
                    parts.Add(LayPart(part));
            }

            // Chips in a socket last: they lie on the programmer that holds them.
            foreach (var part in topology.Parts)
            {
                if (part.Data.HolesAt(part.Part.Grade).Count == 0 && part.Part.IsInSocket)
                    parts.Add(LayPart(part));
            }
        }

        Parts = parts;
        Holes = holes;

        var wires = new List<LaidWire>();
        foreach (var wire in topology?.Wires ?? [])
            wires.Add(LayWire(wire));
        Wires = wires;

        foreach (var part in topology?.Parts ?? [])
        {
            foreach (var pin in part.Part.PlantedPins)
                _taken[(pin.HolderId, pin.Hole)] = part.Part.Id;
        }

        foreach (var wire in wires)
        {
            foreach (var end in wire.Wire.Wire.From.Plugs.Concat(wire.Wire.Wire.To.Plugs))
            {
                if (end.Hole is { } hole)
                    _taken[(end.PartId, hole)] = wire.Wire.Wire.Id;
            }
        }
    }

    /// <summary>The layout of no build at all.</summary>
    public static WorkbenchLayout Empty { get; } = new(null);

    /// <summary>The <see cref="Topology.Version"/> it was made from.</summary>
    public long Version { get; }

    /// <summary>The parts, those holding others first, each group in the order of their ids: the order they are drawn in.</summary>
    public IReadOnlyList<LaidPart> Parts { get; }

    /// <summary>The wires, in the order of their ids.</summary>
    public IReadOnlyList<LaidWire> Wires { get; }

    /// <summary>Every hole of every part.</summary>
    public IReadOnlyList<LaidHole> Holes { get; }

    public static WorkbenchLayout Of(Topology topology) => new(topology);

    /// <summary>The part with this id in the build.</summary>
    public LaidPart? Part(int placedId) => _partsById.GetValueOrDefault(placedId);

    /// <summary>Whether a pin or the end of a wire is already in this hole.</summary>
    public bool IsTaken(int holderId, string hole) => _taken.ContainsKey((holderId, hole));

    /// <summary>Whether a pin or the end of a wire of anything but the part <paramref name="placedId"/> is already in this hole.</summary>
    public bool IsTakenByOther(int holderId, string hole, int placedId) =>
        _taken.TryGetValue((holderId, hole), out var occupant) && occupant != placedId;

    /// <summary>The hole nearest <paramref name="point"/> within <see cref="ReachMils"/>, if any.</summary>
    public LaidHole? HoleAt(PaintPoint point)
    {
        LaidHole? nearest = null;
        var best = ReachMils * ReachMils;
        foreach (var hole in Holes)
        {
            var distance = SquaredDistance(hole.At, point);
            if (distance <= best)
            {
                best = distance;
                nearest = hole;
            }
        }

        return nearest;
    }

    /// <summary>
    /// Where a wire's end plugs in at <paramref name="point"/>: the nearest hole, else the nearest pin
    /// planted nowhere (a module's), within <see cref="ReachMils"/>.
    /// </summary>
    public (CircuitPoint Point, PaintPoint At)? ConnectionAt(PaintPoint point)
    {
        if (HoleAt(point) is { } hole)
            return (CircuitPoint.AtHole(hole.HolderId, hole.Name), hole.At);

        (CircuitPoint, PaintPoint)? nearest = null;
        var best = ReachMils * ReachMils;
        foreach (var part in Parts)
        {
            for (var pin = 1; pin <= part.Pins.Count; pin++)
            {
                if (part.IsPlanted(pin) || !part.Part.Data.HasLeg(pin) || part.Part.Data.IsProbePin(pin))
                    continue;
                var distance = SquaredDistance(part.Pins[pin - 1], point);
                if (distance <= best)
                {
                    best = distance;
                    nearest = (CircuitPoint.AtPin(part.Part.Part.Id, pin), part.Pins[pin - 1]);
                }
            }
        }

        return nearest;
    }

    /// <summary>
    /// The pin nearest <paramref name="point"/> within <see cref="ReachMils"/>, on the part on top where two meet, tagged
    /// with its number and name (<see cref="PinLabels.Tag"/>); <see langword="null"/> where no pin is, an empty hole included.
    /// </summary>
    public PinTag? PinTagAt(PaintPoint point)
    {
        PinTag? nearest = null;
        var best = ReachMils * ReachMils;
        foreach (var part in Parts)
        {
            for (var pin = 1; pin <= part.Pins.Count; pin++)
            {
                if (!part.Part.Data.HasLeg(pin))
                    continue;
                var distance = SquaredDistance(part.Pins[pin - 1], point);
                if (distance <= best)
                {
                    best = distance;
                    nearest = new PinTag(part.Pins[pin - 1], PinLabels.Tag(part.Part.Data, pin));
                }
            }
        }

        return nearest;
    }

    /// <summary>The control under <paramref name="point"/>, on a part on top of the others, if any.</summary>
    public LaidControl? ControlAt(PaintPoint point)
    {
        for (var i = Parts.Count - 1; i >= 0; i--)
        {
            var part = Parts[i];
            var data = part.Part.Data;
            for (var c = 0; c < data.Controls.Count; c++)
            {
                if (data.Controls[c].Bounds is not { } bounds || !bounds.Contains(part.Orientation.Unrotate(point - part.Origin)))
                    continue;
                var control = data.Controls[c];
                var values = control.ValueCount;
                if (control.Kind == ControlKind.Selector && data.Grade(part.Part.Part.Grade) is { } grade)
                    values = grade.OpenPositions(control.Id, values);
                var value = c < part.Part.ControlValues.Length ? part.Part.ControlValues[c] : 0;
                return new LaidControl(part.Part.Part.Id, c, control, value, values);
            }
        }

        return null;
    }

    /// <summary>What is under <paramref name="point"/>: a wire first, then a part on top of the others, then a part holding them.</summary>
    public WorkbenchItem? ItemAt(PaintPoint point)
    {
        for (var i = Wires.Count - 1; i >= 0; i--)
        {
            if (Wires[i].Curve.DistanceTo(point) <= WireReachMils)
                return new WorkbenchItem(Wires[i].Wire.Wire.Id, IsWire: true);
        }

        for (var i = Parts.Count - 1; i >= 0; i--)
        {
            if (Parts[i].Bounds.Contains(point))
                return new WorkbenchItem(Parts[i].Part.Part.Id, IsWire: false);
        }

        return null;
    }

    /// <summary>Where the point of the circuit lies, if it is in the build.</summary>
    /// <summary>The part whose body is under a point, the one drawn last if several are, wires aside.</summary>
    public LaidPart? PartAt(PaintPoint point)
    {
        for (var i = Parts.Count - 1; i >= 0; i--)
        {
            if (Parts[i].Bounds.Contains(point))
                return Parts[i];
        }

        return null;
    }

    /// <summary>The first part placed with a socket for a chip, such as the programmer, under a point.</summary>
    public LaidPart? SocketAt(PaintPoint point)
    {
        foreach (var part in Parts)
        {
            if (part.Part.Data.Socket is not null && part.Bounds.Contains(point))
                return part;
        }

        return null;
    }

        public PaintPoint? PointOf(CircuitPoint point)
    {
        if (!_partsById.TryGetValue(point.PartId, out var part))
            return null;
        if (point.Hole is null)
            return point.Pin <= part.Pins.Count ? part.Pins[point.Pin - 1] : null;
        var hole = part.Part.Data.HolesAt(part.Part.Part.Grade).FirstOrDefault(each => each.Name == point.Hole);
        return hole is null ? null : part.Origin + part.Orientation.Rotate(new PaintPoint(hole.XMils, hole.YMils));
    }

    /// <summary>
    /// Where a DIP or a module whose pin 1 is wanted at <paramref name="pin1"/> snaps to: the nearest hole for pin
    /// 1 from which every pin falls in a hole, no two on the same piece of metal, so that a DIP straddles a
    /// breadboard's groove and a module's connector sits across strips. <see langword="null"/> when there is none near.
    /// </summary>
    /// <param name="data">The part's data.</param>
    /// <param name="pin1">Where its origin, pin 1, is wanted.</param>
    /// <param name="orientation">Which way it is turned.</param>
    public PinPlacement? SnapPins(PartData data, PaintPoint pin1, Orientation orientation = Orientation.None)
    {
        var offsets = PackageGeometry.PinOffsets(data);
        for (var i = 0; i < offsets.Length; i++)
            offsets[i] = orientation.Rotate(offsets[i]);
        PinPlacement? best = null;
        var bestDistance = SnapReachMils * SnapReachMils;
        foreach (var start in Holes)
        {
            var distance = SquaredDistance(start.At, pin1);
            if (distance > bestDistance)
                continue;

            if (TryPlant(data, start.At, offsets) is { } planted)
            {
                bestDistance = distance;
                best = new PinPlacement(new WorkbenchPoint((int)Math.Round(start.At.X), (int)Math.Round(start.At.Y)), planted);
            }
        }

        return best;
    }

    /// <summary>
    /// The holes a DIP or a module turned to <paramref name="orientation"/> with its origin exactly at <paramref name="origin"/>
    /// would be planted in, each pin in a hole that nothing but the part <paramref name="placedId"/> takes, no two on the same
    /// piece of metal; <see langword="null"/> when a pin falls elsewhere.
    /// </summary>
    public IReadOnlyList<PlantedPin>? PlantExactly(PartData data, PaintPoint origin, Orientation orientation, int placedId)
    {
        var offsets = PackageGeometry.PinOffsets(data);
        for (var i = 0; i < offsets.Length; i++)
            offsets[i] = orientation.Rotate(offsets[i]);
        var planted = TryPlant(data, origin, offsets);
        return planted is not null && planted.All(pin => !IsTakenByOther(pin.HolderId, pin.Hole, placedId)) ? planted : null;
    }

    /// <summary>The hole exactly at a point of the workbench, if any.</summary>
    public LaidHole? HoleExactlyAt(PaintPoint point) => _holesAt.TryGetValue(Key(point), out var holes) ? holes[0] : null;

    private PlantedPin[]? TryPlant(PartData data, PaintPoint start, PaintPoint[] offsets)
    {
        var planted = new List<PlantedPin>(offsets.Length);
        var metal = new HashSet<(int, int)>();
        for (var pin = 1; pin <= offsets.Length; pin++)
        {
            if (!data.HasLeg(pin))
                continue;
            var at = start + offsets[pin - 1];
            if (!_holesAt.TryGetValue(Key(at), out var holes))
                return null;
            var hole = holes[0];
            if (!metal.Add((hole.HolderId, hole.Group)))
                return null;
            planted.Add(new PlantedPin(pin, hole.HolderId, hole.Name));
        }

        return [.. planted];
    }

    private LaidPart LayHolder(TopologyPart part, List<LaidHole> holes)
    {
        var laid = LayPart(part);
        var groupOf = new Dictionary<string, int>(StringComparer.Ordinal);
        var holeGroups = part.Data.HoleGroupsAt(part.Part.Grade);
        for (var group = 0; group < holeGroups.Count; group++)
        {
            foreach (var name in holeGroups[group].Holes)
                groupOf[name] = group;
        }

        var ungrouped = holeGroups.Count;
        foreach (var hole in part.Data.HolesAt(part.Part.Grade))
        {
            var group = groupOf.TryGetValue(hole.Name, out var found) ? found : ungrouped++;
            var at = laid.Origin + part.Part.Orientation.Rotate(new PaintPoint(hole.XMils, hole.YMils));
            var laidHole = new LaidHole(part.Part.Id, hole.Name, at, group);
            holes.Add(laidHole);
            if (!_holesAt.TryGetValue(Key(at), out var here))
                _holesAt[Key(at)] = here = [];
            here.Add(laidHole);
        }

        return laid;
    }

    private LaidPart LayPart(TopologyPart part)
    {
        var origin = new PaintPoint(part.Part.Position.XMils, part.Part.Position.YMils);
        var orientation = part.Part.Orientation;
        var pins = PackageGeometry.PinOffsets(part.Data);
        for (var i = 0; i < pins.Length; i++)
            pins[i] = origin + orientation.Rotate(pins[i]);

        // A chip in a socket is held by every pin: no wire plugs onto it.
        var planted = new bool[pins.Length];
        if (part.Part.IsInSocket)
            Array.Fill(planted, true);
        foreach (var pin in part.Part.PlantedPins)
        {
            if (pin.Pin < 1 || pin.Pin > pins.Length || !_partsById.TryGetValue(pin.HolderId, out var holder))
                continue;
            var hole = holder.Part.Data.HolesAt(holder.Part.Part.Grade).FirstOrDefault(each => each.Name == pin.Hole);
            if (hole is null)
                continue;
            pins[pin.Pin - 1] = holder.Origin + holder.Orientation.Rotate(new PaintPoint(hole.XMils, hole.YMils));
            planted[pin.Pin - 1] = true;
        }

        // The body as the part's data has it, then turned.
        var local = new PaintPoint[pins.Length];
        for (var i = 0; i < pins.Length; i++)
            local[i] = orientation.Unrotate(pins[i] - origin);
        var body = orientation.Rotate(PackageGeometry.Body(part.Data, local, part.Part.Grade));
        var bounds = new PaintRectangle(origin.X + body.X, origin.Y + body.Y, body.Width, body.Height);
        var laid = new LaidPart(part, origin, pins, planted, bounds);
        // Holders are laid before the parts planted in them, so a part finds its holder here.
        _partsById[part.Part.Id] = laid;
        return laid;
    }

    private LaidWire LayWire(TopologyWire wire)
    {
        var path = new List<PaintPoint>(wire.Wire.Bends.Count + 2);
        var corners = new List<bool>(wire.Wire.Bends.Count + 2);
        if (PointOf(wire.Wire.From.First) is { } from)
        {
            path.Add(from);
            corners.Add(false);
        }
        foreach (var bend in wire.Wire.Bends)
        {
            path.Add(new PaintPoint(bend.XMils, bend.YMils));
            corners.Add(bend.Corner);
        }
        if (PointOf(wire.Wire.To.First) is { } to)
        {
            path.Add(to);
            corners.Add(false);
        }
        return new LaidWire(wire, path, WireCurve.Through(path, corners), PlugsOf(wire.Wire.From), PlugsOf(wire.Wire.To), corners);
    }

    private List<PaintPoint> PlugsOf(WireEnd end)
    {
        var plugs = new List<PaintPoint>(end.Plugs.Count);
        foreach (var plug in end.Plugs)
        {
            if (PointOf(plug) is { } at)
                plugs.Add(at);
        }

        return plugs;
    }

    private static (long, long) Key(PaintPoint point) => ((long)Math.Round(point.X), (long)Math.Round(point.Y));

    private static double SquaredDistance(PaintPoint a, PaintPoint b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
}

/// <summary>A part of the build where it lies.</summary>
/// <param name="Part">The part, as the topology has it.</param>
/// <param name="Origin">Its origin on the workbench (<see cref="IPainter"/>).</param>
/// <param name="Pins">Where each of its pins is on the workbench, pin <c>n</c> at index <c>n − 1</c>.</param>
/// <param name="Planted">Whether each pin is planted in a hole.</param>
/// <param name="Bounds">The rectangle its body covers on the workbench.</param>
public sealed record LaidPart(TopologyPart Part, PaintPoint Origin, IReadOnlyList<PaintPoint> Pins, IReadOnlyList<bool> Planted, PaintRectangle Bounds)
{
    /// <summary>Which way it is turned around its origin.</summary>
    public Orientation Orientation => Part.Part.Orientation;

    public bool IsPlanted(int pin) => Planted[pin - 1];

    /// <summary>Where a pin is while planted in no hole: a probe's end rests there.</summary>
    public PaintPoint RestOf(int pin) => Origin + Orientation.Rotate(PackageGeometry.PinOffsets(Part.Data)[pin - 1]);
}

/// <summary>A wire of the build and the path it follows on the workbench, end to end.</summary>
/// <param name="Wire">The wire, as the topology has it.</param>
/// <param name="Path">Its points: its first end, its Bends, its other end.</param>
/// <param name="Curve">The curve it is drawn along and clicked on, through its points.</param>
/// <param name="FromPlugs">Where the plugs of its first end are, plug 1 first; the curve starts at plug 1.</param>
/// <param name="ToPlugs">Where the plugs of its other end are.</param>
/// <param name="PathCorners">Whether each point of <paramref name="Path"/> is a Corner: false for its ends; none when it has no Corner.</param>
public sealed record LaidWire(
    TopologyWire Wire, IReadOnlyList<PaintPoint> Path, WireCurve Curve, IReadOnlyList<PaintPoint>? FromPlugs = null, IReadOnlyList<PaintPoint>? ToPlugs = null,
    IReadOnlyList<bool>? PathCorners = null)
{
    /// <summary>Its Bends, in order along the wire, each with whether it is a Corner.</summary>
    public IReadOnlyList<BendHandle> Bends =>
        [.. Path.Skip(1).SkipLast(1).Select((at, i) => new BendHandle(at, PathCorners is not null && PathCorners[i + 1]))];

    /// <summary>How many conductors it has; 1 for a wire.</summary>
    public int Conductors => Wire.Wire.Conductors;
}

/// <summary>A hole of a part on the workbench.</summary>
/// <param name="HolderId">The id of the part it belongs to.</param>
/// <param name="Name">Its name: <c>a1</c>.</param>
/// <param name="At">Where it is on the workbench.</param>
/// <param name="Group">The piece of metal it is on, numbered within its part.</param>
public sealed record LaidHole(int HolderId, string Name, PaintPoint At, int Group);

/// <summary>A part or a wire of the build, by its id.</summary>
public sealed record WorkbenchItem(int PlacedId, bool IsWire);

/// <summary>Where a DIP or a module goes: its origin, pin 1, and each pin's hole.</summary>
public sealed record PinPlacement(WorkbenchPoint Position, IReadOnlyList<PlantedPin> PlantedPins);

/// <summary>A control of a part of the build, where the player operates it.</summary>
/// <param name="PlacedId">The part's id in the build.</param>
/// <param name="Index">The control's index, in the order the part's data declares them.</param>
/// <param name="Control">The control.</param>
/// <param name="Value">Its value, as the build holds it.</param>
/// <param name="Values">How many values it takes at the part's grade: a selector's open positions, two otherwise.</param>
public sealed record LaidControl(int PlacedId, int Index, ControlData Control, int Value, int Values);

/// <summary>A Bend of a wire as the view shows it: where it is, and whether it is a Corner (a square handle) or a soft Bend (a round one).</summary>
public readonly record struct BendHandle(PaintPoint At, bool Corner);
