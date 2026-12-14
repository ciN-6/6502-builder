using System.Diagnostics.CodeAnalysis;

namespace RetroComputer.Modding;

/// <summary>
/// A named value: a value of the game's data that explanations and hints insert by name, such as
/// <c>{core.w65c02s.price}</c>. It is shown in the player's language: a number or a quantity formatted for
/// it, money as money, a key translated, a raw identifier as is. A value is data or a setting, never the
/// simulation's state.
/// </summary>
/// <param name="Name">Its name: the id of the mod that publishes it, a dot and a name, such as <c>core.w65c02s.price</c>.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Text">The key of a <see cref="NamedValueKind.Key"/>, the text of a <see cref="NamedValueKind.Raw"/>, the unit's symbol of a <see cref="NamedValueKind.Quantity"/>; empty otherwise.</param>
/// <param name="Value">The number of a <see cref="NamedValueKind.Number"/> or a <see cref="NamedValueKind.Quantity"/>.</param>
/// <param name="Decimals">How many decimals a number or a quantity is shown with.</param>
/// <param name="Amount">The amount of a <see cref="NamedValueKind.Money"/>.</param>
public sealed record NamedValue(string Name, NamedValueKind Kind, string Text, double Value, int Decimals, Money Amount)
{
    /// <summary>Its name: the id of the mod that publishes it, a dot and a name.</summary>
    public string Name { get; } = CheckName(Name);

    /// <summary>A number, formatted for the language with <paramref name="decimals"/> decimals.</summary>
    public static NamedValue Number(string name, double value, int decimals = 0) =>
        new(name, NamedValueKind.Number, "", value, decimals, default);

    /// <summary>A number with a unit, scaled to an SI prefix and formatted for the language (<c>500 Hz</c>, <c>1.00 MHz</c>).</summary>
    public static NamedValue Quantity(string name, double value, string unitSymbol, int decimals = 2)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(unitSymbol);
        return new(name, NamedValueKind.Quantity, unitSymbol, value, decimals, default);
    }

    /// <summary>An amount of money, such as a price.</summary>
    public static NamedValue Money(string name, Money amount) =>
        new(name, NamedValueKind.Money, "", amount.Cents / 100.0, 2, amount);

    /// <summary>A key, translated in the player's language, such as a part's name.</summary>
    public static NamedValue Key(string name, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return new(name, NamedValueKind.Key, key, 0, 0, default);
    }

    /// <summary>An identifier shown as is, never translated (<c>W65C02S</c>, <c>a13</c>).</summary>
    public static NamedValue Raw(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(name, NamedValueKind.Raw, text, 0, 0, default);
    }

    private static string CheckName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot == name.Length - 1 || name.Any(c => char.IsWhiteSpace(c) || c is '{' or '}' or ','))
            throw new ArgumentException($"A value's name is the mod's id, a dot and a name, with no space, brace or comma: '{name}'.", nameof(name));
        return name;
    }
}

/// <summary>What a <see cref="NamedValue"/> is.</summary>
public enum NamedValueKind
{
    /// <summary>A number with no unit, such as a count or a threshold.</summary>
    Number,

    /// <summary>A number with a unit, such as a frequency.</summary>
    Quantity,

    /// <summary>An amount of money.</summary>
    Money,

    /// <summary>A key to translate.</summary>
    Key,

    /// <summary>An identifier shown as is.</summary>
    Raw,
}

/// <summary>
/// The registry of named values: the game publishes the data of every part and tech, a mod adds its own
/// (its <see cref="IModClass.Values"/>), and later the player's settings. Filled when mods load; a value
/// that changes afterwards, such as a setting, raises <see cref="Changed"/>, so the texts that show it are
/// rebuilt.
/// </summary>
public sealed class NamedValues
{
    private readonly Dictionary<string, NamedValue> _values = new(StringComparer.Ordinal);

    /// <summary>Raised when a value is set to something it was not.</summary>
    public event EventHandler<NamedValueChangedEventArgs>? Changed;

    /// <summary>Every value, in the order of their names.</summary>
    public IEnumerable<NamedValue> All => _values.Values.OrderBy(value => value.Name, StringComparer.Ordinal);

    /// <summary>Sets a value; one set again under the same name replaces the first.</summary>
    public void Set(NamedValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (_values.TryGetValue(value.Name, out var existing) && existing == value)
            return;

        _values[value.Name] = value;
        Changed?.Invoke(this, new NamedValueChangedEventArgs(value.Name));
    }

    /// <summary>The value named <paramref name="name"/>, such as <c>core.w65c02s.price</c>.</summary>
    public bool TryGet(string name, [NotNullWhen(true)] out NamedValue? value) => _values.TryGetValue(name, out value);
}

/// <summary>Which named value changed.</summary>
public sealed class NamedValueChangedEventArgs(string name) : EventArgs
{
    /// <summary>Its name.</summary>
    public string Name { get; } = name;
}
