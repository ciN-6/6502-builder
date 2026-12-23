using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// One line of the View menu: an available panel, ticked while it is open. Choosing it highlights the panel when it is
/// open, and reopens it where it was when it is not.
/// </summary>
public sealed partial class ViewMenuItem : ObservableObject, IDisposable
{
    private readonly Action<string> _choose;

    internal ViewMenuItem(PanelDefinition definition, Localizer localizer, bool isOpen, Action<string> choose)
    {
        Id = definition.Id;
        Title = new MessageText(localizer, new Message(definition.TitleKey));
        IsOpen = isOpen;
        _choose = choose;
    }

    /// <summary>The panel's stable id.</summary>
    public string Id { get; }

    /// <summary>The panel's title, re-translated when the language changes.</summary>
    public MessageText Title { get; }

    /// <summary>Whether the panel is open, which the menu ticks.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; internal set; }

    [RelayCommand]
    private void Choose() => _choose(Id);

    public void Dispose() => Title.Dispose();
}
