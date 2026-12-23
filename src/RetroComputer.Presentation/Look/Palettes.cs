namespace RetroComputer.Presentation.Look;

/// <summary>One Palette the player can pick: a stable identifier, saved in the settings, and the key of its name.</summary>
/// <param name="Id">The identifier saved in the settings; it never changes once released.</param>
/// <param name="NameKey">The key of its translated name.</param>
public sealed record PaletteChoice(string Id, string NameKey);

/// <summary>The Palettes of the game, in the order the player goes through them. Their colours live in the view.</summary>
public static class Palettes
{
    /// <summary>Atelier, the default.</summary>
    public static PaletteChoice Default { get; } = new("atelier", "core.ui.palette.atelier");

    /// <summary>Every Palette, Atelier first.</summary>
    public static IReadOnlyList<PaletteChoice> All { get; } =
        [Default, new("c64", "core.ui.palette.c64"), new("amber", "core.ui.palette.amber"), new("green", "core.ui.palette.green")];

    /// <summary>The Palette with this identifier; Atelier when it is absent or unknown.</summary>
    public static PaletteChoice Resolve(string? id) =>
        All.FirstOrDefault(palette => string.Equals(palette.Id, id, StringComparison.Ordinal)) ?? Default;

    /// <summary>The Palette after <paramref name="palette"/>, the first one after the last.</summary>
    public static PaletteChoice Next(PaletteChoice palette)
    {
        var index = All.ToList().FindIndex(other => other.Id == palette.Id);
        return All[(index + 1) % All.Count];
    }
}
