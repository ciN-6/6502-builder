namespace RetroComputer.Game.Persistence;

/// <summary>
/// The player's settings, outside every career, saved in <c>&lt;data&gt;/settings.json</c>.
/// </summary>
/// <param name="Language">The language of the texts, such as <c>en</c>.</param>
/// <param name="SaveIntervalMinutes">How often the career is saved, in minutes, from <see cref="MinimumSaveIntervalMinutes"/> to <see cref="MaximumSaveIntervalMinutes"/>.</param>
public sealed record GameSettings(string Language, int SaveIntervalMinutes)
{
    public const int MinimumSaveIntervalMinutes = 1;

    public const int MaximumSaveIntervalMinutes = 10;

    /// <summary>English, saved every two minutes.</summary>
    public static GameSettings Default { get; } = new("en", 2);

    /// <summary>How often the career is saved, kept between the shortest and the longest interval.</summary>
    public TimeSpan SaveInterval =>
        TimeSpan.FromMinutes(Math.Clamp(SaveIntervalMinutes, MinimumSaveIntervalMinutes, MaximumSaveIntervalMinutes));
}
