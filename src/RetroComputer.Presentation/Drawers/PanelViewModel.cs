using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// A panel shown as a tab in a drawer. Its content is an empty shell for now; each panel's own issue fills it.
/// </summary>
public sealed partial class PanelViewModel(PanelDefinition definition, Localizer localizer) : ObservableObject
{
    public string Id => definition.Id;

    /// <summary>The tab's title, re-translated when the language changes.</summary>
    public MessageText Title { get; } = new(localizer, new Message(definition.TitleKey));

    /// <summary>What the panel shows, such as the Inventory's view model; <see langword="null"/> for a panel still empty.</summary>
    public object? Content { get; internal set; }

    /// <summary>Whether its drawer shows it.</summary>
    [ObservableProperty]
    public partial bool IsActive { get; internal set; }
}
