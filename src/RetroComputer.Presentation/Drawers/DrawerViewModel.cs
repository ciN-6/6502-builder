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
    internal DrawerViewModel(DrawerState state)
    {
        Side = state.Side;
        Groups = [.. state.Groups.Select(group => new TabGroupViewModel(group))];
        foreach (var group in Groups)
            group.PropertyChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(ActiveTab));
                OnPropertyChanged(nameof(IsExpanded));
            };
        IsOpen = state.IsOpen;
        Size = Math.Clamp(state.Size, DrawerLayout.MinimumSize, DrawerLayout.MaximumSize);
    }

    public DrawerSide Side { get; }

    /// <summary>Its tab groups, in order along its edge: at least one.</summary>
    public IReadOnlyList<TabGroupViewModel> Groups { get; }

    /// <summary>The panels shown by its first group, in tab order (the only group until a drawer can hold several).</summary>
    public ObservableCollection<PanelViewModel> Tabs => Groups[0].Tabs;

    /// <summary>The tab its first group shows.</summary>
    public PanelViewModel? ActiveTab => Groups[0].ActiveTab;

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

    internal bool Holds(string id) => Groups.Any(group => group.Holds(id));

    internal DrawerState ToState() => new(Side, [.. Groups.Select(group => group.ToState())], IsOpen, Size);

    /// <summary>Adds a panel at the end of the tabs of its first group; <paramref name="shown"/> is null while it is not shown yet.</summary>
    internal void Append(string id, PanelViewModel? shown) => Groups[0].Append(id, shown);

    internal void Show(PanelViewModel panel) => GroupHolding(panel.Id).Show(panel);

    internal void Hide(string id) => GroupHolding(id).Hide(id);

    internal void Remove(string id) => GroupHolding(id).Remove(id);

    internal void Activate(string id) => GroupHolding(id).Activate(id);

    private TabGroupViewModel GroupHolding(string id) => Groups.First(group => group.Holds(id));
}
