using System.Collections.Immutable;
using RetroComputer.Game.Logic;
using RetroComputer.Simulation;

namespace RetroComputer.Game;

// The journal of a build: while one is open, the build's mutators note each elementary change with what was there
// before and what is there after. Closed with something in it, it becomes an undo step, which plays its changes
// backward (undo) or forward (redo) on the build. A new kind of change is one more JournalEntry, noted by the mutator
// that makes it; the step, the stacks and the logic loop need nothing else.
public sealed partial class Build
{
    private List<JournalEntry>? _journal;

    /// <summary>Whether a journal is open, noting the changes made to the build.</summary>
    internal bool IsJournalOpen => _journal is not null;

    /// <summary>Opens a journal: from now on, each change to the build is noted, until <see cref="CloseJournal"/>.</summary>
    internal void OpenJournal()
    {
        if (_journal is not null)
            throw new InvalidOperationException("A journal is already open.");
        _journal = [];
    }

    /// <summary>Closes the journal open: what it noted becomes an undo step, described so.</summary>
    /// <param name="description">What the step is, for the view to say.</param>
    /// <returns>The step; <see langword="null"/> when nothing changed.</returns>
    internal UndoStep? CloseJournal(UndoStepDescription description)
    {
        var entries = _journal ?? throw new InvalidOperationException("No journal is open.");
        _journal = null;
        return entries.Count == 0 ? null : new UndoStep(entries, description);
    }

    private void Note(JournalEntry entry) => _journal?.Add(entry);

    // ---- Burning out: a change to the build the journal never notes. ----

    /// <summary>The numbers of the elements that burnt out, by part id; a part with none has no entry.</summary>
    private readonly Dictionary<int, ImmutableSortedSet<int>> _burnt = [];

    /// <summary>Whether a part placed has burnt out: one of its elements did, whatever still works in it.</summary>
    public bool IsBurnt(int partId) => _burnt.ContainsKey(partId);

    /// <summary>The numbers of a part's elements that burnt out (<see cref="RetroComputer.Modding.PartData.ElementCount"/>), in order; empty for an intact part.</summary>
    /// <remarks>A part burnt out as a whole (a chip from heat, a supply from a short circuit) has <see cref="WholeBurnElement"/> among them, which is no element of its data.</remarks>
    public IReadOnlyList<int> BurntElements(int partId) => _burnt.GetValueOrDefault(partId, []);

    /// <summary>
    /// What a part burnt out as a whole, with no element in particular (a chip from heat, <see cref="RetroComputer.Simulation.ChipHeat"/>, or a supply from a short circuit), is kept as among <see cref="BurntElements"/>: no element
    /// has this number, so it follows every rule of a burnt part (lost at removal, never repaired by an undo, saved with the
    /// workbench) with no rule of its own.
    /// </summary>
    public const int WholeBurnElement = int.MaxValue;

    /// <summary>Whether a part burnt out as a whole (a chip from heat, a supply from a short circuit).</summary>
    public bool IsWholeBurnt(int partId) => _burnt.TryGetValue(partId, out var burnt) && burnt.Contains(WholeBurnElement);

    /// <summary>
    /// Burns an element of a part out. Outside the journal: it is no undo step, and no undo repairs it, since a step never plays the
    /// burnt state of a part that stays on the build.
    /// </summary>
    internal void Burn(int partId, int element)
    {
        if (!_parts.ContainsKey(partId))
            throw new ArgumentException($"No part has the id {partId}.", nameof(partId));
        _burnt[partId] = _burnt.GetValueOrDefault(partId, []).Add(element);
    }

    // ---- Damage from heat: a change to the build the journal never notes either. ----

    /// <summary>The step of damage a chip reached from heat (1 to <see cref="RetroComputer.Simulation.ChipDamage.Steps"/>), by part id; a healthy part has no entry.</summary>
    private readonly Dictionary<int, int> _damage = [];

    /// <summary>The step of damage a chip placed reached from heat: 0 for a healthy part, up to <see cref="RetroComputer.Simulation.ChipDamage.Steps"/>.</summary>
    public int DamageStep(int partId) => _damage.GetValueOrDefault(partId);

    /// <summary>Whether a chip placed is damaged: some of the levels its outputs take come out inverted. It stays so for good.</summary>
    public bool IsDamaged(int partId) => _damage.ContainsKey(partId);

    /// <summary>
    /// Takes a chip up to a step of damage if that is above the one it has. Outside the journal: it is no undo step, and no undo
    /// repairs it; it goes with the chip into the programmer and back, and is lost with it when it leaves the build.
    /// </summary>
    internal void Damage(int partId, int step)
    {
        if (!_parts.ContainsKey(partId))
            throw new ArgumentException($"No part has the id {partId}.", nameof(partId));
        if (step > DamageStep(partId))
            _damage[partId] = step;
    }

    // ---- Changes as they are played, never noted. ----

    private void PutPart(PlacedPart part)
    {
        _parts.Add(part.Id, part);
        foreach (var pin in part.PlantedPins)
            _occupants.Add((pin.HolderId, pin.Hole), part.Id);
    }

    private void TakePart(int id)
    {
        var part = _parts[id];
        _parts.Remove(id);
        foreach (var pin in part.PlantedPins)
            _occupants.Remove((pin.HolderId, pin.Hole));
        List<(int, string)>? controls = null;
        foreach (var key in _controls.Keys)
        {
            if (key.PartId == id)
                (controls ??= []).Add(key);
        }
        if (controls is not null)
        {
            foreach (var key in controls)
                _controls.Remove(key);
        }
        _contents.Remove(id);
        _sources.Remove(id);
        _burnt.Remove(id);
        _damage.Remove(id);
    }

    private void PutWire(PlacedWire wire)
    {
        _wires.Add(wire.Id, wire);
        foreach (var plug in wire.From.Plugs.Concat(wire.To.Plugs))
        {
            if (plug.Hole is not null)
                _occupants.Add((plug.PartId, plug.Hole), wire.Id);
        }
    }

    private void TakeWire(int id)
    {
        var wire = _wires[id];
        _wires.Remove(id);
        foreach (var plug in wire.From.Plugs.Concat(wire.To.Plugs))
        {
            if (plug.Hole is not null)
                _occupants.Remove((plug.PartId, plug.Hole));
        }
    }

    /// <summary>Puts another shape of a wire in place of the one it has, the holes of its plugs with it.</summary>
    private void PutShape(PlacedWire wire)
    {
        TakeWire(wire.Id);
        PutWire(wire);
    }

    private void PutAt(PlacedPart moved)
    {
        var part = _parts[moved.Id];
        foreach (var pin in part.PlantedPins)
            _occupants.Remove((pin.HolderId, pin.Hole));
        // A step never sets a name back on a part that stays: the Name is the player's, whatever the step found.
        _parts[moved.Id] = moved with { Name = part.Name };
        foreach (var pin in moved.PlantedPins)
            _occupants.Add((pin.HolderId, pin.Hole), moved.Id);
    }

    private void PutContent(int partId, byte[]? bytes)
    {
        if (bytes is null)
            _contents.Remove(partId);
        else
            _contents[partId] = bytes;
    }

    private void PutSource(int partId, ChipSource? source)
    {
        if (source is null)
            _sources.Remove(partId);
        else
            _sources[partId] = source;
    }

    /// <summary>What goes with a part when it leaves the build: where its controls are set, its bytes, its source and its Name.</summary>
    private PartBelongings BelongingsOf(int partId)
    {
        List<KeyValuePair<string, int>>? controls = null;
        foreach (var ((id, control), value) in _controls)
        {
            if (id == partId)
                (controls ??= []).Add(new(control, value));
        }
        return new PartBelongings(
            controls ?? [], _contents.GetValueOrDefault(partId), _sources.GetValueOrDefault(partId), _burnt.GetValueOrDefault(partId, []),
            _parts[partId].Name, DamageStep(partId));
    }

    private void Restore(int partId, PartBelongings belongings)
    {
        foreach (var (control, value) in belongings.Controls)
            _controls[(partId, control)] = value;
        PutContent(partId, belongings.Content);
        PutSource(partId, belongings.Source);
    }

    /// <summary>What goes with a part when it leaves the build, kept by reference: bytes are never changed in place.</summary>
    private sealed record PartBelongings(
        IReadOnlyList<KeyValuePair<string, int>> Controls, byte[]? Content, ChipSource? Source, ImmutableSortedSet<int> BurntElements, string? Name = null, int Damage = 0)
    {
        public static PartBelongings None { get; } = new([], null, null, []);

        /// <summary>Whether the part was burnt out.</summary>
        public bool Burnt => !BurntElements.IsEmpty;

        /// <summary>Whether the part was lost to the player when it left: burnt out, or a chip damaged.</summary>
        public bool Lost => Burnt || Damage > 0;
    }

    // ---- The entries. ----

    /// <summary>One elementary change to a build, with what was there before and what is there after.</summary>
    internal abstract class JournalEntry
    {
        /// <summary>Takes the change back.</summary>
        public abstract void Backward(Build build);

        /// <summary>Makes the change again.</summary>
        public abstract void Forward(Build build);

        /// <summary>
        /// The copy that comes onto the build, from the inventory, when the change is played this way; none when no
        /// copy comes on.
        /// </summary>
        public virtual PartAtGrade? CopyTaken(bool forward) => null;

        /// <summary>
        /// The copy that leaves the build, back to the inventory, when the change is played this way, on the build as it
        /// stands; none when no copy leaves, or when the part that leaves is burnt out: it is lost. Without a build, the
        /// copy that would leave if the part were intact.
        /// </summary>
        public virtual PartAtGrade? CopyReturned(bool forward, Build? build = null) => null;
    }

    /// <summary>
    /// A part put on the build, or taken off it. Off the build, it keeps where its controls were set, its bytes and its
    /// source, as they were when it left: they come back with it, and are taken again whenever it leaves again. Whether it
    /// was burnt out comes back only for a part the step took off (an undo of a removal): burning out is never repaired.
    /// A part the step put on, taken off again by an undo, is lost if burnt, and a redo puts back a fresh, intact one.
    /// </summary>
    private sealed class PartPresence(PlacedPart part, bool added, PartBelongings belongings) : JournalEntry
    {
        private PartBelongings _belongings = belongings;

        public override void Backward(Build build)
        {
            if (added) Take(build);
            else Put(build);
        }

        public override void Forward(Build build)
        {
            if (added) Put(build);
            else Take(build);
        }

        // Removing a burnt or damaged part returned no copy, so undoing that removal takes none: the part comes back burnt.
        public override PartAtGrade? CopyTaken(bool forward) =>
            forward == added && (added || !_belongings.Lost) ? new PartAtGrade(part.PartId, part.Grade) : null;

        public override PartAtGrade? CopyReturned(bool forward, Build? build = null) =>
            forward != added && !((build?.IsBurnt(part.Id) ?? false) || (build?.IsDamaged(part.Id) ?? false)) ? new PartAtGrade(part.PartId, part.Grade) : null;

        private void Put(Build build)
        {
            // Its Name goes and comes with it, as it was when it left: a part placed from the inventory again has none.
            build.PutPart(part with { Name = _belongings.Name });
            build.Restore(part.Id, _belongings);
            if (!added && _belongings.Burnt)
                build._burnt[part.Id] = _belongings.BurntElements;
            if (!added && _belongings.Damage > 0)
                build._damage[part.Id] = _belongings.Damage;
        }

        private void Take(Build build)
        {
            _belongings = build.BelongingsOf(part.Id);
            build.TakePart(part.Id);
        }
    }

    /// <summary>A wire drawn on the build, or taken off it, with its ends and its Bends.</summary>
    private sealed class WirePresence(PlacedWire wire, bool added) : JournalEntry
    {
        public override void Backward(Build build)
        {
            if (added) build.TakeWire(wire.Id);
            else build.PutWire(wire);
        }

        public override void Forward(Build build)
        {
            if (added) build.PutWire(wire);
            else build.TakeWire(wire.Id);
        }

        public override PartAtGrade? CopyTaken(bool forward) => forward == added ? new PartAtGrade(wire.PartId, wire.Grade) : null;

        public override PartAtGrade? CopyReturned(bool forward, Build? build = null) => forward != added ? new PartAtGrade(wire.PartId, wire.Grade) : null;
    }

    /// <summary>A part put somewhere else: other holes, a socket, another Orientation.</summary>
    private sealed class PartMoved(PlacedPart before, PlacedPart after) : JournalEntry
    {
        public override void Backward(Build build) => build.PutAt(before);

        public override void Forward(Build build) => build.PutAt(after);
    }

    /// <summary>A wire given other Bends, its ends turned with the part that carries them, or one end moved.</summary>
    private sealed class WireBent(PlacedWire before, PlacedWire after) : JournalEntry
    {
        public override void Backward(Build build) => build.PutShape(before);

        public override void Forward(Build build) => build.PutShape(after);
    }

    /// <summary>A chip given other bytes, both arrays kept by reference.</summary>
    private sealed class ContentSet(int partId, byte[]? before, byte[] after) : JournalEntry
    {
        public override void Backward(Build build) => build.PutContent(partId, before);

        public override void Forward(Build build) => build.PutContent(partId, after);
    }

    /// <summary>A chip given another source, or its source taken away.</summary>
    private sealed class SourceSet(int partId, ChipSource? before, ChipSource? after) : JournalEntry
    {
        public override void Backward(Build build) => build.PutSource(partId, before);

        public override void Forward(Build build) => build.PutSource(partId, after);
    }

    // What each mutator notes.

    private void NotePartAdded(PlacedPart part) => Note(new PartPresence(part, added: true, PartBelongings.None));

    private void NotePartRemoved(PlacedPart part)
    {
        if (_journal is not null)
            Note(new PartPresence(part, added: false, BelongingsOf(part.Id)));
    }

    private void NoteWireAdded(PlacedWire wire) => Note(new WirePresence(wire, added: true));

    private void NoteWireRemoved(PlacedWire wire) => Note(new WirePresence(wire, added: false));

    private void NoteMoved(PlacedPart before, PlacedPart after) => Note(new PartMoved(before, after));

    private void NoteBent(PlacedWire before, PlacedWire after) => Note(new WireBent(before, after));

    private void NoteContent(int partId, byte[]? before, byte[] after) => Note(new ContentSet(partId, before, after));

    private void NoteSource(int partId, ChipSource? before, ChipSource? after) => Note(new SourceSet(partId, before, after));
}

/// <summary>
/// One change the player made to a build, which an undo takes back and a redo makes again: the journal of one command,
/// closed with something in it. It holds what each elementary change was before and after, never an inverse command
/// nor a copy of the build, and plays them on the build as it stands: a part that stays in place keeps where its
/// controls are set.
/// </summary>
public sealed class UndoStep
{
    private readonly IReadOnlyList<Build.JournalEntry> _entries;

    internal UndoStep(IReadOnlyList<Build.JournalEntry> entries, UndoStepDescription description)
    {
        _entries = entries;
        Description = description;
    }

    /// <summary>What the step is, as a message key and typed arguments, for the view to say.</summary>
    public UndoStepDescription Description { get; }

    /// <summary>Whether playing it moves copies between the build and the inventory.</summary>
    internal bool MovesCopies
    {
        get
        {
            foreach (var entry in _entries)
            {
                if (entry.CopyTaken(forward: true) is not null || entry.CopyReturned(forward: true) is not null)
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    /// The first copy the step needs from the inventory, played this way, that the inventory does not hold; none when it
    /// holds every one.
    /// </summary>
    internal PartAtGrade? MissingCopy(bool forward, Inventory inventory)
    {
        Dictionary<PartAtGrade, int>? needed = null;
        foreach (var entry in _entries)
        {
            if (entry.CopyTaken(forward) is not { } copy) continue;
            needed ??= [];
            var count = needed[copy] = needed.GetValueOrDefault(copy) + 1;
            if (inventory.Count(copy.PartId, copy.Grade) < count)
                return copy;
        }
        return null;
    }

    /// <summary>
    /// Plays the step on the build, backward for an undo or forward for a redo, moving copies between the build and the
    /// inventory as the change did. The caller checks first that the inventory holds the copies it takes
    /// (<see cref="MissingCopy"/>).
    /// </summary>
    internal void Play(bool forward, Build build, Inventory inventory)
    {
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[forward ? i : _entries.Count - 1 - i];
            if (entry.CopyTaken(forward) is { } taken && !inventory.TryTake(taken.PartId, taken.Grade))
                throw new InvalidOperationException($"No copy of {taken.PartId} left in the inventory to play the step.");
            var returned = entry.CopyReturned(forward, build);
            if (forward) entry.Forward(build);
            else entry.Backward(build);
            if (returned is { } returnedCopy)
                inventory.Add(returnedCopy.PartId, returnedCopy.Grade);
        }
    }
}
