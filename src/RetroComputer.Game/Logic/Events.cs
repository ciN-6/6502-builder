using RetroComputer.Game.Drawers;
using RetroComputer.Modding;

namespace RetroComputer.Game.Logic;

/// <summary>
/// A discrete fact the logic thread tells the view, on the events channel, which never loses one. Never
/// one per cycle. Text crosses as keys: the view translates and formats.
/// </summary>
public abstract record GameEvent;

/// <summary>A command the logic thread refused; nothing changed.</summary>
/// <param name="CommandId">The refused command's number.</param>
/// <param name="MessageKey">The key of the reason, such as <c>core.rejected.hole-occupied</c>.</param>
/// <param name="Arguments">The reason's arguments.</param>
public sealed record Rejected(long CommandId, string MessageKey, IReadOnlyList<EventArgument> Arguments) : GameEvent
{
    /// <summary>The argument with this name, or <see langword="null"/>.</summary>
    public EventArgument? Argument(string name)
    {
        foreach (var argument in Arguments)
        {
            if (argument.Name == name) return argument;
        }
        return null;
    }
}

/// <summary>The workbench was switched on.</summary>
/// <param name="Seed">The seed of this run.</param>
/// <param name="Replayed">Whether it is the seed of the last power-on, replayed.</param>
public sealed record PoweredOn(ulong Seed, bool Replayed) : GameEvent;

/// <summary>
/// A short circuit started: two strong drivers of a net disagree. Told when it starts; one flickering on the same pin or hole
/// is one short, told again only after 100 ms of simulated time without conflict there.
/// </summary>
/// <param name="Time">When, in simulated nanoseconds since power-on.</param>
/// <param name="PlacedId">The id in the build of a part driving the net strongly.</param>
/// <param name="Pin">That part's pin on the net; 0 when it drives the net by a hole group a grade holds at a level.</param>
/// <param name="Hole">
/// In that case, the name of the first hole of the hole group, such as a powered breadboard's + rail: a hole group has no
/// name or number of its own, and a hole names it for the view without a chip or an invisible pin. <see langword="null"/>
/// when a pin drives the net.
/// </param>
public sealed record ShortCircuit(long Time, int PlacedId, int Pin, string? Hole = null) : GameEvent;

/// <summary>
/// An element of a part burnt out from too much current: an open circuit from then on, saved with the build. The power stays
/// on, the rest of the part goes on and the trial runs on. Told once, when it happens.
/// </summary>
/// <param name="Time">When, in simulated nanoseconds since power-on.</param>
/// <param name="PlacedId">The id of the part in the build.</param>
/// <param name="PartId">The id of the part: <c>core.led</c>.</param>
/// <param name="PartNameKey">The key of the part's translated name.</param>
/// <param name="Element">The number of the element in the part (<see cref="PartData.ElementCount"/>).</param>
/// <param name="ElementNameKey">The key of the element's translated name, such as a backlight's; <see langword="null"/> when the part's name says enough.</param>
/// <param name="Name">The part's Name, raw, beside its model's <paramref name="PartNameKey"/>; <see langword="null"/> when it has none.</param>
/// <param name="Cause">Why: too much current through an element, or a short circuit that heated a chip to 100 %.</param>
public sealed record PartBurntOut(
    long Time, int PlacedId, string PartId, string PartNameKey, int Element, string? ElementNameKey, string? Name = null,
    BurnOutCause Cause = BurnOutCause.Overcurrent) : GameEvent;

/// <summary>Why a part burnt out.</summary>
public enum BurnOutCause
{
    /// <summary>An element carried more current than its limit allows for too long.</summary>
    Overcurrent,

    /// <summary>A chip in conflict with another driver, or a rail, reached 100 % of Heat: the whole chip burnt, no element in particular (<see cref="PartBurntOut.Element"/> is <see cref="Build.WholeBurnElement"/>).</summary>
    ShortCircuit,

    /// <summary>A supply carried its short-circuit current for too long: the whole part burnt, no element in particular (<see cref="PartBurntOut.Element"/> is <see cref="Build.WholeBurnElement"/>), and <see cref="PartBurntOut.ElementNameKey"/> is the supply's name.</summary>
    SupplyShortCircuit,
}

/// <summary>
/// The simulation fell behind the simulation speed asked for: the time it could not catch up is dropped.
/// Told once, when it starts falling behind.
/// </summary>
/// <param name="TargetSpeed">The simulation speed asked for.</param>
public sealed record SimulationLate(double TargetSpeed) : GameEvent;

/// <summary>A part threw an exception: its workbench was switched off. The same seed replays it.</summary>
/// <param name="ModId">The id of the mod the part comes from.</param>
/// <param name="PartId">The id of the part: <c>core.w65c02s</c>.</param>
/// <param name="PlacedId">Its id in the build.</param>
/// <param name="Exception">What it threw.</param>
public sealed record PartExceptionThrown(string ModId, string PartId, int PlacedId, Exception Exception) : GameEvent;

/// <summary>A tech unlocked: its money is paid.</summary>
/// <param name="TechId">The tech's id: <c>core.hard-wired-nop</c>.</param>
/// <param name="NameKey">The key of its translated name.</param>
/// <param name="Succeeded">
/// The tech that succeeded with the same record, if any: told here rather than by its own <see cref="TechSucceeded"/>, so
/// one announcement says both.
/// </param>
public sealed record TechUnlocked(string TechId, string NameKey, TechSucceeded? Succeeded = null) : GameEvent;

/// <summary>
/// A tech succeeded: a trial's first record gave the last of its validations a record. Told once, when it happens, for a
/// tech unlocked then; never when a career is opened, nor for a tech whose validations already had a record when it unlocks.
/// When the same record also unlocks a tech, it comes in that <see cref="TechUnlocked"/> instead.
/// </summary>
/// <param name="TechId">The tech's id: <c>core.hard-wired-nop</c>.</param>
/// <param name="NameKey">The key of its translated name.</param>
public sealed record TechSucceeded(string TechId, string NameKey) : GameEvent;

/// <summary>
/// The answer to an <see cref="AskHint"/>: what the judge of each of the tech's validations saw, the first thing a hint
/// shows. A symptom, never a cause: what the judge expected and what it received at its interface part.
/// </summary>
/// <param name="CommandId">The number of the command that asked.</param>
/// <param name="TechId">The tech's id.</param>
/// <param name="Seen">What each of its validations' judges saw, in the tech's order; a validation no mod gives is left out.</param>
public sealed record HintGiven(long CommandId, string TechId, IReadOnlyList<WhatTheJudgeSaw> Seen) : GameEvent;

/// <summary>What the judge of one validation saw, for a hint.</summary>
/// <param name="ValidationId">The validation's key: <c>core.nop</c>, or its id and the values given to its parameters (<see cref="SuccessCondition.ValidationKey"/>).</param>
/// <param name="InterfacePartNameKey">The key of the name of its interface part, the only part its judge reads.</param>
/// <param name="IsWatching">Whether its interface part is on the running main build, so that a judge watches it now.</param>
/// <param name="IsTrialOpen">Whether a judge watching now has a trial open: it saw what a trial starts from, and no gap since.</param>
/// <param name="LastGap">
/// What a judge expected and what it received when it last broke a trial, this session, on this career; none yet. Kept
/// when the build changes or the power is switched off.
/// </param>
public sealed record WhatTheJudgeSaw(string ValidationId, string InterfacePartNameKey, bool IsWatching, bool IsTrialOpen, Gap? LastGap);

/// <summary>
/// The answer to an <see cref="AssembleEditorSource"/>: the source assembled into the Editor's image, or the errors that
/// kept it from assembling, the image left as it was.
/// </summary>
/// <param name="CommandId">The number of the command that asked.</param>
/// <param name="Errors">The errors, in the order of the source, each a key with its line and column; none when it assembled.</param>
public sealed record SourceAssembled(long CommandId, IReadOnlyList<AssemblerError> Errors) : GameEvent
{
    /// <summary>Whether the source assembled into the image.</summary>
    public bool Succeeded => Errors.Count == 0;
}

/// <summary>
/// A saved career was opened, every workbench switched off, in answer to an <see cref="OpenCareer"/> command. It comes
/// before the <see cref="TechUnlocked"/> events of the techs that unlock as it opens.
/// </summary>
/// <param name="CommandId">The number of the command that opened it.</param>
/// <param name="CareerId">The career's id.</param>
/// <param name="DrawerLayout">Where the panels of its drawers sat; <see langword="null"/> for the default arrangement.</param>
/// <param name="InstructionPanel">What its Instruction panel showed; <see langword="null"/> if it kept nothing of it.</param>
/// <param name="OpcodeSheetPanel">What its Opcode sheet showed; <see langword="null"/> if it kept nothing of it.</param>
public sealed record CareerOpened(long CommandId, string CareerId, DrawerLayout? DrawerLayout, InstructionPanelState? InstructionPanel, OpcodeSheetPanelState? OpcodeSheetPanel = null) : GameEvent;

/// <summary>The career could not be saved; the game goes on and tries again at the next save.</summary>
/// <param name="CareerId">The career's id.</param>
/// <param name="MessageKey">The key of the reason: <see cref="DiskRefusedKey"/>, or a refusal of a saved file such as <see cref="RejectionKeys.SaveNewer"/>.</param>
/// <param name="Arguments">The reason's arguments.</param>
public sealed record SaveFailed(string CareerId, string MessageKey, IReadOnlyList<EventArgument> Arguments) : GameEvent
{
    /// <summary>The key of a save the disk refused: <c>{reason}</c>, raw.</summary>
    public const string DiskRefusedKey = "core.save-failed";
}

/// <summary>A named, typed argument of an event's message, which the view formats.</summary>
/// <param name="Name">Its name in the message, such as <c>hole</c> for <c>{hole}</c>.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Text">For <see cref="EventArgumentKind.Raw"/>, the text shown as is; for <see cref="EventArgumentKind.Key"/>, the key to translate.</param>
/// <param name="Number">For <see cref="EventArgumentKind.Number"/>, the number.</param>
public sealed record EventArgument(string Name, EventArgumentKind Kind, string Text, long Number)
{
    /// <summary>
    /// The name of the argument that carries the <b>Name</b> a player gave a placed part, raw, beside the <c>part</c> argument that
    /// carries its model's name key: a message about that part says "Reset (Push button)" and the view composes it.
    /// </summary>
    public const string PartNameArgument = "name";

    /// <summary>The Name the player gave a part, raw, to go beside its model's <c>part</c> argument.</summary>
    public static EventArgument PlayerName(string name) => Raw(PartNameArgument, name);

    /// <summary>An identifier shown as is, never translated (<c>a13</c>, <c>core.w65c02s</c>).</summary>
    public static EventArgument Raw(string name, string text) => new(name, EventArgumentKind.Raw, text, 0);

    /// <summary>A key, translated in the current language (<c>core.part.breadboard</c>).</summary>
    public static EventArgument Key(string name, string key) => new(name, EventArgumentKind.Key, key, 0);

    /// <summary>A whole number, formatted for the language.</summary>
    public static EventArgument Integer(string name, long number) => new(name, EventArgumentKind.Number, "", number);
}

/// <summary>What a <see cref="EventArgument"/> is.</summary>
public enum EventArgumentKind
{
    /// <summary>An identifier shown as is.</summary>
    Raw,

    /// <summary>A key to translate.</summary>
    Key,

    /// <summary>A whole number to format.</summary>
    Number,
}

/// <summary>An undo took back a change to the build, in answer to an <see cref="Undo"/> command.</summary>
/// <param name="CommandId">The number of the command.</param>
/// <param name="Step">What the change taken back was.</param>
public sealed record Undone(long CommandId, UndoStepDescription Step) : GameEvent;

/// <summary>A redo made a change to the build again, in answer to a <see cref="Redo"/> command.</summary>
/// <param name="CommandId">The number of the command.</param>
/// <param name="Step">What the change made again was.</param>
public sealed record Redone(long CommandId, UndoStepDescription Step) : GameEvent;

/// <summary>Which way a step is played: an undo takes it back, a redo makes it again.</summary>
public enum UndoDirection
{
    /// <summary>The step is taken back.</summary>
    Undo,

    /// <summary>The step is made again.</summary>
    Redo,
}

/// <summary>
/// An undo or a redo needs a copy the inventory no longer holds: nothing changed. The view may offer to buy it, and answer
/// with the same command and <c>BuyMissing</c>.
/// </summary>
/// <param name="Direction">Whether it was an undo or a redo.</param>
/// <param name="Step">The step that could not be played.</param>
/// <param name="PartId">The part of the missing copy.</param>
/// <param name="Grade">Its grade; <see langword="null"/> for a part without grades.</param>
/// <param name="Price">What a copy costs now.</param>
/// <param name="RefusalKey">
/// The Shop's message key for why a copy cannot be bought now (the part or the grade is not for sale yet); the view greys
/// its Buy with it. <see langword="null"/> when the Shop would sell. The balance is not part of it: the view follows the
/// money itself.
/// </param>
public sealed record CopyNeeded(
    UndoDirection Direction, UndoStepDescription Step, string PartId, string? Grade, Money Price, string? RefusalKey = null) : GameEvent;
