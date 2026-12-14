namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// Where the panels sit: for each drawer, its panels in tab order, the active tab, folded or open, and its
/// size. It is part of the career (ADR-0011) and serialises with <c>System.Text.Json</c> as is; panels are
/// named by their stable ids.
/// </summary>
public sealed record DrawerLayout(IReadOnlyList<DrawerState> Drawers)
{
    /// <summary>The narrowest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MinimumSize = 120;

    /// <summary>The widest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MaximumSize = 1200;

    /// <summary>
    /// The arrangement a new career starts from: every panel in its default drawer, the first panel of each
    /// drawer active, every drawer open except the top one.
    /// </summary>
    public static DrawerLayout Default(IReadOnlyList<PanelDefinition> panels) =>
        new([
            DefaultState(DrawerSide.Left, panels, isOpen: true, size: 280),
            DefaultState(DrawerSide.Right, panels, isOpen: true, size: 400),
            DefaultState(DrawerSide.Top, panels, isOpen: false, size: 220),
            DefaultState(DrawerSide.Bottom, panels, isOpen: true, size: 180),
        ]);

    private static DrawerState DefaultState(DrawerSide side, IReadOnlyList<PanelDefinition> panels, bool isOpen, double size)
    {
        var ids = panels.Where(panel => panel.DefaultDrawer == side).Select(panel => panel.Id).ToArray();
        return new DrawerState(side, ids, ids.FirstOrDefault(), isOpen, size);
    }
}

/// <summary>One drawer of a <see cref="DrawerLayout"/>.</summary>
/// <param name="Side">The edge it sits on.</param>
/// <param name="Panels">The ids of the panels it holds, in tab order, shown or not yet.</param>
/// <param name="ActivePanel">The id of the tab it shows, if any.</param>
/// <param name="IsOpen">Open, or folded down to its tabs.</param>
/// <param name="Size">Its open body's width (left, right) or height (top, bottom).</param>
public sealed record DrawerState(DrawerSide Side, IReadOnlyList<string> Panels, string? ActivePanel, bool IsOpen, double Size);
