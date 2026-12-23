namespace RetroComputer.Game.Persistence;

/// <summary>
/// The player's settings, outside every career, saved in <c>&lt;data&gt;/settings.json</c>.
/// </summary>
/// <param name="Language">The language of the texts, such as <c>en</c>.</param>
/// <param name="SaveIntervalMinutes">How often the career is saved, in minutes, from <see cref="MinimumSaveIntervalMinutes"/> to <see cref="MaximumSaveIntervalMinutes"/>.</param>
/// <param name="PanelZooms">
/// The zoom of each drawer panel, by panel id, in percent from <see cref="MinimumZoomPercent"/> to
/// <see cref="MaximumZoomPercent"/>; a panel absent shows at 100%. Ids this game does not know are kept as they are.
/// </param>
/// <param name="Palette">
/// The stable identifier of the player's Palette, such as <c>atelier</c>; absent or blank it is <see cref="DefaultPalette"/>.
/// An identifier this game does not know is kept as it is: the presentation shows Atelier in its place.
/// </param>
/// <param name="Display">
/// The stable identifier of how the game is shown, <c>window</c> or <c>fullscreen</c>; absent or blank it is
/// <see cref="DefaultDisplay"/>. An identifier this game does not know is kept as it is: the presentation shows the window.
/// </param>
public sealed record GameSettings(
    string Language, int SaveIntervalMinutes, IReadOnlyDictionary<string, int>? PanelZooms = null, string? Palette = null,
    string? Display = null)
{
    /// <summary>The identifier of the Display shown when the player chose none: a window.</summary>
    public const string DefaultDisplay = "window";

    /// <summary>The identifier of the player's Display.</summary>
    public string Display { get; init; } = string.IsNullOrWhiteSpace(Display) ? DefaultDisplay : Display;

    /// <summary>The identifier of the Palette shown when the player chose none.</summary>
    public const string DefaultPalette = "atelier";

    /// <summary>The identifier of the player's Palette.</summary>
    public string Palette { get; init; } = string.IsNullOrWhiteSpace(Palette) ? DefaultPalette : Palette;

    public const int MinimumZoomPercent = 50;

    public const int MaximumZoomPercent = 200;

    /// <summary>The zoom of each panel, by panel id; empty when none was changed.</summary>
    public IReadOnlyDictionary<string, int> PanelZooms { get; init; } = PanelZooms ?? new Dictionary<string, int>();

    public bool Equals(GameSettings? other) =>
        other is not null && Language == other.Language && Palette == other.Palette && Display == other.Display && SaveIntervalMinutes == other.SaveIntervalMinutes
        && PanelZooms.Count == other.PanelZooms.Count
        && PanelZooms.All(zoom => other.PanelZooms.TryGetValue(zoom.Key, out var value) && value == zoom.Value);

    public override int GetHashCode() => HashCode.Combine(Language, SaveIntervalMinutes, PanelZooms.Count, Palette, Display);

    public const int MinimumSaveIntervalMinutes = 1;

    public const int MaximumSaveIntervalMinutes = 10;

    /// <summary>English, saved every two minutes.</summary>
    public static GameSettings Default { get; } = new("en", 2);

    /// <summary>How often the career is saved, kept between the shortest and the longest interval.</summary>
    public TimeSpan SaveInterval =>
        TimeSpan.FromMinutes(Math.Clamp(SaveIntervalMinutes, MinimumSaveIntervalMinutes, MaximumSaveIntervalMinutes));
}
