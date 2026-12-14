namespace RetroComputer.Modding;

/// <summary>A control of a part that the player sets, such as a clock module's mode selector.</summary>
public sealed record ControlData
{
    /// <param name="id">Its id, unique within the part.</param>
    /// <param name="nameKey">The key of its translated name.</param>
    /// <param name="kind">What kind of control it is.</param>
    /// <param name="positionKeys">For a selector, the keys of its positions' names, at least two; none otherwise.</param>
    /// <exception cref="ArgumentException">A selector has fewer than two positions, or another control has some.</exception>
    public ControlData(string id, string nameKey, ControlKind kind, IReadOnlyList<string>? positionKeys = null)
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
    }

    /// <summary>Its id, unique within the part.</summary>
    public string Id { get; }

    /// <summary>The key of its translated name.</summary>
    public string NameKey { get; }

    /// <summary>What kind of control it is.</summary>
    public ControlKind Kind { get; }

    /// <summary>For a selector, the keys of its positions' names, in order; empty otherwise.</summary>
    public IReadOnlyList<string> PositionKeys { get; }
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
