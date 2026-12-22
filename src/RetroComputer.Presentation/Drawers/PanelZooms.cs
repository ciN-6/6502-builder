namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// The Zoom of every panel, shared by the whole player and kept in the settings rather than in a career: one level per
/// panel id, so it follows the panel from drawer to drawer. Ids this game does not know are kept, so that a mod missing
/// for a while does not lose its panels' zoom.
/// </summary>
public sealed class PanelZooms
{
    private readonly Dictionary<string, int> _levels = new(StringComparer.Ordinal);

    /// <param name="levels">The zooms saved in the settings, by panel id; out-of-range values are clamped.</param>
    public PanelZooms(IReadOnlyDictionary<string, int>? levels = null)
    {
        foreach (var (id, percent) in levels ?? new Dictionary<string, int>())
            _levels[id] = Zoom.Clamp(percent);
    }

    /// <summary>A zoom changed; the settings are saved again.</summary>
    public event EventHandler? Changed;

    /// <summary>The zoom of a panel, in percent; <see cref="Zoom.Default"/> when the player never changed it.</summary>
    public int Get(string id) => _levels.GetValueOrDefault(id, Zoom.Default);

    /// <summary>Sets the zoom of a panel, kept between <see cref="Zoom.Minimum"/> and <see cref="Zoom.Maximum"/>.</summary>
    public void Set(string id, int percent)
    {
        percent = Zoom.Clamp(percent);
        if (percent == Get(id))
            return;

        if (percent == Zoom.Default)
            _levels.Remove(id);
        else
            _levels[id] = percent;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Every zoom set, unknown ids included, to save in the settings.</summary>
    public IReadOnlyDictionary<string, int> ToDictionary() => new Dictionary<string, int>(_levels, StringComparer.Ordinal);
}
