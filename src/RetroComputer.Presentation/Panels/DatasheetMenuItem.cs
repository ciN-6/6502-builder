using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// One line of the Datasheet menu: a part the player knows, ticked while its Datasheet is open. Choosing it highlights the
/// panel when it is open, and makes it otherwise.
/// </summary>
public sealed partial class DatasheetMenuItem : ObservableObject
{
    private readonly Action<string> _choose;

    internal DatasheetMenuItem(string partId, string name, bool isOpen, Action<string> choose)
    {
        PartId = partId;
        Name = name;
        IsOpen = isOpen;
        _choose = choose;
    }

    /// <summary>The part's id: <c>core.w65c02s</c>.</summary>
    public string PartId { get; }

    /// <summary>The part's name in the player's language.</summary>
    public string Name { get; }

    /// <summary>Whether the part's Datasheet is open, which the menu ticks.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; internal set; }

    [RelayCommand]
    private void Choose() => _choose(PartId);
}
