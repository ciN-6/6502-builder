namespace RetroComputer.Game.Drawers;

/// <summary>
/// Where the panels of a career's drawers sit: for each drawer, its panels in tab order, the active tab,
/// folded or open, and its size. It is part of the career (ADR-0011), saved in <c>career.json</c>; panels
/// are named by their stable ids, which the view knows and the rules layer only keeps.
/// </summary>
public sealed record DrawerLayout(IReadOnlyList<DrawerState> Drawers)
{
    /// <summary>
    /// The ids of the panels the player closed from their tab: they stay closed, after the career is loaded again too, until
    /// the player reopens them or an action needs them. The layout keeps their place in their drawer.
    /// </summary>
    public IReadOnlyList<string> ClosedPanels { get; init; } = [];

    /// <summary>The narrowest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MinimumSize = 120;

    /// <summary>The widest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MaximumSize = 1200;
}

/// <summary>One drawer of a <see cref="DrawerLayout"/> (ADR-0015).</summary>
/// <param name="Side">The edge it sits on.</param>
/// <param name="Groups">Its tab groups, in order along the drawer's edge: at least one.</param>
/// <param name="IsOpen">Open, or folded down to its tabs.</param>
/// <param name="Size">Its open body's width (left, right) or height (top, bottom).</param>
public sealed record DrawerState(DrawerSide Side, IReadOnlyList<TabGroupState> Groups, bool IsOpen, double Size)
{
    /// <summary>A drawer with a single tab group, which is what a new career starts with.</summary>
    public static DrawerState Single(DrawerSide side, IReadOnlyList<string> panels, string? activePanel, bool isOpen, double size) =>
        new(side, [new TabGroupState(panels, activePanel, 1)], isOpen, size);
}

/// <summary>One tab group of a <see cref="DrawerState"/>: panels as tabs, one shown at a time.</summary>
/// <param name="Panels">The ids of the panels it holds, in tab order, shown or not yet.</param>
/// <param name="ActivePanel">The id of the tab it shows, if any.</param>
/// <param name="Share">
/// Its proportion of the drawer's length along its edge. Only the ratios between the groups of a drawer matter;
/// they are never pixels.
/// </param>
public sealed record TabGroupState(IReadOnlyList<string> Panels, string? ActivePanel, double Share);
