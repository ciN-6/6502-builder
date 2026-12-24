using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>What the judges of the LCD validations share: when a screen is readable, what it can show, and the texts of what they saw.</summary>
internal static class LcdJudging
{
    /// <summary>The gaps they keep: the screen is not readable (expected 1, received 0), the character expected and seen.</summary>
    public const string UnreadableGap = "core.lcd.gap.unreadable", CharacterGap = "core.lcd.gap.character";

    /// <summary>Whether a screen is readable: on, with a contrast, <c>VDD − V0</c>, from <see cref="LcdContrast.PaleVolts"/> to <see cref="LcdContrast.GhostVolts"/>.</summary>
    public static bool IsReadable(double on, double contrast) =>
        on >= 1 && contrast >= LcdContrast.PaleVolts && contrast <= LcdContrast.GhostVolts;

    /// <summary>The full block, <c>█</c>, as a message writes it, and the byte the screen shows it for, <c>$FF</c>.</summary>
    public const char FullBlock = '\u2588', FullBlockCode = '\u00FF';

    /// <summary>Whether the screen shows this character as itself: the ASCII block of its table but the yen sign at <c>5C</c> and the arrows after <c>7D</c>.</summary>
    public static bool Shows(char character) => character is >= (char)0x20 and <= (char)0x7D && character != '\\';
}
