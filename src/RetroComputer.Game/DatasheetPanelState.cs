namespace RetroComputer.Game;

/// <summary>
/// What a career's Datasheet shows: part of the career, saved in <c>career.json</c>. The view sends it and reads it back; the
/// rules layer only keeps it, the id of a part no mod gives any more included.
/// </summary>
/// <param name="ShownPart">The id of the part whose datasheet it shows; <see langword="null"/> while it shows none.</param>
public sealed record DatasheetPanelState(string? ShownPart);
