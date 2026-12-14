namespace RetroComputer.Presentation.Localization;

/// <summary>The SI prefixes, from pico (10^-12) to giga (10^9), by power of 1000.</summary>
internal static class SiPrefixes
{
    private const string Symbols = "pnµm kMG";

    /// <summary>How many powers of 1000 below 1 the smallest prefix is.</summary>
    public const int Smallest = 4;

    /// <summary>How many powers of 1000 above 1 the largest prefix is.</summary>
    public const int Largest = 3;

    public static string Symbol(int powerOf1000) =>
        powerOf1000 == 0 ? "" : Symbols[powerOf1000 + Smallest].ToString();
}
