namespace RetroComputer.Presentation.Localization;

/// <summary>
/// The plural category of a number in a language, after the Unicode CLDR rules. English and French
/// are hard-coded; each new language adds its own.
/// </summary>
internal static class PluralRules
{
    public const string One = "one";
    public const string Other = "other";

    /// <param name="value">The number.</param>
    /// <param name="decimals">How many decimals it is shown with: <c>1.0</c> is not "one" in English.</param>
    public static string Category(string language, double value, int decimals) => language switch
    {
        // one: an integer 1 shown with no decimals (i = 1 and v = 0).
        "en" => value == 1 && decimals == 0 ? One : Other,
        // one: an integer part of 0 or 1 (i = 0,1), so 0, 1 and 1.5 alike.
        "fr" => Math.Abs(value) < 2 ? One : Other,
        _ => Other,
    };
}
