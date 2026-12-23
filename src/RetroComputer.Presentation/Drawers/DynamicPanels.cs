namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// The panels the game makes while it runs rather than lists in advance, such as the Datasheet of each part: it defines one from
/// its id, or says there is none (a part whose mod has vanished), and gives what it shows.
/// </summary>
/// <param name="Define">The definition of the panel with this id, or <see langword="null"/> when no such panel can be made.</param>
/// <param name="ContentOf">What the panel with this id shows, once it is shown.</param>
public sealed record DynamicPanels(Func<string, PanelDefinition?> Define, Func<string, object?> ContentOf);
