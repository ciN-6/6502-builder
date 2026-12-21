using RetroComputer.Modding;

namespace RetroComputer.Presentation.Localization;

/// <summary>
/// A text as the logic thread emits it: a message key and typed arguments. It is kept as is and
/// formatted when shown, so switching language re-translates it.
/// </summary>
public sealed record Message(string Key, params IReadOnlyList<MessageArgument> Arguments)
{
    public MessageArgument? Argument(string name)
    {
        foreach (var argument in Arguments)
        {
            if (argument.Name == name)
                return argument;
        }

        return null;
    }
}

/// <summary>A named, typed argument of a <see cref="Message"/>.</summary>
public abstract record MessageArgument(string Name)
{
    /// <summary>An identifier shown as is, never translated (<c>a13</c>, <c>74HC161</c>).</summary>
    public static MessageArgument Raw(string name, string text) => new RawArgument(name, text);

    /// <summary>A key, translated in the current language (<c>core.part.kind.wire</c>).</summary>
    public static MessageArgument Key(string name, string key) => new KeyArgument(name, key);

    /// <summary>A number, formatted for the language with <paramref name="decimals"/> decimals.</summary>
    public static MessageArgument Number(string name, double value, int decimals = 0) =>
        new NumberArgument(name, value, decimals);

    /// <summary>
    /// A number with a unit, scaled to an SI prefix and formatted for the language with
    /// <paramref name="decimals"/> decimals (<c>1.00 MHz</c>).
    /// </summary>
    public static MessageArgument Quantity(string name, double value, Unit unit, int decimals = 2) =>
        new QuantityArgument(name, value, unit, decimals);

    /// <summary>An amount of money, formatted for the language as <see cref="Localizer.MoneyKey"/> says (<c>$ 8.00</c>).</summary>
    public static MessageArgument Money(string name, Money amount) => new MoneyArgument(name, amount);

    /// <summary>A message of its own, formatted in the current language and put in as text (<c>Undone: place 74HC00</c>).</summary>
    public static MessageArgument Message(string name, Message message) => new MessageInMessage(name, message);
}

public sealed record RawArgument(string Name, string Text) : MessageArgument(Name);

public sealed record KeyArgument(string Name, string TextKey) : MessageArgument(Name);

public sealed record NumberArgument(string Name, double Value, int Decimals) : MessageArgument(Name);

public sealed record MoneyArgument(string Name, Money Amount) : MessageArgument(Name);

public sealed record MessageInMessage(string Name, Message Inner) : MessageArgument(Name);

public sealed record QuantityArgument(string Name, double Value, Unit Unit, int Decimals) : MessageArgument(Name);
