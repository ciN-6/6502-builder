using RetroComputer.Game.Drawers;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// One tab group of a drawer (ADR-0015): the panels it holds as tabs, the one it shows, and its share of the
/// drawer. It holds the panels not shown yet too, so that each one appears where the player left it.
/// </summary>
public sealed partial class TabGroupViewModel : ObservableObject
{
    private readonly List<string> _placed;
    private string? _activeId;

    internal TabGroupViewModel(TabGroupState state)
    {
        _placed = [.. state.Panels];
        _activeId = state.ActivePanel;
        Share = state.Share;
    }

    /// <summary>The panels shown, in tab order.</summary>
    public ObservableCollection<PanelViewModel> Tabs { get; } = [];

    /// <summary>The tab it shows: the last one chosen if it is shown, else its first tab.</summary>
    public PanelViewModel? ActiveTab
    {
        get
        {
            foreach (var tab in Tabs)
            {
                if (tab.Id == _activeId)
                    return tab;
            }

            return Tabs.Count > 0 ? Tabs[0] : null;
        }
    }

    /// <summary>
    /// Its proportion of the drawer's length along its edge; only its ratio to the other groups' shares matters.
    /// </summary>
    [ObservableProperty]
    public partial double Share { get; internal set; }

    internal bool Holds(string id) => _placed.Contains(id);

    /// <summary>Whether it holds no panel at all, shown or not yet.</summary>
    internal int PlacedCount => _placed.Count;

    internal bool IsEmpty => _placed.Count == 0;

    internal TabGroupState ToState()
    {
        var active = _activeId is not null && _placed.Contains(_activeId) ? _activeId : ActiveTab?.Id;
        return new TabGroupState([.. _placed], active, Share);
    }

    /// <summary>Adds a panel at the end of its tabs; <paramref name="shown"/> is null while it is not shown yet.</summary>
    internal void Append(string id, PanelViewModel? shown)
    {
        _placed.Add(id);
        if (shown is not null)
            Tabs.Add(shown);
        Changed();
    }

    /// <summary>Shows a panel it holds, among its tabs in the order it holds them.</summary>
    internal void Show(PanelViewModel panel)
    {
        var index = 0;
        foreach (var id in _placed)
        {
            if (id == panel.Id)
                break;
            if (Tabs.Any(tab => tab.Id == id))
                index++;
        }

        Tabs.Insert(index, panel);
        Changed();
    }

    /// <summary>Takes a panel's tab away but keeps its place among the panels it holds, and shows another tab if it was the one shown.</summary>
    internal void Hide(string id)
    {
        var tab = Tabs.FirstOrDefault(tab => tab.Id == id);
        if (tab is not null)
            Tabs.Remove(tab);
        if (_activeId == id)
            _activeId = null;
        Changed();
    }

    internal void Remove(string id)
    {
        _placed.Remove(id);
        Hide(id);
    }

    internal void Activate(string id)
    {
        _activeId = id;
        Changed();
    }

    /// <summary>Zooms the active tab in one step; nothing without a tab.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    public void ZoomIn() => ActiveTab?.ZoomIn();

    /// <summary>Zooms the active tab out one step; nothing without a tab.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    public void ZoomOut() => ActiveTab?.ZoomOut();

    /// <summary>Puts the active tab back to 100%; nothing without a tab.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    public void ResetZoom() => ActiveTab?.ResetZoom();

    /// <summary>The active tab's Zoom in percent; 100 without a tab.</summary>
    public int ActiveZoom => ActiveTab?.Zoom ?? Zoom.Default;

    /// <summary>The active tab's Zoom as text, such as <c>150%</c>.</summary>
    public string ActiveZoomText => FormattableString.Invariant($"{ActiveZoom}%");

    public bool CanZoomIn => ActiveZoom < Zoom.Maximum;

    public bool CanZoomOut => ActiveZoom > Zoom.Minimum;

    private PanelViewModel? _watched;

    private void Changed()
    {
        var active = ActiveTab;
        foreach (var tab in Tabs)
            tab.IsActive = tab == active;
        OnPropertyChanged(nameof(ActiveTab));
        Watch(active);
        NotifyZoom();
    }

    private void Watch(PanelViewModel? active)
    {
        if (_watched == active)
            return;

        if (_watched is not null)
            _watched.PropertyChanged -= OnActiveTabChanged;
        _watched = active;
        if (active is not null)
            active.PropertyChanged += OnActiveTabChanged;
    }

    private void OnActiveTabChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PanelViewModel.Zoom))
            NotifyZoom();
    }

    private void NotifyZoom()
    {
        OnPropertyChanged(nameof(ActiveZoom));
        OnPropertyChanged(nameof(ActiveZoomText));
        OnPropertyChanged(nameof(CanZoomIn));
        OnPropertyChanged(nameof(CanZoomOut));
    }
}
