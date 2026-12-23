using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game.Drawers;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// The four drawers around the workbench (ADR-0011) and the panels they hold. A panel appears only once
/// <see cref="ShowPanel"/> is called for it, in the drawer the layout places it in.
/// </summary>
public sealed class DrawersViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly PanelZooms _zooms;
    private readonly IReadOnlyList<PanelDefinition> _panels;
    private readonly Dictionary<string, PanelDefinition> _known = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PanelViewModel> _shown = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object> _contents = new(StringComparer.Ordinal);

    /// <param name="localizer">Translates the tabs' titles.</param>
    /// <param name="panels">Every panel the game knows.</param>
    /// <param name="layout">
    /// Where the panels sat, as saved with the career; a new career passes none and starts from the default.
    /// A panel id the game no longer knows is dropped, and a known panel the layout lacks goes to its default
    /// drawer.
    /// </param>
    /// <param name="zooms">The player's Zoom of every panel; a fresh one, with every panel at 100%, unless given.</param>
    public DrawersViewModel(Localizer localizer, IReadOnlyList<PanelDefinition> panels, DrawerLayout? layout = null, PanelZooms? zooms = null)
    {
        _zooms = zooms ?? new PanelZooms();
        _localizer = localizer;
        _panels = panels;
        foreach (var panel in panels)
            _known[panel.Id] = panel;

        var arrangement = Arrange(panels, layout ?? DefaultDrawerLayout.Of(panels));
        Left = new DrawerViewModel(arrangement[DrawerSide.Left]);
        Right = new DrawerViewModel(arrangement[DrawerSide.Right]);
        Top = new DrawerViewModel(arrangement[DrawerSide.Top]);
        Bottom = new DrawerViewModel(arrangement[DrawerSide.Bottom]);
        All = [Left, Right, Top, Bottom];
        foreach (var drawer in All)
            drawer.PropertyChanged += (_, _) =>
            {
                LayoutChanged?.Invoke(this, EventArgs.Empty);
                RefreshActivePanel();
            };
    }

    /// <summary>
    /// The layout changed, by the player or by a panel shown: a panel moved, a tab chosen, a drawer folded, opened
    /// or resized. The career saves it.
    /// </summary>
    public event EventHandler? LayoutChanged;

    /// <summary>
    /// The same drawers rearranged after <paramref name="layout"/>, as a saved career brings it back: the panels
    /// shown here are shown there, with the same contents.
    /// </summary>
    public DrawersViewModel Rearranged(DrawerLayout layout)
    {
        var rearranged = new DrawersViewModel(_localizer, _panels, layout, _zooms);
        foreach (var (id, content) in _contents)
            rearranged.SetPanelContent(id, content);
        foreach (var id in _shown.Keys)
            rearranged.ShowPanel(id);
        return rearranged;
    }

    public DrawerViewModel Left { get; }
    public DrawerViewModel Right { get; }
    public DrawerViewModel Top { get; }
    public DrawerViewModel Bottom { get; }

    /// <summary>The four drawers: left, right, top, bottom.</summary>
    public IReadOnlyList<DrawerViewModel> All { get; }

    public DrawerViewModel this[DrawerSide side] => side switch
    {
        DrawerSide.Left => Left,
        DrawerSide.Right => Right,
        DrawerSide.Top => Top,
        _ => Bottom,
    };

    /// <summary>
    /// Shows a panel, once a tech opens it or a part makes it useful: in its default drawer, unless the player
    /// has already put it elsewhere. Showing a panel already shown does nothing.
    /// </summary>
    public void ShowPanel(string id)
    {
        if (!_known.TryGetValue(id, out var definition))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));
        if (_shown.ContainsKey(id))
            return;

        var panel = new PanelViewModel(definition, _localizer, _zooms) { Content = _contents.GetValueOrDefault(id) };
        _shown[id] = panel;
        Holding(id).Show(panel);
    }

    /// <summary>
    /// Removes a panel from its drawer, once nothing makes it useful: the tab goes, and the drawer keeps its place
    /// among the others, so that <see cref="ShowPanel"/> brings it back where the player left it. A panel not
    /// shown stays as it is.
    /// </summary>
    public void HidePanel(string id)
    {
        if (!_known.ContainsKey(id))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));
        if (!_shown.Remove(id))
            return;

        Holding(id).Hide(id);
    }

    /// <summary>
    /// Brings a panel to the front, at the player's explicit request: shown if it was not, the tab shown in the drawer
    /// that holds it, which opens.
    /// </summary>
    public void OpenPanel(string id)
    {
        ShowPanel(id);
        var drawer = Holding(id);
        drawer.Activate(id);
        drawer.IsOpen = true;
    }

    private string? _activeId;

    /// <summary>
    /// The active panel: the panel the player last clicked or typed in, which the shortcuts that belong to a panel act on.
    /// <see langword="null"/> when none was, when the player clicked the workbench since, or when its tab is no longer
    /// shown (another tab in front, its drawer folded, the panel removed). Never saved.
    /// </summary>
    public PanelViewModel? ActivePanel =>
        _activeId is not null && _shown.TryGetValue(_activeId, out var panel) && panel.IsActive
        && All.Any(drawer => drawer.IsExpanded && drawer.Groups.Any(group => group.ActiveTab == panel))
            ? panel
            : null;

    /// <summary>Makes the panel with this id the active one; <see langword="null"/> leaves none, as a click on the workbench does.</summary>
    public void Activate(string? id)
    {
        _activeId = id;
        RefreshActivePanel();
    }

    private PanelViewModel? _announcedActive;

    /// <summary>Tells the view when <see cref="ActivePanel"/> became another panel, or none: it frames the panel in the accent.</summary>
    private void RefreshActivePanel()
    {
        var now = ActivePanel;
        if (now == _announcedActive)
            return;

        if (_announcedActive is not null)
            _announcedActive.IsActivePanel = false;
        _announcedActive = now;
        if (now is not null)
            now.IsActivePanel = true;
        OnPropertyChanged(nameof(ActivePanel));
    }

    /// <summary>Whether the game knows a panel with this id.</summary>
    public bool Knows(string id) => _known.ContainsKey(id);

    /// <summary>What a panel shows, such as the Inventory's view model, now or once it is shown.</summary>
    public void SetPanelContent(string id, object content)
    {
        if (!_known.ContainsKey(id))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));

        _contents[id] = content;
        if (_shown.TryGetValue(id, out var panel))
            panel.Content = content;
    }

    /// <summary>
    /// A tab dropped on a drawer: the panel moves to the end of that drawer's first group, which opens on it. Dropped
    /// on the group that already holds it, it only becomes the tab shown.
    /// </summary>
    public void MovePanel(string id, DrawerSide to) => MovePanel(id, this[to].Groups[0]);

    /// <summary>
    /// A tab dropped on the tab bar of a group: the panel moves to the end of its tabs, and the drawer opens on it.
    /// A group left without a tab disappears, its neighbours taking its share.
    /// </summary>
    public void MovePanel(string id, TabGroupViewModel to)
    {
        if (!_known.ContainsKey(id))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));

        var targetDrawer = All.First(drawer => drawer.Groups.Contains(to));
        var sourceDrawer = Holding(id);
        var source = sourceDrawer.GroupHolding(id);
        if (source != to)
        {
            source.Remove(id);
            to.Append(id, _shown.GetValueOrDefault(id));
            sourceDrawer.RemoveGroupIfEmpty(source);
        }

        to.Activate(id);
        targetDrawer.IsOpen = true;
    }

    /// <summary>
    /// A tab dropped on an end of a drawer's body: the panel goes to a new group made there, which shows it, and
    /// the drawer opens. Refused, with nothing changed, when a group would go under
    /// <see cref="DrawerLayout.MinimumSize"/> (see <see cref="CanMovePanel"/>).
    /// </summary>
    /// <returns>Whether the group was made.</returns>
    public bool MovePanel(string id, DrawerSide drawer, DrawerEnd end)
    {
        if (!CanMovePanel(id, drawer, end))
            return false;

        var target = this[drawer];
        var sourceDrawer = Holding(id);
        var source = sourceDrawer.GroupHolding(id);
        source.Remove(id);
        var group = target.AddGroup(end);
        group.Append(id, _shown.GetValueOrDefault(id));
        sourceDrawer.RemoveGroupIfEmpty(source);
        group.Activate(id);
        target.IsOpen = true;
        return true;
    }

    /// <summary>
    /// Whether <see cref="MovePanel(string, DrawerSide, DrawerEnd)"/> would make its group: false when a group of the
    /// drawer would then be shorter than <see cref="DrawerLayout.MinimumSize"/>, which is when the drop zone stays dark.
    /// </summary>
    public bool CanMovePanel(string id, DrawerSide drawer, DrawerEnd end)
    {
        if (!_known.ContainsKey(id))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));

        return this[drawer].CanAddGroup(id, end);
    }

    /// <summary>The layout as it stands, to save with the career.</summary>
    public DrawerLayout ToLayout() => new([.. All.Select(drawer => drawer.ToState())]);

    private DrawerViewModel Holding(string id) => All.First(drawer => drawer.Holds(id));

    /// <summary>
    /// The layout cleaned up against the panels the game knows: unknown and repeated ids dropped, missing
    /// panels added to their default drawer, missing drawers taken from the default.
    /// </summary>
    private static Dictionary<DrawerSide, DrawerState> Arrange(IReadOnlyList<PanelDefinition> panels, DrawerLayout layout)
    {
        var known = panels.Select(panel => panel.Id).ToHashSet(StringComparer.Ordinal);
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var defaults = DefaultDrawerLayout.Of(panels).Drawers.ToDictionary(state => state.Side);
        var states = new Dictionary<DrawerSide, DrawerState>();

        foreach (var side in Enum.GetValues<DrawerSide>())
        {
            var state = layout.Drawers.FirstOrDefault(drawer => drawer.Side == side) ?? defaults[side] with { Groups = [] };
            var groups = new List<TabGroupState>();
            foreach (var group in state.Groups)
            {
                var ids = group.Panels.Where(id => known.Contains(id) && placed.Add(id)).ToList();
                if (ids.Count > 0 || state.Groups.Count == 1)
                    groups.Add(group with { Panels = ids });
            }

            if (groups.Count == 0)
                groups.Add(new TabGroupState([], null, 1));
            states[side] = state with { Groups = Proportioned(groups) };
        }

        foreach (var panel in panels)
        {
            if (placed.Add(panel.Id))
            {
                var state = states[panel.DefaultDrawer];
                var first = state.Groups[0];
                states[panel.DefaultDrawer] = state with { Groups = [first with { Panels = [.. first.Panels, panel.Id] }, .. state.Groups.Skip(1)] };
            }
        }

        return states;
    }

    /// <summary>The groups with their shares as proportions of one; a share that is not a positive number becomes an equal one.</summary>
    private static List<TabGroupState> Proportioned(List<TabGroupState> groups)
    {
        var valid = groups.All(group => double.IsFinite(group.Share) && group.Share > 0);
        var weights = groups.Select(group => valid ? group.Share : 1).ToArray();
        var total = weights.Sum();
        return [.. groups.Select((group, index) => group with { Share = weights[index] / total })];
    }
}
