namespace RetroComputer.Presentation.Drawers;

/// <summary>An end of a drawer's body along its edge, where a tab dropped makes a new tab group (ADR-0015).</summary>
public enum DrawerEnd
{
    /// <summary>The top of a left or right drawer, the left of a top or bottom one.</summary>
    Start,

    /// <summary>The bottom of a left or right drawer, the right of a top or bottom one.</summary>
    End,
}
