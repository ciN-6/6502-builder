namespace RetroComputer.Game;

/// <summary>
/// A surface where the player places parts; what stands on it is a build. It keeps, for the session, the undo steps of
/// its build: never saved, as deep as the player goes, gone with the career.
/// </summary>
public sealed class Workbench
{
    private readonly Stack<UndoStep> _undo = new();
    private readonly Stack<UndoStep> _redo = new();

    /// <summary>What stands on it.</summary>
    public Build Build { get; } = new();

    /// <summary>
    /// The seed of its last power-on, kept so that the same run can be replayed, across a reload too;
    /// <see langword="null"/> until it is first switched on.
    /// </summary>
    public ulong? LastSeed { get; internal set; }

    /// <summary>
    /// The ids given to a part or a wire on it this session, those its build came with included: a new part or wire never
    /// takes one again, so that an undo or a redo always gives a part or a wire back its own.
    /// </summary>
    private readonly HashSet<int> _idsGiven = [];

    /// <summary>The step an undo would take back; <see langword="null"/> when there is none.</summary>
    internal UndoStep? NextUndo => _undo.TryPeek(out var step) ? step : null;

    /// <summary>The step a redo would make again; <see langword="null"/> when there is none.</summary>
    internal UndoStep? NextRedo => _redo.TryPeek(out var step) ? step : null;

    /// <summary>Whether a new part or wire may take this id: none given before on this workbench this session.</summary>
    internal bool IsIdNew(int id) => !_idsGiven.Contains(id);

    /// <summary>A new part or wire took this id.</summary>
    internal void IdGiven(int id) => _idsGiven.Add(id);

    /// <summary>The build's own ids count as given, as when the workbench comes with a career.</summary>
    internal void BuildIdsGiven()
    {
        foreach (var part in Build.Parts)
            IdGiven(part.Id);
        foreach (var wire in Build.Wires)
            IdGiven(wire.Id);
    }

    /// <summary>A new change to the build: it can be undone, and nothing can be redone any more.</summary>
    internal void Changed(UndoStep step)
    {
        _undo.Push(step);
        _redo.Clear();
    }

    /// <summary>The step to undo was taken back: it is the step to redo now.</summary>
    internal void Undone() => _redo.Push(_undo.Pop());

    /// <summary>The step to redo was made again: it is the step to undo now.</summary>
    internal void Redone() => _undo.Push(_redo.Pop());
}
