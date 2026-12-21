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
            Watch(group);
        IsOpen = state.IsOpen;
        Size = Math.Clamp(state.Size, DrawerLayout.MinimumSize, DrawerLayout.MaximumSize);
    }

    public DrawerSide Side { get; }

    /// <summary>Its tab groups, in order along its edge: at least one.</summary>
    public ObservableCollection<TabGroupViewModel> Groups { get; }

    /// <summary>The panels shown by its first group, in tab order.</summary>
    public ObservableCollection<PanelViewModel> Tabs => Groups[0].Tabs;

    /// <summary>The tab the first of its groups with a tab shows.</summary>
    public PanelViewModel? ActiveTab => Groups.Select(group => group.ActiveTab).FirstOrDefault(tab => tab is not null);

    /// <summary>
    /// Its length along its edge, in device-independent pixels, as the view lays it out: the height of a left or right
    /// drawer, the width of a top or bottom one. It bounds how many groups fit (see <see cref="DrawerLayout.MinimumSize"/>);
    /// unknown (no limit) until the view sets it.
    /// </summary>
    public double Length { get; set; } = double.PositiveInfinity;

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
        if (IsOpen && Groups.Any(group => group.ActiveTab == tab))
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

    /// <summary>
    /// The handle between group <paramref name="index"/> and the next one dragged to <paramref name="position"/>, as a
    /// fraction of the drawer's length (shares sum to 1): one group grows and the other shrinks by the same share.
    /// The handle stops where either group would get shorter than <see cref="DrawerLayout.MinimumSize"/>.
    /// </summary>
    public void MoveGroupHandle(int index, double position)
    {
        if (index < 0 || index + 1 >= Groups.Count)
            return;

        var total = Groups.Sum(group => group.Share);
        var before = Groups.Take(index).Sum(group => group.Share) / total;
        var pair = (Groups[index].Share + Groups[index + 1].Share) / total;
        var minimum = double.IsInfinity(Length) ? 0 : Math.Min(DrawerLayout.MinimumSize / Length, pair / 2);
        var first = Math.Clamp(position - before, minimum, pair - minimum);
        Groups[index].Share = first * total;
        Groups[index + 1].Share = (pair - first) * total;
    }

    internal bool Holds(string id) => Groups.Any(group => group.Holds(id));

    internal DrawerState ToState() => new(Side, [.. Groups.Select(group => group.ToState())], IsOpen, Size);

    /// <summary>Adds a panel at the end of the tabs of its first group; <paramref name="shown"/> is null while it is not shown yet.</summary>
    internal void Append(string id, PanelViewModel? shown) => Groups[0].Append(id, shown);

    internal void Show(PanelViewModel panel) => GroupHolding(panel.Id).Show(panel);

    internal void Hide(string id) => GroupHolding(id).Hide(id);

    internal void Remove(string id) => GroupHolding(id).Remove(id);

    internal void Activate(string id) => GroupHolding(id).Activate(id);

    internal TabGroupViewModel GroupHolding(string id) => Groups.First(group => group.Holds(id));

    /// <summary>
    /// Whether a tab group made at <paramref name="end"/> for panel <paramref name="id"/> would leave every group at
    /// least <see cref="DrawerLayout.MinimumSize"/> long along the edge. A panel that is the only one of its group in
    /// this drawer empties that group, which disappears.
    /// </summary>
    internal bool CanAddGroup(string id, DrawerEnd end)
    {
        var shares = Groups.Select(group => group.Share).ToList();
        var index = Groups.ToList().FindIndex(group => group.Holds(id));
        var source = index >= 0 ? Groups[index] : null;
        InsertShare(shares, end);
        if (source is not null && source.PlacedCount == 1)
            RemoveShare(shares, end == DrawerEnd.Start ? index + 1 : index);
        return shares.Min() * Length >= DrawerLayout.MinimumSize;
    }

    /// <summary>Adds an empty group at <paramref name="end"/>, with an equal share of the drawer.</summary>
    internal TabGroupViewModel AddGroup(DrawerEnd end)
    {
        var shares = Groups.Select(group => group.Share).ToList();
        InsertShare(shares, end);
        var group = new TabGroupViewModel(new TabGroupState([], null, 1));
        Watch(group);
        Groups.Insert(end == DrawerEnd.Start ? 0 : Groups.Count, group);
        ApplyShares(shares);
        Changed();
        return group;
    }

    /// <summary>Drops a group left without a panel, its neighbours taking its share; the only group stays.</summary>
    internal void RemoveGroupIfEmpty(TabGroupViewModel group)
    {
        if (!group.IsEmpty || Groups.Count < 2 || !Groups.Contains(group))
            return;

        var shares = Groups.Select(other => other.Share).ToList();
        RemoveShare(shares, Groups.IndexOf(group));
        Groups.Remove(group);
        ApplyShares(shares);
        Changed();
    }

    /// <summary>A new group takes an equal share, 1 / (n + 1), and the others shrink to leave it room.</summary>
    private static void InsertShare(List<double> shares, DrawerEnd end)
    {
        var count = shares.Count;
        for (var i = 0; i < count; i++)
            shares[i] = shares[i] * count / (count + 1);
        shares.Insert(end == DrawerEnd.Start ? 0 : count, 1.0 / (count + 1));
    }

    /// <summary>The neighbours of the removed share take it, half each, or all of it for the one at an end.</summary>
    private static void RemoveShare(List<double> shares, int index)
    {
        var freed = shares[index];
        shares.RemoveAt(index);
        var before = index - 1;
        if (before >= 0 && index < shares.Count)
        {
            shares[before] += freed / 2;
            shares[index] += freed / 2;
        }
        else if (before >= 0)
        {
            shares[before] += freed;
        }
        else if (shares.Count > 0)
        {
            shares[0] += freed;
        }
    }

    private void ApplyShares(List<double> shares)
    {
        for (var i = 0; i < shares.Count; i++)
            Groups[i].Share = shares[i];
    }

    /// <summary>Raised when a group's share changes, as when a handle is dragged: the view lays its groups out again.</summary>
    public event EventHandler? SharesChanged;

    private void Watch(TabGroupViewModel group) =>
        group.PropertyChanged += (_, e) =>
        {
            Changed();
            if (e.PropertyName == nameof(TabGroupViewModel.Share))
                SharesChanged?.Invoke(this, EventArgs.Empty);
        };

    private void Changed()
    {
        OnPropertyChanged(nameof(ActiveTab));
        OnPropertyChanged(nameof(IsExpanded));
    }
}
