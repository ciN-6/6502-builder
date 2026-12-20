namespace RetroComputer.Game;

/// <summary>
/// What a career's Instruction panel shows: part of the career, saved in <c>career.json</c>. The view sends it and reads
/// it back; the rules layer only keeps it, ids of techs no mod gives any more included.
/// </summary>
/// <param name="ShownTech">The id of the tech whose explanation it shows; <see langword="null"/> while it shows none.</param>
/// <param name="NewTechs">The ids of the techs unlocked and still marked as new: the player has not opened them yet.</param>
public sealed record InstructionPanelState(string? ShownTech, IReadOnlyList<string> NewTechs);
