using Avalonia.Media;

namespace RetroComputer.View.Look;

/// <summary>The fonts of the game, embedded in the assembly.</summary>
public static class Fonts
{
    private const string Folder = "avares://RetroComputer.View/Assets/Fonts/";

    /// <summary>
    /// Unscii 16, drawn with no smoothing, for what names or is clicked. The family is <c>unscii</c>: Avalonia 12 throws on
    /// <c>#unscii 16</c>.
    /// </summary>
    public static FontFamily Pixel { get; } = new(Folder + "Unscii16#unscii");

    /// <summary>Unscii 8, for the main menu's title alone.</summary>
    public static FontFamily PixelSmall { get; } = new(Folder + "Unscii8#unscii");

    /// <summary>JetBrains Mono, smoothed, for what is read or compared: explanations, code, the Console.</summary>
    public static FontFamily Reading { get; } = new(Folder + "JetBrainsMono#JetBrains Mono");
}
