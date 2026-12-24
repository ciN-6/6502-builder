namespace RetroComputer.Game.Logic;

/// <summary>
/// What the view shows of the undo steps of the workbench on screen: whether an undo or a redo can be done, and what it
/// would take back or make again. Immutable and shared by reference between snapshots, like the
/// <see cref="CareerSummary"/>: a new one, with a higher <see cref="Version"/>, only when a step is taken, undone or redone,
/// or the career changes.
/// </summary>
/// <param name="Version">Its number, higher at each change.</param>
/// <param name="NextUndo">What an undo would take back; <see langword="null"/> when there is nothing to undo.</param>
/// <param name="NextRedo">What a redo would make again; <see langword="null"/> when there is nothing to redo.</param>
public sealed record UndoSummary(long Version, UndoStepDescription? NextUndo, UndoStepDescription? NextRedo)
{
    /// <summary>Whether there is a step to undo.</summary>
    public bool CanUndo => NextUndo is not null;

    /// <summary>Whether there is a step to redo.</summary>
    public bool CanRedo => NextRedo is not null;

    /// <summary>The summary shown before any career is played: nothing to undo or redo, at version 0.</summary>
    internal static UndoSummary None { get; } = new(0, null, null);

    /// <summary>The summary of a workbench's steps as they stand.</summary>
    internal static UndoSummary Of(Workbench workbench, long version) =>
        new(version, workbench.NextUndo?.Description, workbench.NextRedo?.Description);
}

/// <summary>
/// What an undo step is, for the view to say (<c>place 74HC00</c>): a key per kind of step, from <see cref="UndoKeys"/>,
/// and its typed arguments. The logic thread formats nothing.
/// </summary>
/// <param name="Key">The key of the kind of step, such as <see cref="UndoKeys.PlacePart"/>.</param>
/// <param name="Arguments">Its arguments, such as <c>{part}</c>.</param>
public sealed record UndoStepDescription(string Key, IReadOnlyList<EventArgument> Arguments)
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

/// <summary>The message keys of the kinds of undo steps, one per command that changes the build; texts in <c>core/lang</c>.</summary>
public static class UndoKeys
{
    /// <summary>A part placed: <c>{part}</c> (name key).</summary>
    public const string PlacePart = "core.undo.step.place-part";

    /// <summary>A part removed: <c>{part}</c> (name key).</summary>
    public const string RemovePart = "core.undo.step.remove-part";

    /// <summary>A part moved, with what it carries: <c>{part}</c> (name key).</summary>
    public const string MovePart = "core.undo.step.move-part";

    /// <summary>A part turned where it lies, a quarter turn at a time: <c>{part}</c> (name key).</summary>
    public const string RotatePart = "core.undo.step.rotate-part";

    /// <summary>A wire drawn: <c>{part}</c> (name key).</summary>
    public const string AddWire = "core.undo.step.add-wire";

    /// <summary>A wire bent: <c>{part}</c> (name key).</summary>
    public const string BendWire = "core.undo.step.bend-wire";

    /// <summary>One end of a cable moved: <c>{part}</c> (name key).</summary>
    public const string MoveWireEnd = "core.undo.step.move-wire-end";

    /// <summary>A wire removed: <c>{part}</c> (name key).</summary>
    public const string RemoveWire = "core.undo.step.remove-wire";

    /// <summary>A chip moved into the programmer's socket: <c>{part}</c> (name key).</summary>
    public const string MoveChipToProgrammer = "core.undo.step.move-chip-to-programmer";

    /// <summary>A chip written from the Editor: <c>{part}</c> (name key).</summary>
    public const string WriteChipFromEditor = "core.undo.step.write-chip-from-editor";

    /// <summary>An end of a probe planted, moved or unplugged: <c>{part}</c> (name key).</summary>
    public const string PlaceProbe = "core.undo.step.place-probe";

    /// <summary>Every key above.</summary>
    public static IReadOnlyList<string> All { get; } =
        [PlacePart, RemovePart, MovePart, RotatePart, AddWire, BendWire, MoveWireEnd, RemoveWire, MoveChipToProgrammer, WriteChipFromEditor, PlaceProbe];
}
