using RetroComputer.Game.Drawers;

namespace RetroComputer.Presentation.Drawers;

/// <summary>The arrangement a new career starts from.</summary>
public static class DefaultDrawerLayout
{
    /// <summary>
    /// Every panel in its default drawer, one tab group per drawer with its first panel active, every drawer open except the
    /// top one.
    /// </summary>
    public static DrawerLayout Of(IReadOnlyList<PanelDefinition> panels) =>
        new([
            DefaultState(DrawerSide.Left, panels, isOpen: true, size: 280),
            DefaultState(DrawerSide.Right, panels, isOpen: true, size: 400),
            DefaultState(DrawerSide.Top, panels, isOpen: false, size: 220),
            DefaultState(DrawerSide.Bottom, panels, isOpen: true, size: 180),
        ]);

    private static DrawerState DefaultState(DrawerSide side, IReadOnlyList<PanelDefinition> panels, bool isOpen, double size)
    {
        var ids = panels.Where(panel => panel.DefaultDrawer == side).Select(panel => panel.Id).ToArray();
        return DrawerState.Single(side, ids, ids.FirstOrDefault(), isOpen, size);
    }
}
