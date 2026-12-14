namespace RetroComputer.Modding;

/// <summary>
/// A control of a part that the player operates, such as a clock module's frequency selector. Its value is kept
/// with the build: for a selector the index of its position, for a switch or a push-button 1 for on and 0 for
/// off; 0 until the player sets it. The part's chip reads it (<see cref="IChipContext.Control"/>) and hears when
/// it changes (<see cref="IChip.OnControlChanged"/>).
/// </summary>
public sealed record ControlData
{
    /// <param name="id">Its id, unique within the part.</param>
    /// <param name="nameKey">The key of its translated name.</param>
    /// <param name="kind">What kind of control it is.</param>
    /// <param name="positionKeys">For a selector, the keys of its positions' names, at least two; none otherwise.</param>
    /// <param name="bounds">
    /// Where it lies on the part, in thousandths of an inch from the part's origin (<see cref="IPainter"/>), so the
    /// player can operate it there on the workbench; <see langword="null"/> for a control operated elsewhere.
    /// </param>
    /// <exception cref="ArgumentException">A selector has fewer than two positions, or another control has some.</exception>
    public ControlData(string id, string nameKey, ControlKind kind, IReadOnlyList<string>? positionKeys = null, PaintRectangle? bounds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        positionKeys ??= [];

        if (kind == ControlKind.Selector && positionKeys.Count < 2)
            throw new ArgumentException($"The selector '{id}' needs at least two positions.", nameof(positionKeys));
        if (kind != ControlKind.Selector && positionKeys.Count != 0)
            throw new ArgumentException($"Only a selector has positions; '{id}' is a {kind}.", nameof(positionKeys));

        Id = id;
        NameKey = nameKey;
        Kind = kind;
        PositionKeys = [.. positionKeys];
        Bounds = bounds;
    }

    /// <summary>Its id, unique within the part.</summary>
    public string Id { get; }

    /// <summary>The key of its translated name.</summary>
    public string NameKey { get; }

    /// <summary>What kind of control it is.</summary>
    public ControlKind Kind { get; }

    /// <summary>For a selector, the keys of its positions' names, in order; empty otherwise.</summary>
    public IReadOnlyList<string> PositionKeys { get; }

    /// <summary>
    /// Where it lies on the part, in thousandths of an inch from the part's origin, for the player to operate it on
    /// the workbench; <see langword="null"/> for a control operated elsewhere.
    /// </summary>
    public PaintRectangle? Bounds { get; }

    /// <summary>
    /// How many values it takes: a selector's positions, two for a switch or a push-button (0 off, 1 on).
    /// </summary>
    public int ValueCount => Kind == ControlKind.Selector ? PositionKeys.Count : 2;
}

/// <summary>The kinds of control a part declares.</summary>
public enum ControlKind
{
    /// <summary>One position out of several.</summary>
    Selector,

    /// <summary>On or off, and stays so.</summary>
    Switch,

    /// <summary>On while held.</summary>
    PushButton,
}
