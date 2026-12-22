using System.Collections;
using System.Text;
using System.Text.Json;

namespace RetroComputer.Game.Validations;

/// <summary>
/// The values a success condition gives the parameters of its validation, such as <c>message</c>, by name. Compared by
/// content: two techs that give the same values to a validation share its judges, trials and records.
/// </summary>
public sealed class ValidationValues : IReadOnlyDictionary<string, string>, IEquatable<ValidationValues>
{
    private readonly SortedDictionary<string, string> _values;

    /// <summary>No value: what a validation with no parameter gets.</summary>
    public static ValidationValues None { get; } = new([]);

    /// <param name="values">The value of each parameter, by name.</param>
    public ValidationValues(IEnumerable<KeyValuePair<string, string>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in values)
            _values[name] = value;
    }

    /// <inheritdoc/>
    public int Count => _values.Count;

    /// <inheritdoc/>
    public IEnumerable<string> Keys => _values.Keys;

    /// <inheritdoc/>
    public IEnumerable<string> Values => _values.Values;

    /// <inheritdoc/>
    public string this[string key] => _values[key];

    /// <inheritdoc/>
    public bool ContainsKey(string key) => _values.ContainsKey(key);

    /// <inheritdoc/>
    public bool TryGetValue(string key, out string value) => _values.TryGetValue(key, out value!);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => _values.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public bool Equals(ValidationValues? other) =>
        other is not null && _values.Count == other._values.Count && _values.SequenceEqual(other._values);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ValidationValues);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (name, value) in _values)
        {
            hash.Add(name, StringComparer.Ordinal);
            hash.Add(value, StringComparer.Ordinal);
        }
        return hash.ToHashCode();
    }

    /// <summary>
    /// The key that tells a validation with these values apart, the one everything that follows a validation goes by
    /// (trials, records, saves, hints): its id alone with no value, otherwise its id and each value, by name:
    /// <c>core.whole-message{message="Hello, \nworld!"}</c>.
    /// </summary>
    /// <param name="validationId">The validation's id.</param>
    public string KeyOf(string validationId)
    {
        ArgumentNullException.ThrowIfNull(validationId);
        if (_values.Count == 0) return validationId;

        var key = new StringBuilder(validationId).Append('{');
        var first = true;
        foreach (var (name, value) in _values)
        {
            if (!first) key.Append(',');
            first = false;
            key.Append(name).Append("=\"").Append(JsonEncodedText.Encode(value)).Append('"');
        }
        return key.Append('}').ToString();
    }

    /// <inheritdoc/>
    public override string ToString() => KeyOf("");
}

/// <summary>
/// A validation as the techs use it: for one set of values, the validation that <see cref="Modding.IValidation.Configure"/>
/// gave, with the key everything that follows a validation goes by. A validation with no parameter has one, with its id
/// for key; a validation with parameters has one for each distinct set of values the techs give it.
/// </summary>
public sealed class ValidationInstance
{
    internal ValidationInstance(string key, Modding.IValidation validation)
    {
        Key = key;
        Validation = validation;
    }

    /// <summary>The key: <c>core.nop</c>, or <c>core.whole-message{message="Hello"}</c>.</summary>
    public string Key { get; }

    /// <summary>The validation, configured for its values.</summary>
    public Modding.IValidation Validation { get; }

    /// <inheritdoc/>
    public override string ToString() => Key;
}
