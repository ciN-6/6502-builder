namespace RetroComputer.Presentation.Look;

/// <summary>
/// The player's Palette, shared by every screen and kept in the settings rather than in a career: the one shown,
/// and the way to the next.
/// </summary>
public sealed class PaletteSetting
{
    /// <param name="id">The identifier saved in the settings; absent or unknown, Atelier is shown.</param>
    public PaletteSetting(string? id = null) => Current = Palettes.Resolve(id);

    /// <summary>The Palette changed; the settings are saved again and the view takes its colours.</summary>
    public event EventHandler? Changed;

    /// <summary>The Palette shown.</summary>
    public PaletteChoice Current { get; private set; }

    /// <summary>Every Palette the player can pick.</summary>
    public IReadOnlyList<PaletteChoice> All => Palettes.All;

    /// <summary>Goes to the next Palette, the first after the last.</summary>
    public void Next() => Set(Palettes.Next(Current));

    /// <summary>Shows the Palette with this identifier; an unknown one changes nothing.</summary>
    public void Select(string id)
    {
        if (Palettes.All.FirstOrDefault(palette => palette.Id == id) is { } palette)
            Set(palette);
    }

    private void Set(PaletteChoice palette)
    {
        if (palette.Id == Current.Id)
            return;
        Current = palette;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
