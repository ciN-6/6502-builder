using Avalonia;
using Avalonia.Media;

namespace RetroComputer.View.Look;

/// <summary>The fonts of the game, embedded in the assembly.</summary>
public static class Fonts
{
    private const string Folder = "avares://RetroComputer.View/Assets/Fonts/";
    private const string ReadingName = Folder + "JetBrainsMono#JetBrains Mono";

    /// <summary>
    /// Unscii 16, drawn with no smoothing, for what names or is clicked. The family is <c>unscii</c>: Avalonia 12 throws on
    /// <c>#unscii 16</c>.
    /// </summary>
    public static FontFamily Pixel { get; } = new(Folder + "Unscii16#unscii");

    /// <summary>Unscii 8, for the main menu's title alone.</summary>
    public static FontFamily PixelSmall { get; } = new(Folder + "Unscii8#unscii");

    /// <summary>JetBrains Mono, smoothed, for what is read or compared: explanations, code, the Console.</summary>
    public static FontFamily Reading { get; } = new(ReadingName);

    /// <summary>Inter, for the text drawn on the Workbench and nowhere else.</summary>
    public static FontFamily Workbench { get; } = new("fonts:Inter#Inter");

    /// <summary>
    /// The fonts the application starts with: Inter's collection, for the Workbench, and JetBrains Mono as the default of
    /// every text that asks for none. The game and the tests both start with it.
    /// </summary>
    public static AppBuilder WithGameFonts(this AppBuilder builder) =>
        builder.WithInterFont().With(new FontManagerOptions { DefaultFamilyName = ReadingName });
}
