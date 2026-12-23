namespace RetroComputer.View.Look;

/// <summary>What an <see cref="Icon"/> draws. A kind with two states (open and closed, off and on) draws a different shape for each.</summary>
public enum IconKind
{
    Undo,
    Redo,
    DrawerLeft,
    DrawerRight,
    DrawerTop,
    DrawerBottom,
    Power,
    Plus,
    Minus,
    /// <summary>The "×" that closes a tab.</summary>
    Close,
    Fit,
    Check,
    Box,
    Radio,
    /// <summary>The triangle of a Section: pointing right when closed, down when open.</summary>
    Section,
    /// <summary>The triangle that opens a list.</summary>
    Down,
    Alert,
    News,
    /// <summary>The <c>►</c> mark.</summary>
    Hand,
    /// <summary>The <c>◄</c> mark.</summary>
    Ref,
}
