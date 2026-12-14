namespace RetroComputer.Presentation.Localization;

/// <summary>
/// A unit a number is shown in. Its symbol is never translated; the number before it takes an SI
/// prefix and the language's decimal separator (<c>1.00 MHz</c>, <c>1,00 MHz</c>).
/// </summary>
public sealed record Unit(string Symbol)
{
    public static Unit Hertz { get; } = new("Hz");

    public static Unit Volt { get; } = new("V");
}
