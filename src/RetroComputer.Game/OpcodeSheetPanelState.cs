namespace RetroComputer.Game;

/// <summary>How the Opcode sheet is read: instruction by instruction, or as the grid of the 256 opcodes.</summary>
public enum OpcodeSheetMode
{
    /// <summary>Each instruction with its description, its flags and its addressing modes.</summary>
    ByMnemonic,

    /// <summary>The 16 by 16 grid of the opcodes, the undefined ones included.</summary>
    Grid,
}

/// <summary>
/// What a career's Opcode sheet shows: part of the career, saved in <c>career.json</c>. The view sends it and reads it back; the
/// rules layer only keeps it, the id of a processor no mod gives any more included.
/// </summary>
/// <param name="Processor">The id of the processor whose instruction set it shows; <see langword="null"/> while it shows none.</param>
/// <param name="Mode">How the player reads it.</param>
public sealed record OpcodeSheetPanelState(string? Processor, OpcodeSheetMode Mode);
