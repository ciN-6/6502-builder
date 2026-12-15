using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Assembler;

/// <summary>The shape of an instruction's operand, before the assembler picks page zero or a full address.</summary>
internal enum OperandForm
{
    /// <summary>No operand: <c>nop</c>, <c>ror</c>.</summary>
    None,

    /// <summary><c>a</c>: <c>ror a</c>.</summary>
    Accumulator,

    /// <summary><c>#value</c>.</summary>
    Immediate,

    /// <summary><c>address</c>, or a branch's target.</summary>
    Address,

    /// <summary><c>address,x</c>.</summary>
    AddressX,

    /// <summary><c>address,y</c>.</summary>
    AddressY,

    /// <summary><c>(address)</c>.</summary>
    Indirect,

    /// <summary><c>(address,x)</c>.</summary>
    IndirectX,

    /// <summary><c>(address),y</c>.</summary>
    IndirectY,

    /// <summary><c>address,target</c>: <c>bbr0 flags,loop</c>.</summary>
    ZeroPageRelative,
}

/// <summary>What a line asks of the assembler, beyond its label.</summary>
internal abstract record Statement(int Line, int Column);

/// <summary>
/// An instruction. <see cref="Short"/> is its mode with a one-byte operand (page zero, or the only mode it
/// has with this operand), <see cref="Long"/> the one with a full address; either may be missing.
/// </summary>
internal sealed record InstructionStatement(
    int Line, int Column, string Mnemonic, OperandForm Form, AddressingMode? Short, AddressingMode? Long,
    Expression? Operand, Expression? Target) : Statement(Line, Column);

/// <summary>A directive the assembler knows.</summary>
internal enum DirectiveKind
{
    Org,
    Word,
    Byte,
    Asciiz,
}

/// <summary>A directive and its values.</summary>
internal sealed record DirectiveStatement(int Line, int Column, DirectiveKind Kind, IReadOnlyList<DataItem> Items)
    : Statement(Line, Column);

/// <summary>A value of a directive: an expression, or the characters of a string.</summary>
internal sealed record DataItem(int Column, Expression? Value, string? Text);

/// <summary><c>NAME = expression</c>.</summary>
internal sealed record SymbolStatement(int Line, int Column, string Name, Expression Value) : Statement(Line, Column);

/// <summary>A line of the source: the label it defines, if any, and its statement, if any.</summary>
internal sealed record SourceLine(int Number, string? Label, int LabelColumn, Statement? Statement);
