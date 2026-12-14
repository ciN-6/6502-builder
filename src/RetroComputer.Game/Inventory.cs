namespace RetroComputer.Game;

/// <summary>
/// The copies of parts the player owns but has not placed, counted by part id (<c>core.w65c02s</c>).
/// Placing a part takes one copy out; removing an intact part puts it back.
/// </summary>
public sealed class Inventory
{
    private readonly SortedDictionary<string, int> _copies = new(StringComparer.Ordinal);

    /// <summary>How many copies of the part are in it.</summary>
    public int Count(string partId) => _copies.GetValueOrDefault(partId);

    /// <summary>Every part with at least one copy, by id, and its count.</summary>
    public IEnumerable<KeyValuePair<string, int>> Copies => _copies;

    /// <summary>Puts copies of a part in.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The count is not positive.</exception>
    public void Add(string partId, int count = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        _copies[partId] = Count(partId) + count;
    }

    /// <summary>Takes one copy of a part out, if there is one.</summary>
    public bool TryTake(string partId)
    {
        var count = Count(partId);
        if (count == 0) return false;
        if (count == 1) _copies.Remove(partId);
        else _copies[partId] = count - 1;
        return true;
    }
}
