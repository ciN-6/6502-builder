namespace RetroComputer.Game.Logic;

/// <summary>The message keys of the reasons a command is refused, with their arguments; texts in <c>core/lang</c>.</summary>
public static class RejectionKeys
{
    /// <summary>The id is already taken by a part or a wire: <c>{id}</c>.</summary>
    public const string IdTaken = "core.rejected.id-taken";

    /// <summary>No part has this id: <c>{part}</c>, raw.</summary>
    public const string UnknownPart = "core.rejected.unknown-part";

    /// <summary>The part has no such grade: <c>{part}</c> (name key), <c>{grade}</c>, raw.</summary>
    public const string UnknownGrade = "core.rejected.unknown-grade";

    /// <summary>The part has grades, and none was given: <c>{part}</c> (name key).</summary>
    public const string GradeNeeded = "core.rejected.grade-needed";

    /// <summary>No copy of the part is left in the inventory at the grade asked for: <c>{part}</c> (name key).</summary>
    public const string NotInInventory = "core.rejected.not-in-inventory";

    /// <summary>Something is already plugged into the hole: <c>{hole}</c>, raw.</summary>
    public const string HoleOccupied = "core.rejected.hole-occupied";

    /// <summary>The part has no such hole: <c>{hole}</c>, raw.</summary>
    public const string NoSuchHole = "core.rejected.no-such-hole";

    /// <summary>The part has no such pin: <c>{pin}</c>.</summary>
    public const string NoSuchPin = "core.rejected.no-such-pin";

    /// <summary>A pin is planted twice: <c>{pin}</c>.</summary>
    public const string PinPlantedTwice = "core.rejected.pin-planted-twice";

    /// <summary>
    /// The id was given before to a part or a wire on this workbench this session, which an undo may give back: <c>{id}</c>.
    /// </summary>
    public const string IdUsed = "core.rejected.id-used";

    /// <summary>No part of the build has this id: <c>{id}</c>.</summary>
    public const string NoSuchPart = "core.rejected.no-such-part";

    /// <summary>No wire of the build has this id: <c>{id}</c>.</summary>
    public const string NoSuchWire = "core.rejected.no-such-wire";

    /// <summary>Parts or wires still hang on the part: <c>{part}</c> (name key).</summary>
    public const string PartNotFree = "core.rejected.part-not-free";

    /// <summary>Both ends of a wire are at the same place.</summary>
    public const string WireEndsTogether = "core.rejected.wire-ends-together";

    /// <summary>The ends of a cable do not have as many plugs as it has conductors: <c>{part}</c> (name key), <c>{conductors}</c>.</summary>
    public const string CableWrongPlugCount = "core.rejected.cable-wrong-plug-count";

    /// <summary>An end of a cable has plugs in holes and plugs on pins.</summary>
    public const string CableEndMixed = "core.rejected.cable-end-mixed";

    /// <summary>An end of a cable has plugs on two parts.</summary>
    public const string CableEndStraddles = "core.rejected.cable-end-straddles";

    /// <summary>An end of a cable is not a straight row one pin pitch apart, from plug 1 along its Orientation.</summary>
    public const string CableEndNotARow = "core.rejected.cable-end-not-a-row";

    /// <summary>The leads of a part with two leads are planted further apart than they reach: <c>{part}</c> (name key), <c>{span}</c>, in holes.</summary>
    public const string LeadsTooFar = "core.rejected.leads-too-far";

    /// <summary>A part held both by the part moved and by another part cannot follow the move: <c>{part}</c> (name key).</summary>
    public const string PartStraddles = "core.rejected.part-straddles";

    /// <summary>"Replay the same seed" before any power-on.</summary>
    public const string NoSeedToReplay = "core.rejected.no-seed-to-replay";

    /// <summary>The part has no such control: <c>{control}</c>, raw.</summary>
    public const string NoSuchControl = "core.rejected.no-such-control";

    /// <summary>The control has no such value: <c>{value}</c>.</summary>
    public const string NoSuchControlValue = "core.rejected.no-such-control-value";

    /// <summary>A command came before any career was started.</summary>
    public const string NoCareer = "core.rejected.no-career";

    /// <summary>No career is saved under this id: <c>{career}</c>, raw.</summary>
    public const string NoSuchCareer = "core.rejected.no-such-career";

    /// <summary>A saved file was written by a newer version of the game; it is left untouched: <c>{file}</c>, raw.</summary>
    public const string SaveNewer = "core.rejected.save-newer";

    /// <summary>A saved file cannot be read; it is left untouched: <c>{file}</c>, raw.</summary>
    public const string SaveUnreadable = "core.rejected.save-unreadable";

    /// <summary>A saved build holds a part no mod loaded provides: <c>{part}</c>, raw.</summary>
    public const string SaveUnknownPart = "core.rejected.save-unknown-part";

    /// <summary>A saved build holds a part whose shape or grades a mod has changed since: <c>{part}</c> (name key).</summary>
    public const string SaveChangedPart = "core.rejected.save-changed-part";

    /// <summary>A hint was asked on a tech no mod loaded provides: <c>{tech}</c>, raw.</summary>
    public const string NoSuchTech = "core.rejected.no-such-tech";

    /// <summary>No unlocked tech makes the part available in the Shop: <c>{part}</c> (name key).</summary>
    public const string PartNotAvailable = "core.rejected.part-not-available";

    /// <summary>No unlocked tech makes this grade of the part available in the Shop: <c>{part}</c> (name key), <c>{grade}</c>, raw.</summary>
    public const string GradeNotAvailable = "core.rejected.grade-not-available";

    /// <summary>A purchase is for 1 to <c>{max}</c> copies; a better grade of equipment, for exactly one.</summary>
    public const string QuantityOutOfRange = "core.rejected.quantity-out-of-range";

    /// <summary>A better grade of equipment is bought only out of a positive balance: <c>{part}</c> (name key).</summary>
    public const string MoneyNotPositive = "core.rejected.money-not-positive";

    /// <summary>
    /// Bytes written into the Editor's image do not all lie inside it: <c>{offset}</c>, the chip address of the first,
    /// <c>{count}</c>, how many.
    /// </summary>
    public const string OutsideEditorImage = "core.rejected.outside-editor-image";

    /// <summary>The part has no socket to hold a chip: <c>{part}</c> (name key).</summary>
    public const string NoSocket = "core.rejected.no-socket";

    /// <summary>The programmer's socket holds no chip.</summary>
    public const string SocketEmpty = "core.rejected.socket-empty";

    /// <summary>The programmer's socket already holds a chip: <c>{part}</c> (name key), the chip's.</summary>
    public const string SocketOccupied = "core.rejected.socket-occupied";

    /// <summary>The chip has no non-volatile memory for the programmer to write: <c>{part}</c> (name key).</summary>
    public const string ChipNotProgrammable = "core.rejected.chip-not-programmable";

    /// <summary>The chip burnt out, so the programmer takes it no more and the program it held is lost: <c>{part}</c> (name key).</summary>
    public const string ChipBurnt = "core.rejected.chip-burnt";

    /// <summary>The chip's package does not fit the socket: <c>{part}</c> (name key).</summary>
    public const string ChipDoesNotFit = "core.rejected.chip-does-not-fit";

    /// <summary>No part placed on the main build has an assembler to assemble the Editor's source with: no processor.</summary>
    public const string NoAssembler = "core.rejected.no-assembler";

    /// <summary>The part has no probe of that number: <c>{part}</c> (name key).</summary>
    public const string NoSuchProbe = "core.rejected.no-such-probe";

    /// <summary>A probe's end goes into a hole, nowhere else.</summary>
    public const string ProbeNotInHole = "core.rejected.probe-not-in-hole";

    /// <summary>A pin that is an end of a probe takes no wire and is planted only as a probe.</summary>
    public const string ProbePin = "core.rejected.probe-pin";

    /// <summary>Every key above.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        IdTaken, IdUsed, UnknownPart, UnknownGrade, GradeNeeded, NotInInventory, HoleOccupied, NoSuchHole, NoSuchPin,
        PinPlantedTwice, NoSuchPart, NoSuchWire, PartNotFree, WireEndsTogether, LeadsTooFar, PartStraddles, NoSeedToReplay, NoSuchControl,
        NoSuchControlValue, NoCareer, NoSuchCareer, SaveNewer, SaveUnreadable, SaveUnknownPart, SaveChangedPart,
        NoSuchTech, PartNotAvailable, GradeNotAvailable, QuantityOutOfRange, MoneyNotPositive, OutsideEditorImage,
        CableWrongPlugCount, CableEndMixed, CableEndStraddles, CableEndNotARow,
        NoSocket, SocketEmpty, SocketOccupied, ChipNotProgrammable, ChipBurnt, ChipDoesNotFit, NoAssembler, NoSuchProbe, ProbeNotInHole, ProbePin,
    ];
}
