namespace RetroComputer.Modding;

/// <summary>
/// The layout of an instrument's reading: fixed-size fields the instrument fills as it runs and the view
/// shows. Its size never changes, so the reading is copied without allocating.
/// </summary>
public sealed record ReadingLayout
{
    /// <param name="fields">The fields, ids unique within the reading.</param>
    /// <exception cref="ArgumentException">Two fields have the same id.</exception>
    public ReadingLayout(IReadOnlyList<ReadingField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            if (!seen.Add(field.Id))
                throw new ArgumentException($"Two fields of the reading have the id '{field.Id}'.", nameof(fields));
        }

        Fields = [.. fields];
        Size = fields.Sum(field => field.Length);
    }

    /// <summary>The fields, in order.</summary>
    public IReadOnlyList<ReadingField> Fields { get; }

    /// <summary>How many values the whole reading holds.</summary>
    public int Size { get; }

    /// <summary>Where a field's values start in the reading: the lengths of the fields before it.</summary>
    /// <exception cref="ArgumentException">The reading has no field with that id.</exception>
    public int Offset(string fieldId)
    {
        var offset = 0;
        foreach (var field in Fields)
        {
            if (field.Id == fieldId) return offset;
            offset += field.Length;
        }
        throw new ArgumentException($"The reading has no field '{fieldId}'.", nameof(fieldId));
    }

    /// <summary>Whether the other layout has the same fields, in the same order.</summary>
    public bool Equals(ReadingLayout? other) => other is not null && Fields.SequenceEqual(other.Fields);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Size, Fields.Count);
}

/// <summary>A field of an instrument's reading.</summary>
public sealed record ReadingField
{
    /// <param name="id">Its id, unique within the reading.</param>
    /// <param name="kind">What its values are.</param>
    /// <param name="length">How many values it holds, at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">The length is less than 1.</exception>
    public ReadingField(string id, ReadingFieldKind kind, int length)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        Id = id;
        Kind = kind;
        Length = length;
    }

    /// <summary>Its id, unique within the reading.</summary>
    public string Id { get; }

    /// <summary>What its values are.</summary>
    public ReadingFieldKind Kind { get; }

    /// <summary>How many values it holds.</summary>
    public int Length { get; }
}

/// <summary>What the values of a reading field are.</summary>
public enum ReadingFieldKind
{
    /// <summary>Numbers, such as a voltage or a count.</summary>
    Number,

    /// <summary>Bytes, such as the last values seen on a bus.</summary>
    Bytes,
}
