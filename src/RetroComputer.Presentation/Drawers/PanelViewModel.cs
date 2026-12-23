using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// A panel shown as a tab in a drawer. Its content is an empty shell for now; each panel's own issue fills it.
/// </summary>
public sealed partial class PanelViewModel : ObservableObject
{
    private readonly PanelDefinition _definition;
    private readonly PanelZooms _zooms;
    private readonly Action<string>? _close;

    public PanelViewModel(PanelDefinition definition, Localizer localizer, PanelZooms? zooms = null, Action<string>? close = null)
    {
        _definition = definition;
        _close = close;
        _zooms = zooms ?? new PanelZooms();
        Title = new MessageText(localizer, new Message(definition.TitleKey));
        _notifiedZoom = _zooms.Get(ZoomId);
        _zooms.Changed += (_, _) => OnZoomChanged();
    }

    public string Id => _definition.Id;

    private string ZoomId => _definition.ZoomId ?? _definition.Id;

    /// <summary>The tab's title, re-translated when the language changes.</summary>
    public MessageText Title { get; }

    /// <summary>What the panel shows, such as the Inventory's view model; <see langword="null"/> for a panel still empty.</summary>
    public object? Content { get; internal set; }

    /// <summary>Whether its drawer shows it.</summary>
    [ObservableProperty]
    public partial bool IsActive { get; internal set; }

    /// <summary>Whether it is the active panel (<see cref="DrawersViewModel.ActivePanel"/>), which the view frames in the accent.</summary>
    [ObservableProperty]
    public partial bool IsActivePanel { get; internal set; }

    /// <summary>The tab's "×": closes the panel, which stays closed until the player reopens it or an action needs it.</summary>
    [RelayCommand]
    private void Close() => _close?.Invoke(Id);

    /// <summary>
    /// How many times the panel was highlighted (chosen in the View menu while open): the view makes its tab blink briefly
    /// each time it grows, so no timer lives in the view model.
    /// </summary>
    [ObservableProperty]
    public partial int BlinkCount { get; internal set; }

    /// <summary>The panel's Zoom in percent, from 50 to 200; the player's, so every career shows it the same.</summary>
    public int Zoom
    {
        get => _zooms.Get(ZoomId);
        set => _zooms.Set(ZoomId, value);
    }

    /// <summary>The factor the view scales the panel's content by: <see cref="Zoom"/> over 100.</summary>
    public double ZoomScale => Drawers.Zoom.Scale(Zoom);

    public void ZoomIn() => Zoom = Drawers.Zoom.In(Zoom);

    public void ZoomOut() => Zoom = Drawers.Zoom.Out(Zoom);

    public void ResetZoom() => Zoom = Drawers.Zoom.Default;

    private int _notifiedZoom;

    private void OnZoomChanged()
    {
        var zoom = Zoom;
        if (zoom == _notifiedZoom)
            return;

        _notifiedZoom = zoom;
        OnPropertyChanged(nameof(Zoom));
        OnPropertyChanged(nameof(ZoomScale));
    }
}
