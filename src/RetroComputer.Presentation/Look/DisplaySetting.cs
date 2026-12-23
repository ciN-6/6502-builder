namespace RetroComputer.Presentation.Look;

/// <summary>One way the game can be shown: a stable identifier, saved in the settings, and the key of its name.</summary>
/// <param name="Id">The identifier saved in the settings; it never changes once released.</param>
/// <param name="NameKey">The key of its translated name.</param>
/// <param name="IsFullScreen">Whether it fills the screen.</param>
public sealed record DisplayChoice(string Id, string NameKey, bool IsFullScreen);

/// <summary>
/// The player's Display, kept in the settings rather than in a career: full screen or a window. The window is the default.
/// </summary>
public sealed class DisplaySetting
{
    /// <summary>The window, the default.</summary>
    public static DisplayChoice Window { get; } = new("window", "core.ui.display.window", false);

    /// <summary>Every Display, the window first.</summary>
    public static IReadOnlyList<DisplayChoice> All { get; } = [Window, new("fullscreen", "core.ui.display.fullscreen", true)];

    /// <param name="id">The identifier saved in the settings; absent or unknown, the window is shown.</param>
    public DisplaySetting(string? id = null) =>
        Current = All.FirstOrDefault(choice => string.Equals(choice.Id, id, StringComparison.Ordinal)) ?? Window;

    /// <summary>The Display changed; the settings are saved again and the window follows.</summary>
    public event EventHandler? Changed;

    /// <summary>The Display shown.</summary>
    public DisplayChoice Current { get; private set; }

    /// <summary>Goes to the next Display, the first after the last.</summary>
    public void Next()
    {
        var index = All.ToList().FindIndex(choice => choice.Id == Current.Id);
        Current = All[(index + 1) % All.Count];
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
