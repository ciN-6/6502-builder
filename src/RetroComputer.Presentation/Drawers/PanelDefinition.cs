using RetroComputer.Game.Drawers;

namespace RetroComputer.Presentation.Drawers;

/// <summary>
/// A panel a drawer can hold as a tab: a panel of the desktop, or the enlarged face of an instrument or
/// of the programmer.
/// </summary>
/// <param name="Id">
/// Stable: the career saves the layout under it, so renaming it ships with a migration (ADR-0005, ADR-0011).
/// </param>
/// <param name="TitleKey">The key of the tab's title.</param>
/// <param name="DefaultDrawer">The drawer it sits in until the player moves it.</param>
/// <param name="ZoomId">The id its Zoom is kept under when several panels share one, as the Datasheets do; its own id when none.</param>
public sealed record PanelDefinition(string Id, string TitleKey, DrawerSide DefaultDrawer, string? ZoomId = null);
