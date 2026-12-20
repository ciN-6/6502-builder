using RetroComputer.Modding;
using System.Diagnostics.CodeAnalysis;
using RetroComputer.Simulation;

namespace RetroComputer.Game;

/// <summary>
/// What is placed on one workbench: parts, wires, the values of the parts' controls and the contents of chips with
/// non-volatile memory. It is data the
/// rules layer edits; the engine only runs a circuit compiled from it (ADR-0007). Parts and wires share
/// one space of ids, chosen by the view: a wire is a part like the others.
/// </summary>
/// <remarks>Parts and wires are kept in the order of their ids, so the same build always compiles to the same circuit.</remarks>
public sealed class Build
{
    private readonly SortedDictionary<int, PlacedPart> _parts = [];
    private readonly SortedDictionary<int, PlacedWire> _wires = [];
    private readonly Dictionary<(int PartId, string ControlId), int> _controls = [];
    private readonly SortedDictionary<int, byte[]> _contents = [];
    private readonly SortedDictionary<int, ChipSource> _sources = [];

    /// <summary>What occupies each hole, by the id of the part holding it: a planted pin's part or a wire.</summary>
    private readonly Dictionary<(int HolderId, string Hole), int> _occupants = [];

    /// <summary>The parts placed, wires aside, in the order of their ids.</summary>
    public IEnumerable<PlacedPart> Parts => _parts.Values;

    /// <summary>The wires, in the order of their ids.</summary>
    public IEnumerable<PlacedWire> Wires => _wires.Values;

    /// <summary>How many parts are placed, wires aside.</summary>
    public int PartCount => _parts.Count;

    /// <summary>How many wires are placed.</summary>
    public int WireCount => _wires.Count;

    /// <summary>Whether a part or a wire has this id.</summary>
    public bool HasId(int id) => _parts.ContainsKey(id) || _wires.ContainsKey(id);

    /// <summary>The part with this id, wires aside.</summary>
    public bool TryGetPart(int id, [NotNullWhen(true)] out PlacedPart? part) => _parts.TryGetValue(id, out part);

    /// <summary>The wire with this id.</summary>
    public bool TryGetWire(int id, [NotNullWhen(true)] out PlacedWire? wire) => _wires.TryGetValue(id, out wire);

    /// <summary>Whether nothing is plugged into a hole.</summary>
    public bool IsFree(int holderId, string hole) => !_occupants.ContainsKey((holderId, hole));

    /// <summary>The id of the part or wire plugged into a hole, if any.</summary>
    public int? Occupant(int holderId, string hole) => _occupants.TryGetValue((holderId, hole), out var id) ? id : null;

    /// <summary>Every control the player set, by part and control id, with its value.</summary>
    public IEnumerable<KeyValuePair<(int PartId, string ControlId), int>> Controls => _controls;

    /// <summary>The value a control of a part is set to; 0 until the player sets it.</summary>
    public int ControlValue(int partId, string controlId) => _controls.GetValueOrDefault((partId, controlId));

    /// <summary>
    /// The bytes of a chip with non-volatile memory (<see cref="PartData.Content"/>), such as an EEPROM's; empty for an
    /// erased chip, as a new one from the inventory is, and for a part with no content. They go with the chip: removed,
    /// it goes back to the inventory with the others, erased.
    /// </summary>
    public ReadOnlyMemory<byte> Content(int partId) => _contents.TryGetValue(partId, out var bytes) ? bytes : ReadOnlyMemory<byte>.Empty;

    /// <summary>Every chip's bytes that are not erased, by part id.</summary>
    public IEnumerable<KeyValuePair<int, byte[]>> Contents => _contents;

    /// <summary>
    /// The Editor's source a chip was written with by the programmer, beside its bytes, and whether it matched them;
    /// <see langword="null"/> for a chip never written from an Editor with a source. It goes with the chip, as its bytes do.
    /// </summary>
    public ChipSource? Source(int partId) => _sources.GetValueOrDefault(partId);

    /// <summary>The part the socket of the part <paramref name="holderId"/> holds, if any.</summary>
    public bool TryGetSocketed(int holderId, [NotNullWhen(true)] out PlacedPart? chip)
    {
        foreach (var part in _parts.Values)
        {
            if (part.Socket == holderId)
            {
                chip = part;
                return true;
            }
        }
        chip = null;
        return false;
    }

    /// <summary>
    /// Whether nothing else hangs on the part: no pin planted in its holes, no chip in its socket, no wire plugged into
    /// its holes or onto its pins. Only such a part can be removed, or a chip moved.
    /// </summary>
    public bool IsFree(int partId)
    {
        foreach (var (holder, _) in _occupants.Keys)
        {
            if (holder == partId) return false;
        }
        if (TryGetSocketed(partId, out _)) return false;
        foreach (var wire in _wires.Values)
        {
            if (wire.From.PartId == partId || wire.To.PartId == partId) return false;
        }
        return true;
    }

    internal void Add(PlacedPart part)
    {
        _parts.Add(part.Id, part);
        foreach (var pin in part.PlantedPins)
            _occupants.Add((pin.HolderId, pin.Hole), part.Id);
    }

    internal void Add(PlacedWire wire)
    {
        _wires.Add(wire.Id, wire);
        foreach (var end in (ReadOnlySpan<CircuitPoint>)[wire.From, wire.To])
        {
            if (end.Hole is not null)
                _occupants.Add((end.PartId, end.Hole), wire.Id);
        }
    }

    internal void RemovePart(int id)
    {
        var part = _parts[id];
        _parts.Remove(id);
        foreach (var pin in part.PlantedPins)
            _occupants.Remove((pin.HolderId, pin.Hole));
        foreach (var key in _controls.Keys.Where(key => key.PartId == id).ToList())
            _controls.Remove(key);
        _contents.Remove(id);
        _sources.Remove(id);
    }

    internal void RemoveWire(int id)
    {
        var wire = _wires[id];
        _wires.Remove(id);
        foreach (var end in (ReadOnlySpan<CircuitPoint>)[wire.From, wire.To])
        {
            if (end.Hole is not null)
                _occupants.Remove((end.PartId, end.Hole));
        }
    }

    /// <summary>
    /// Puts a part somewhere else, keeping its id, its controls and its content: its pins planted in other holes, or in a
    /// socket. The caller checks that the holes are free and that the part is free (<see cref="IsFree(int)"/>).
    /// </summary>
    internal void Move(PlacedPart moved)
    {
        var part = _parts[moved.Id];
        foreach (var pin in part.PlantedPins)
            _occupants.Remove((pin.HolderId, pin.Hole));
        _parts[moved.Id] = moved;
        foreach (var pin in moved.PlantedPins)
            _occupants.Add((pin.HolderId, pin.Hole), moved.Id);
    }

    /// <summary>Gives a wire other bends, keeping its id, its grade and its ends.</summary>
    internal void Bend(int wireId, IReadOnlyList<WorkbenchPoint> bends) => _wires[wireId] = _wires[wireId] with { Bends = [.. bends] };

    /// <summary>Places a part at another grade, keeping everything else: a piece of equipment whose better grade was bought.</summary>
    internal void SetGrade(int partId, string grade) => _parts[partId] = _parts[partId] with { Grade = grade };

    internal void SetControl(int partId, string controlId, int value) => _controls[(partId, controlId)] = value;

    /// <summary>
    /// Gives a placed part's chip its bytes, copied: the engine reads them without copying, so they are never changed in
    /// place. The caller checks their count against the part's <see cref="PartData.Content"/>.
    /// </summary>
    internal void SetContent(int partId, ReadOnlySpan<byte> bytes)
    {
        if (!_parts.ContainsKey(partId))
            throw new ArgumentException($"No part has the id {partId}.", nameof(partId));
        _contents[partId] = bytes.ToArray();
    }

    /// <summary>Gives a placed chip the source it was written with, or takes it away.</summary>
    internal void SetSource(int partId, ChipSource? source)
    {
        if (!_parts.ContainsKey(partId))
            throw new ArgumentException($"No part has the id {partId}.", nameof(partId));
        if (source is null)
            _sources.Remove(partId);
        else
            _sources[partId] = source;
    }
}

/// <summary>The Editor's source a chip was written with, kept beside its bytes.</summary>
/// <param name="Text">The source.</param>
/// <param name="IsOutOfDate">Whether it no longer matched the image written, as the Editor's flag said.</param>
public sealed record ChipSource(string Text, bool IsOutOfDate);

/// <summary>A part placed in a build, wires aside.</summary>
/// <param name="Id">Its id in the build, chosen by the view.</param>
/// <param name="PartId">The id of the part, prefixed with its mod's id: <c>core.w65c02s</c>.</param>
/// <param name="Grade">The id of its grade, or <see langword="null"/> for a part without grades.</param>
/// <param name="Position">Where it lies on the workbench, in thousandths of an inch.</param>
/// <param name="PlantedPins">Its pins planted in the holes of other parts, such as a breadboard's; empty for a part reached by wires only.</param>
/// <param name="Socket">
/// The id of the part whose socket holds it, such as the programmer's, apart from the circuit: its pins are then planted
/// nowhere and on no net, and it does not run; <see langword="null"/> for a part in the circuit.
/// </param>
/// <param name="Orientation">
/// Which way it is turned around its <paramref name="Position"/>, its origin; always <see cref="Orientation.None"/> for a part
/// with two leads, which the holes of its leads turn.
/// </param>
public sealed record PlacedPart(
    int Id, string PartId, string? Grade, WorkbenchPoint Position, IReadOnlyList<PlantedPin> PlantedPins, int? Socket = null,
    Orientation Orientation = Orientation.None)
{
    /// <summary>Whether a socket holds it, apart from the circuit.</summary>
    public bool IsInSocket => Socket is not null;
}

/// <summary>
/// A wire placed in a build: a path of points from one end to the other, each end plugged into a hole or
/// onto a pin. It is a part, taken from the inventory like the others.
/// </summary>
/// <param name="Id">Its id in the build, chosen by the view.</param>
/// <param name="PartId">The id of the part it is, such as a jumper wire.</param>
/// <param name="Grade">The id of its grade, or <see langword="null"/> for a part without grades.</param>
/// <param name="From">Where one end plugs in.</param>
/// <param name="To">Where the other end plugs in.</param>
/// <param name="Bends">The points it passes through between its ends, on the workbench.</param>
public sealed record PlacedWire(int Id, string PartId, string? Grade, CircuitPoint From, CircuitPoint To, IReadOnlyList<WorkbenchPoint> Bends);
