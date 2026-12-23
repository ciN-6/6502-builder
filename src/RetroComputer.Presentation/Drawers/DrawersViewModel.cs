using System.Collections.ObjectModel;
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
    private readonly HashSet<string> _available = new(StringComparer.Ordinal);
    private readonly List<string> _closed = [];
    private readonly DynamicPanels? _dynamic;
    private string? _lastDatasheet;
    private TabGroupViewModel? _lastDatasheetGroup;

    /// <param name="localizer">Translates the tabs' titles.</param>
    /// <param name="panels">Every panel the game knows.</param>
    /// <param name="layout">
    /// Where the panels sat, as saved with the career; a new career passes none and starts from the default.
    /// A panel id the game no longer knows is dropped, and a known panel the layout lacks goes to its default
    /// drawer.
    /// </param>
    /// <param name="zooms">The player's Zoom of every panel; a fresh one, with every panel at 100%, unless given.</param>
    /// <param name="dynamic">
    /// The panels made as the game runs, such as the Datasheets: those the layout holds are shown at once, and an id it cannot
    /// define, a part whose mod has vanished, is dropped.
    /// </param>
    public DrawersViewModel(
        Localizer localizer, IReadOnlyList<PanelDefinition> panels, DrawerLayout? layout = null, PanelZooms? zooms = null, DynamicPanels? dynamic = null)
    {
        _dynamic = dynamic;
        _zooms = zooms ?? new PanelZooms();
        _localizer = localizer;
        _panels = panels;
        foreach (var panel in panels)
            _known[panel.Id] = panel;

        if (layout is not null)
            _closed.AddRange(layout.ClosedPanels.Where(id => _known.ContainsKey(id)).Distinct(StringComparer.Ordinal));

        var kept = new List<PanelDefinition>();
        if (dynamic is not null && layout is not null)
        {
            foreach (var id in layout.Drawers.SelectMany(drawer => drawer.Groups).SelectMany(group => group.Panels).Distinct(StringComparer.Ordinal))
            {
                if (!_known.ContainsKey(id) && dynamic.Define(id) is { } definition)
                {
                    _known[id] = definition;
                    kept.Add(definition);
                }
            }
        }

        var arrangement = Arrange([.. panels, .. kept], layout ?? DefaultDrawerLayout.Of(panels));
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
        foreach (var definition in kept)
            ShowPanel(definition.Id);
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
        var rearranged = new DrawersViewModel(_localizer, _panels, layout, _zooms, _dynamic);
        foreach (var (id, content) in _contents)
            rearranged.SetPanelContent(id, content);
        foreach (var id in _available)
            rearranged._available.Add(id);
        foreach (var id in _shown.Keys)
        {
            if (rearranged.Knows(id) && !rearranged._closed.Contains(id))
                rearranged.ShowPanel(id);
        }

        rearranged.RefreshMenu();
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

        var panel = new PanelViewModel(definition, _localizer, _zooms, ClosePanel) { Content = _contents.GetValueOrDefault(id) ?? _dynamic?.ContentOf(id) };
        _shown[id] = panel;
        Holding(id).Show(panel);
        RefreshMenu();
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
        RefreshMenu();
    }

    /// <summary>
    /// Brings a panel to the front, at the player's explicit request: shown if it was not, the tab shown in the drawer
    /// that holds it, which opens.
    /// </summary>
    public void OpenPanel(string id)
    {
        if (_closed.Remove(id))
            LayoutChanged?.Invoke(this, EventArgs.Empty);
        ShowPanel(id);
        var drawer = Holding(id);
        drawer.Activate(id);
        drawer.IsOpen = true;
    }

    /// <summary>
    /// The ids of the panels the player closed, in the order they were closed. A panel closed stays so, after the career is
    /// loaded again too, until <see cref="OpenPanel"/> reopens it; saved with the layout.
    /// </summary>
    public IReadOnlyList<string> ClosedPanels => _closed;

    /// <summary>
    /// A panel becomes available: a tech opens it or a part makes it useful. It appears by itself, in the drawer the layout
    /// places it in, unless the player closed it before: a panel opens on its own the first time only.
    /// </summary>
    public void MakeAvailable(string id)
    {
        if (!_known.ContainsKey(id))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));

        var added = _available.Add(id);
        if (!_closed.Contains(id))
            ShowPanel(id);
        if (added)
            RefreshMenu();
    }

    /// <summary>
    /// A panel stops being available, as an instrument's face once no copy is placed: its tab goes and the View menu no longer
    /// lists it. Whether the player closed it is kept.
    /// </summary>
    public void MakeUnavailable(string id)
    {
        if (!_known.ContainsKey(id))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));

        HidePanel(id);
        if (_available.Remove(id))
            RefreshMenu();
    }

    /// <summary>
    /// The player closes a panel from its tab: it goes, the drawer keeps its place for it, and it stays closed until
    /// <see cref="OpenPanel"/> or the View menu reopens it.
    /// </summary>
    public void ClosePanel(string id)
    {
        if (!_known.ContainsKey(id))
            throw new ArgumentException($"No panel has the id '{id}'.", nameof(id));

        if (CorePanels.PartOfDatasheet(id) is not null)
        {
            CloseDatasheet(id);
            return;
        }

        if (!_closed.Contains(id))
            _closed.Add(id);
        HidePanel(id);
        RefreshActivePanel();
        RefreshMenu();
        LayoutChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Brings an open panel to the player's eye: its drawer opens if folded, its tab comes to the front, it becomes the active
    /// panel and its tab blinks (<see cref="PanelViewModel.BlinkCount"/>).
    /// </summary>
    public void Highlight(string id)
    {
        OpenPanel(id);
        Activate(id);
        _shown[id].BlinkCount++;
    }

    /// <summary>The ids of the parts whose Datasheet is open, in the order the panels were opened.</summary>
    public IReadOnlyList<string> OpenDatasheets =>
        [.. _shown.Keys.Select(CorePanels.PartOfDatasheet).OfType<string>()];

    /// <summary>The Datasheets open changed: one was opened or closed. The Datasheet menu ticks them.</summary>
    public event EventHandler? DatasheetsChanged;

    /// <summary>
    /// Opens the Datasheet of a part, from the Datasheet menu, a part wherever it appears or a reference: a part has one panel
    /// at most, so an open one is highlighted. A new one appears in the tab group of the last Datasheet used, else in the first
    /// group of its default drawer, and becomes the active panel.
    /// </summary>
    /// <returns>Whether the part has a Datasheet to open; false when no mod gives it (any more).</returns>
    public bool OpenDatasheet(string partId)
    {
        var id = CorePanels.DatasheetOf(partId);
        if (_shown.ContainsKey(id))
        {
            Highlight(id);
            return true;
        }

        if (_dynamic?.Define(id) is not { } definition)
            return false;

        _known[id] = definition;
        LastDatasheetGroup()?.Append(id, null);
        if (!All.Any(drawer => drawer.Holds(id)))
            this[definition.DefaultDrawer].Append(id, null);
        ShowPanel(id);
        OpenPanel(id);
        Activate(id);
        DatasheetsChanged?.Invoke(this, EventArgs.Empty);
        LayoutChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private TabGroupViewModel? LastDatasheetGroup()
    {
        if (_lastDatasheet is { } last && _shown.ContainsKey(last))
            return Holding(last).GroupHolding(last);
        return _lastDatasheetGroup is { } group && All.Any(drawer => drawer.Groups.Contains(group)) ? group : null;
    }

    /// <summary>A Datasheet closed from its tab goes for good, with its place: reopened, it is a new panel.</summary>
    private void CloseDatasheet(string id)
    {
        if (_shown.ContainsKey(id))
        {
            var drawer = Holding(id);
            var group = drawer.GroupHolding(id);
            var wasLast = _lastDatasheet == id;
            HidePanel(id);
            group.Remove(id);
            drawer.RemoveGroupIfEmpty(group);
            if (wasLast)
            {
                _lastDatasheet = null;
                _lastDatasheetGroup = drawer.Groups.Contains(group) ? group : null;
            }
        }

        _known.Remove(id);
        RefreshActivePanel();
        DatasheetsChanged?.Invoke(this, EventArgs.Empty);
        LayoutChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The available panels, in the order of the panels the game knows: the lines of the View menu.</summary>
    public ObservableCollection<ViewMenuItem> ViewMenu { get; } = [];

    private void ChooseFromMenu(string id)
    {
        if (_shown.ContainsKey(id))
        {
            Highlight(id);
            return;
        }

        OpenPanel(id);
        Activate(id);
    }

    private void RefreshMenu()
    {
        var wanted = _panels.Where(panel => _available.Contains(panel.Id)).ToList();
        if (wanted.Count == ViewMenu.Count && wanted.Select(panel => panel.Id).SequenceEqual(ViewMenu.Select(item => item.Id)))
        {
            foreach (var item in ViewMenu)
                item.IsOpen = _shown.ContainsKey(item.Id);
            return;
        }

        foreach (var item in ViewMenu)
            item.Dispose();
        ViewMenu.Clear();
        foreach (var panel in wanted)
            ViewMenu.Add(new ViewMenuItem(panel, _localizer, _shown.ContainsKey(panel.Id), ChooseFromMenu));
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
        if (id is not null && CorePanels.PartOfDatasheet(id) is not null && _shown.ContainsKey(id))
            _lastDatasheet = id;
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
        {
            now.IsActivePanel = true;
            if (CorePanels.PartOfDatasheet(now.Id) is not null)
                _lastDatasheet = now.Id;
        }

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
    public DrawerLayout ToLayout() => new([.. All.Select(drawer => drawer.ToState())]) { ClosedPanels = [.. _closed] };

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
