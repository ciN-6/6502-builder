namespace RetroComputer.Game.Drawers;

/// <summary>
/// Where the panels of a career's drawers sit: for each drawer, its panels in tab order, the active tab,
/// folded or open, and its size. It is part of the career (ADR-0011), saved in <c>career.json</c>; panels
/// are named by their stable ids, which the view knows and the rules layer only keeps.
/// </summary>
public sealed record DrawerLayout(IReadOnlyList<DrawerState> Drawers)
{
    /// <summary>The narrowest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MinimumSize = 120;

    /// <summary>The widest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MaximumSize = 1200;
}

/// <summary>One drawer of a <see cref="DrawerLayout"/>.</summary>
/// <param name="Side">The edge it sits on.</param>
/// <param name="Panels">The ids of the panels it holds, in tab order, shown or not yet.</param>
/// <param name="ActivePanel">The id of the tab it shows, if any.</param>
/// <param name="IsOpen">Open, or folded down to its tabs.</param>
/// <param name="Size">Its open body's width (left, right) or height (top, bottom).</param>
public sealed record DrawerState(DrawerSide Side, IReadOnlyList<string> Panels, string? ActivePanel, bool IsOpen, double Size);
