using System.Collections.Immutable;
using RetroComputer.Game.Drawers;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Logic;

/// <summary>
/// What the view asks of the logic thread, on the commands channel. Applied between two slices of
/// simulation; the logic thread alone decides, and a refusal comes back as a <see cref="Rejected"/>
/// event. Ids of parts and wires are chosen by the view.
/// </summary>
/// <param name="Id">The command's number, chosen by the view, increasing; the snapshot's <see cref="Snapshot.LastCommandId"/> says how far commands were applied.</param>
public abstract record Command(long Id);

/// <summary>
/// Starts a new career, in place of the one played if any, which is switched off and dropped. Until the first,
/// every other command is refused.
/// </summary>
public sealed record NewCareer(long Id) : Command(Id);

/// <summary>
/// Opens a saved career, in place of the one played if any, which is saved, switched off and dropped. It comes
/// back with every workbench switched off; a <see cref="CareerOpened"/> event says so. A career the game cannot
/// open is refused, and the one played stays.
/// </summary>
/// <param name="CareerId">The saved career's id, the name of its folder.</param>
public sealed record OpenCareer(long Id, string CareerId) : Command(Id);

/// <summary>Where the panels of the career's drawers sit now, as the view arranged them, to save with the career.</summary>
/// <param name="Layout">The layout.</param>
public sealed record SetDrawerLayout(long Id, DrawerLayout Layout) : Command(Id);

/// <summary>What the career's Instruction panel shows now, and the techs it marks as new, to save with the career.</summary>
/// <param name="State">What it shows.</param>
public sealed record SetInstructionPanel(long Id, InstructionPanelState State) : Command(Id);

/// <summary>What the career's Opcode sheet shows now, to save with the career.</summary>
/// <param name="State">What it shows.</param>
public sealed record SetOpcodeSheetPanel(long Id, OpcodeSheetPanelState State) : Command(Id);

/// <summary>Places a part, taking one copy of it from the inventory.</summary>
/// <param name="PlacedId">Its id in the build, not yet taken by a part or a wire.</param>
/// <param name="PartId">The id of the part: <c>core.w65c02s</c>.</param>
/// <param name="Grade">Its grade's id; <see langword="null"/> for a part without grades.</param>
/// <param name="Position">Where it lies on the workbench.</param>
/// <param name="PlantedPins">Its pins planted in free holes of parts of the build; none for a part reached by wires only.</param>
/// <param name="Orientation">Which way it is turned around its position; a part with two leads takes none.</param>
public sealed record PlacePart(
    long Id, int PlacedId, string PartId, string? Grade, WorkbenchPoint Position, IReadOnlyList<PlantedPin>? PlantedPins = null,
    Orientation Orientation = Orientation.None)
    : Command(Id);

/// <summary>
/// Moves a part placed on the workbench somewhere else, applied whole or refused with nothing changed. Its pins are
/// planted anew, all or none, under the rules of <see cref="PlacePart"/>, the holes the part itself takes counting as free.
/// It keeps its id, grade, controls and content, and its wires keep their ends: a wire whose two ends move goes with it,
/// its bends shifted. A part with holes or a socket carries what it holds; a part with two leads held by it and by
/// another part stretches within its reach, any other part held so refuses the move. A chip in the programmer's socket
/// comes out of it. A part turned to another Orientation that has holes or a socket is refused while anything is in them.
/// </summary>
/// <param name="PlacedId">Its id in the build.</param>
/// <param name="Position">Where it lies on the workbench now.</param>
/// <param name="PlantedPins">Its pins planted in holes of other parts of the build; none for a part lying loose.</param>
/// <param name="Orientation">Which way it is turned now; a part with two leads takes none.</param>
public sealed record MovePart(
    long Id, int PlacedId, WorkbenchPoint Position, IReadOnlyList<PlantedPin>? PlantedPins = null, Orientation Orientation = Orientation.None)
    : Command(Id);

/// <summary>Removes a part on which nothing hangs, putting it back in the inventory.</summary>
/// <param name="PlacedId">Its id in the build.</param>
public sealed record RemovePart(long Id, int PlacedId) : Command(Id);

/// <summary>
/// Draws a wire or a cable (a wire of several conductors, ADR-0012), taking one copy of it from the inventory. Each end is a
/// <see cref="WireEnd"/>: as many plugs as the part has conductors (one for a wire, which a <see cref="CircuitPoint"/> stands
/// for), in a straight row at the pin pitch on one holder, with an Orientation. A refusal changes nothing.
/// </summary>
/// <param name="PlacedId">Its id in the build, not yet taken by a part or a wire.</param>
/// <param name="PartId">The id of the part it is, such as a jumper wire.</param>
/// <param name="Grade">Its grade's id; <see langword="null"/> for a part without grades.</param>
/// <param name="From">Where one end plugs in: free holes of one part, or pins of one part.</param>
/// <param name="To">Where the other end plugs in.</param>
/// <param name="Bends">The points it passes through between its ends, shared by all its conductors; none by default.</param>
public sealed record AddWire(
    long Id, int PlacedId, string PartId, string? Grade, WireEnd From, WireEnd To, IReadOnlyList<WorkbenchPoint>? Bends = null)
    : Command(Id);

/// <summary>
/// Gives a wire the Bends the player made it pass through, all of them, in order from its first end to its other end;
/// it keeps its id, its grade and its ends. A change to the build, as the path of a wire will set its inductance.
/// </summary>
/// <param name="PlacedId">The wire's id in the build.</param>
/// <param name="Bends">Its Bends, on the workbench.</param>
public sealed record BendWire(long Id, int PlacedId, IReadOnlyList<WorkbenchPoint> Bends) : Command(Id);

/// <summary>Which of the two ends of a wire or cable, as <see cref="PlacedWire"/> names them.</summary>
public enum WireEndSide
{
    /// <summary>The end at <see cref="PlacedWire.From"/>.</summary>
    From,

    /// <summary>The end at <see cref="PlacedWire.To"/>.</summary>
    To,
}

/// <summary>
/// Moves one end of a placed wire, or cable, applied whole or refused with nothing changed, under the rules of
/// <see cref="AddWire"/>, the holes of the end moved counting as free. It keeps its id, grade, Bends and other end.
/// </summary>
/// <param name="PlacedId">The wire's id in the build.</param>
/// <param name="Side">Which end moves.</param>
/// <param name="End">Where it plugs in now.</param>
public sealed record MoveWireEnd(long Id, int PlacedId, WireEndSide Side, WireEnd End) : Command(Id);

/// <summary>Removes a wire, putting it back in the inventory.</summary>
/// <param name="PlacedId">Its id in the build.</param>
public sealed record RemoveWire(long Id, int PlacedId) : Command(Id);

/// <summary>
/// Plants the two ends of one of a part's probes (<see cref="RetroComputer.Modding.PartData.Probes"/>), or takes them out:
/// what is given is where each end is from now on. Holes only, free but for the probe's own; an end with none is unplugged.
/// Applied whole or refused with nothing changed. It is a change to the build: an undo takes it back.
/// </summary>
/// <param name="PlacedId">The part's id in the build.</param>
/// <param name="Probe">The probe's index, in the order the part's data declares them.</param>
/// <param name="Tip">The hole of its tip; <see langword="null"/> to leave it unplugged.</param>
/// <param name="Ground">The hole of its ground; <see langword="null"/> to leave it unplugged.</param>
public sealed record PlaceProbe(long Id, int PlacedId, int Probe, CircuitPoint? Tip, CircuitPoint? Ground) : Command(Id);

/// <summary>Switches the workbench's power on or off.</summary>
/// <param name="On">On or off.</param>
/// <param name="ReplaySameSeed">Switching on, take the seed of the last power-on again, to replay the same run; otherwise a new one.</param>
public sealed record SetPower(long Id, bool On, bool ReplaySameSeed = false) : Command(Id);

/// <summary>Sets a control of a part, such as an instrument's selector.</summary>
/// <param name="PlacedId">The part's id in the build.</param>
/// <param name="ControlId">The control's id, as the part's data declares it.</param>
/// <param name="Value">For a selector, the index of its position; for a switch or a push-button, 1 for on and 0 for off.</param>
public sealed record SetControl(long Id, int PlacedId, string ControlId, int Value) : Command(Id);

/// <summary>
/// Gives a placed part a <b>Name</b>, or takes it away. The logic thread trims it and keeps at most
/// <see cref="PartNames.MaxLength"/> characters; an empty one gives the part its model's name back. Like <see cref="SetControl"/>,
/// it is no undo step and not changing the build: the circuit is not compiled again and the trial runs on, the power on or off.
/// A wire or a cable, and a part no mod gives any more (a Ghost part), cannot be renamed.
/// </summary>
/// <param name="PlacedId">The part's id in the build.</param>
/// <param name="Name">What the player typed, raw.</param>
public sealed record RenamePart(long Id, int PlacedId, string Name) : Command(Id);

/// <summary>
/// The player asks for a hint on a tech: what the judges of its validations saw comes back as a <see cref="HintGiven"/>
/// event. Free, and it changes nothing; a tech the game does not know is refused.
/// </summary>
/// <param name="TechId">The tech's id: <c>core.hard-wired-nop</c>.</param>
public sealed record AskHint(long Id, string TechId) : Command(Id);

/// <summary>
/// Buys from the Shop: copies of a part at a grade, into the inventory, their price taken from the money even into debt;
/// or a better grade of equipment, once, out of a positive balance, which the career keeps. A part no unlocked tech
/// makes available is refused.
/// </summary>
/// <param name="PartId">The part's id: <c>core.wire</c>.</param>
/// <param name="Grade">The grade's id; <see langword="null"/> for a part without grades.</param>
/// <param name="Quantity">How many copies, 1 to <see cref="Shop.MaxQuantity"/>; 1 for a grade of equipment.</param>
public sealed record Buy(long Id, string PartId, string? Grade, int Quantity) : Command(Id);

/// <summary>
/// Buys in one go what the main build still lacks of a tech's parts to place: for each, its count less the copies on the
/// main build and those in the inventory at any grade, at the lowest grade on sale, their price taken from the money even
/// into debt. All or nothing: if the Shop refuses one purchase, nothing is bought and the refusal says why. Wires are
/// never among the parts to place. A tech the game does not know, or that is still locked, is refused.
/// </summary>
/// <param name="TechId">The tech's id: <c>core.hard-wired-nop</c>.</param>
public sealed record BuyMissingParts(long Id, string TechId) : Command(Id);

/// <summary>
/// Writes bytes into the Editor's image from a chip address, as the player types them in hex or takes an edit back. Bytes
/// that do not all lie inside the image are refused, and none is written.
/// </summary>
/// <param name="Offset">The chip address of the first byte, from <c>$0000</c>.</param>
/// <param name="Bytes">The bytes, in address order.</param>
public sealed record WriteEditorBytes(long Id, int Offset, ImmutableArray<byte> Bytes) : Command(Id);

/// <summary>Fills the whole of the Editor's image with one byte.</summary>
/// <param name="Value">The byte: <c>$EA</c>, a NOP.</param>
public sealed record FillEditorImage(long Id, byte Value) : Command(Id);

/// <summary>
/// Gives the Editor its assembly source as the player typed it, saved with the career. A source that changes no longer
/// matches the image until it is assembled again.
/// </summary>
/// <param name="Source">The whole source.</param>
public sealed record SetEditorSource(long Id, string Source) : Command(Id);

/// <summary>
/// "Assemble": assembles the Editor's source with the assembler of the processor placed on the main build, and puts the
/// image it gives in place of the Editor's, source and image matching again; or answers with the errors, keeping the image.
/// Either way a <see cref="SourceAssembled"/> event answers. Refused when no part placed on the main build has an
/// assembler.
/// </summary>
public sealed record AssembleEditorSource(long Id) : Command(Id);

/// <summary>
/// Moves a programmable chip from the build into the programmer's socket, apart from the circuit: it keeps its bytes, and
/// it is a change to the build. Refused for a chip with no non-volatile memory, one that does not fit the socket, one on
/// which a wire hangs, and a socket that already holds a chip.
/// </summary>
/// <param name="ChipId">The chip's id in the build.</param>
/// <param name="ProgrammerId">The programmer's id in the build.</param>
public sealed record MoveChipToProgrammer(long Id, int ChipId, int ProgrammerId) : Command(Id);

/// <summary>
/// Puts a programmable chip, taken from the inventory, straight into the programmer's socket, apart from the circuit: a new
/// part of the build with erased bytes, one change to the build, one undo step. It is refused for a part with no
/// non-volatile memory, one that does not fit the socket and a socket that already holds a chip, as
/// <see cref="MoveChipToProgrammer"/> is, and for a part the inventory does not hold.
/// </summary>
/// <param name="PlacedId">The chip's id in the build, not yet taken by a part or a wire.</param>
/// <param name="PartId">The id of the chip's part: <c>core.at28c256</c>.</param>
/// <param name="Grade">Its grade's id; <see langword="null"/> for a part without grades.</param>
/// <param name="ProgrammerId">The programmer's id in the build.</param>
public sealed record PlaceChipInProgrammer(long Id, int PlacedId, string PartId, string? Grade, int ProgrammerId) : Command(Id);

/// <summary>
/// "Read chip → Editor": copies the bytes of the chip in the programmer's socket into the Editor's image, from chip
/// address <c>$0000</c>, and the source it was written with, if any, into the Editor's source. Refused when the socket
/// is empty.
/// </summary>
/// <param name="ProgrammerId">The programmer's id in the build.</param>
public sealed record ReadChipToEditor(long Id, int ProgrammerId) : Command(Id);

/// <summary>
/// "Write from Editor": writes the Editor's image, from chip address <c>$0000</c>, into the chip in the programmer's socket,
/// as many bytes as it holds, and keeps the Editor's source with the chip. Refused when the socket is empty.
/// </summary>
/// <param name="ProgrammerId">The programmer's id in the build.</param>
public sealed record WriteChipFromEditor(long Id, int ProgrammerId) : Command(Id);

/// <summary>
/// Takes back the last change to the build of the workbench on screen, which can then be redone: the build as it was
/// before it, copies moving between the build and the inventory as that change did, and nothing else of the career.
/// Breaks the trial and recompiles, like any change to the build. With nothing to undo it does nothing, and says nothing.
/// When the step needs a copy the inventory no longer holds, nothing changes and the loop tells <see cref="CopyNeeded"/>.
/// </summary>
/// <param name="Id">The command's number.</param>
/// <param name="BuyMissing">
/// Answers <see cref="CopyNeeded"/>: checks everything again, and buys the copies the step lacks, at their grade and the
/// current price, and plays the step, together or not at all (a refused purchase is <see cref="Rejected"/>).
/// </param>
public sealed record Undo(long Id, bool BuyMissing = false) : Command(Id);

/// <summary>
/// Makes again the last change to the build of the workbench on screen that an undo took back. A new change to the build
/// leaves nothing to redo. With nothing to redo it does nothing, and says nothing. As for <see cref="Undo"/>, a copy the
/// inventory lacks is told by <see cref="CopyNeeded"/>.
/// </summary>
/// <param name="Id">The command's number.</param>
/// <param name="BuyMissing">As for <see cref="Undo"/>: buys the copies the step lacks and plays it, or does neither.</param>
public sealed record Redo(long Id, bool BuyMissing = false) : Command(Id);
