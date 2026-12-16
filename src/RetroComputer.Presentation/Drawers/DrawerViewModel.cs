using RetroComputer.Game.Drawers;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// One drawer: the panels it holds as tabs, the one it shows, folded or open, and its size. It holds the
/// panels not shown yet too, so that each one appears where the player left it.
/// </summary>
public sealed partial class DrawerViewModel : ObservableObject
{
    private readonly List<string> _placed;
    private string? _activeId;

    internal DrawerViewModel(DrawerState state)
    {
        Side = state.Side;
        _placed = [.. state.Panels];
        _activeId = state.ActivePanel;
        IsOpen = state.IsOpen;
        Size = Math.Clamp(state.Size, DrawerLayout.MinimumSize, DrawerLayout.MaximumSize);
    }

    public DrawerSide Side { get; }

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

    /// <summary>Open, or folded down to its tabs. Its toggle in the top bar sets it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExpanded))]
    public partial bool IsOpen { get; set; }

    /// <summary>Whether its body shows: open, with a tab to show.</summary>
    public bool IsExpanded => IsOpen && ActiveTab is not null;

    /// <summary>Its body's width (left, right) or height (top, bottom), in device-independent pixels.</summary>
    [ObservableProperty]
    public partial double Size { get; private set; }

    /// <summary>A click on a tab: shows it, or folds the drawer when it is the tab already shown.</summary>
    [RelayCommand]
    private void SelectTab(PanelViewModel tab)
    {
        if (IsOpen && ActiveTab == tab)
        {
            IsOpen = false;
            return;
        }

        Activate(tab.Id);
        IsOpen = true;
    }

    /// <summary>Its inner edge dragged: the new size, kept between the smallest and the largest.</summary>
    public void Resize(double size) =>
        Size = Math.Clamp(size, DrawerLayout.MinimumSize, DrawerLayout.MaximumSize);

    internal bool Holds(string id) => _placed.Contains(id);

    internal DrawerState ToState()
    {
        var active = _activeId is not null && _placed.Contains(_activeId) ? _activeId : ActiveTab?.Id;
        return new DrawerState(Side, [.. _placed], active, IsOpen, Size);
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
        var tab = Tabs.FirstOrDefault(tab => tab.Id == id);
        if (tab is not null)
            Tabs.Remove(tab);
        if (_activeId == id)
            _activeId = null;
        Changed();
    }

    internal void Activate(string id)
    {
        _activeId = id;
        Changed();
    }

    private void Changed()
    {
        var active = ActiveTab;
        foreach (var tab in Tabs)
            tab.IsActive = tab == active;
        OnPropertyChanged(nameof(ActiveTab));
        OnPropertyChanged(nameof(IsExpanded));
    }
}
