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
public sealed partial class Build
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
            if (wire.From.Plugs.Concat(wire.To.Plugs).Any(plug => plug.PartId == partId)) return false;
        }
        return true;
    }

    // The mutators below note each change in the journal, if one is open (BuildJournal.cs); SetControl never does.

    internal void Add(PlacedPart part)
    {
        PutPart(part);
        NotePartAdded(part);
    }

    internal void Add(PlacedWire wire)
    {
        PutWire(wire);
        NoteWireAdded(wire);
    }

    /// <summary>Takes a part off the build, with where its controls are set, its bytes and its source; the journal keeps them.</summary>
    internal void RemovePart(int id)
    {
        NotePartRemoved(_parts[id]);
        TakePart(id);
    }

    internal void RemoveWire(int id)
    {
        var wire = _wires[id];
        TakeWire(id);
        NoteWireRemoved(wire);
    }

    /// <summary>
    /// Puts a part somewhere else, keeping its id, its controls and its content: its pins planted in other holes, or in a
    /// socket. The caller checks that the holes are free and that the part is free (<see cref="IsFree(int)"/>).
    /// </summary>
    internal void Move(PlacedPart moved)
    {
        var before = _parts[moved.Id];
        PutAt(moved);
        NoteMoved(before, moved);
    }

    /// <summary>Gives a wire other bends, keeping its id, its grade and its ends.</summary>
    internal void Bend(int wireId, IReadOnlyList<WorkbenchPoint> bends) => Reshape(_wires[wireId] with { Bends = [.. bends] });

    /// <summary>Puts a wire in another shape, keeping its id and its grade: other bends, ends turned with their part, or an end moved.</summary>
    internal void Reshape(PlacedWire after)
    {
        var before = _wires[after.Id];
        PutShape(after);
        NoteBent(before, after);
    }

    internal void SetControl(int partId, string controlId, int value) => _controls[(partId, controlId)] = value;

    /// <summary>
    /// Gives a placed part its <see cref="PlacedPart.Name"/>, or takes it away with <see langword="null"/>. Like
    /// <see cref="SetControl"/>, it is never noted in the journal: it is no undo step, and no undo sets a name back on a part that stays.
    /// The caller has normalised the text (<see cref="PartNames.Normalize"/>).
    /// </summary>
    internal void Rename(int partId, string? name) => _parts[partId] = _parts[partId] with { Name = name };

    /// <summary>
    /// Gives a placed part's chip its bytes, copied: the engine reads them without copying, so they are never changed in
    /// place. The caller checks their count against the part's <see cref="PartData.Content"/>.
    /// </summary>
    internal void SetContent(int partId, ReadOnlySpan<byte> bytes)
    {
        if (!_parts.ContainsKey(partId))
            throw new ArgumentException($"No part has the id {partId}.", nameof(partId));
        var before = _contents.GetValueOrDefault(partId);
        var after = bytes.ToArray();
        _contents[partId] = after;
        NoteContent(partId, before, after);
    }

    /// <summary>Gives a placed chip the source it was written with, or takes it away.</summary>
    internal void SetSource(int partId, ChipSource? source)
    {
        if (!_parts.ContainsKey(partId))
            throw new ArgumentException($"No part has the id {partId}.", nameof(partId));
        var before = _sources.GetValueOrDefault(partId);
        PutSource(partId, source);
        NoteSource(partId, before, source);
    }
}

/// <summary>The rules for the <b>Name</b> the player gives a placed part.</summary>
public static class PartNames
{
    /// <summary>The most characters a Name holds.</summary>
    public const int MaxLength = 24;

    /// <summary>
    /// What a text typed becomes: spaces trimmed at both ends and at most <see cref="MaxLength"/> characters (never cutting a
    /// surrogate pair in two), <see langword="null"/> when nothing is left, which gives the part its model's name back.
    /// </summary>
    public static string? Normalize(string? text)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        if (trimmed.Length > MaxLength)
        {
            var length = char.IsHighSurrogate(trimmed[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            trimmed = trimmed[..length].TrimEnd();
        }
        return trimmed.Length == 0 ? null : trimmed;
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
/// <param name="Name">
/// The <b>Name</b> the player gave it, such as "Reset", never translated; <see langword="null"/> when it has none and shows its
/// model's name. Never changes <see cref="PartData.NameKey"/>, which every copy of the model shares. Set by <see cref="Build.Rename"/>.
/// </param>
public sealed record PlacedPart(
    int Id, string PartId, string? Grade, WorkbenchPoint Position, IReadOnlyList<PlantedPin> PlantedPins, int? Socket = null,
    Orientation Orientation = Orientation.None, string? Name = null)
{
    /// <summary>Whether a socket holds it, apart from the circuit.</summary>
    public bool IsInSocket => Socket is not null;
}

/// <summary>
/// A wire placed in a build, or a cable (ADR-0012; a wire is a cable of one conductor): a path of points from one end to the
/// other, each end a row of plugs, one per conductor, plugged into holes or onto pins. Conductor <c>i</c> joins plug
/// <c>i</c> of one end to plug <c>i</c> of the other. It is a part, taken from the inventory like the others.
/// </summary>
/// <param name="Id">Its id in the build, chosen by the view.</param>
/// <param name="PartId">The id of the part it is, such as a jumper wire.</param>
/// <param name="Grade">The id of its grade, or <see langword="null"/> for a part without grades.</param>
/// <param name="From">Where one end plugs in.</param>
/// <param name="To">Where the other end plugs in.</param>
/// <param name="Bends">The points it passes through between its ends, on the workbench, shared by all its conductors.</param>
public sealed record PlacedWire(int Id, string PartId, string? Grade, WireEnd From, WireEnd To, IReadOnlyList<WorkbenchPoint> Bends)
{
    /// <summary>How many conductors it has: the plugs of each end.</summary>
    public int Conductors => From.Plugs.Count;
}
