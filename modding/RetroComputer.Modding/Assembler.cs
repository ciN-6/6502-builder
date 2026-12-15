using System.Collections.Immutable;

namespace RetroComputer.Modding;

/// <summary>
/// The assembler of a processor: turns an assembly source into bytes, says which line each address came
/// from, where each error lies, and what each piece of the source is, for the editor to colour. The
/// processor's part names it (<see cref="IPartClass.Assembler"/>).
/// </summary>
/// <remarks>
/// It runs outside the simulation, when the player assembles or types; it never sees the build. Its
/// errors are message keys with typed arguments, translated by the view.
/// </remarks>
public interface IAssembler
{
    /// <summary>Assembles a whole source.</summary>
    /// <param name="source">The source, lines separated by <c>\n</c> or <c>\r\n</c>.</param>
    AssemblerResult Assemble(string source);

    /// <summary>What reads bytes back into mnemonics; <see langword="null"/> for an assembler that has none.</summary>
    IDisassembler? Disassembler => null;
}

/// <summary>Reads bytes back into the mnemonics of a processor.</summary>
public interface IDisassembler
{
    /// <summary>
    /// Reads <paramref name="bytes"/>, the first at <paramref name="origin"/>, one instruction after the other;
    /// an opcode the processor leaves undefined, or one cut short by the end of the bytes, reads as a byte of data.
    /// </summary>
    IReadOnlyList<DisassembledInstruction> Disassemble(IReadOnlyList<byte> bytes, int origin);
}

/// <summary>One instruction read back from bytes.</summary>
/// <param name="Address">The address of its first byte.</param>
/// <param name="Length">How many bytes it takes.</param>
/// <param name="Text">
/// The instruction in the assembler's syntax, such as <c>lda #$42</c>: code, never translated.
/// </param>
public sealed record DisassembledInstruction(int Address, int Length, string Text);

/// <summary>What an <see cref="IAssembler"/> made of a source.</summary>
public sealed class AssemblerResult
{
    /// <param name="origin">The address of the first byte.</param>
    /// <param name="bytes">The image, from the lowest address written to the highest, gaps filled with zeros.</param>
    /// <param name="addressLines">Which line each address came from, in the order of the source.</param>
    /// <param name="errors">The errors, in the order of the source; the image is empty when there is one.</param>
    /// <param name="segments">What each piece of the source is, in the order of the source.</param>
    /// <exception cref="ArgumentException">There are errors and bytes together.</exception>
    public AssemblerResult(
        int origin,
        IReadOnlyList<byte> bytes,
        IReadOnlyList<AddressLine> addressLines,
        IReadOnlyList<AssemblerError> errors,
        IReadOnlyList<SourceSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(addressLines);
        ArgumentNullException.ThrowIfNull(errors);
        ArgumentNullException.ThrowIfNull(segments);
        if (errors.Count > 0 && bytes.Count > 0)
            throw new ArgumentException("A source with errors assembles to no bytes.", nameof(bytes));

        Origin = origin;
        Bytes = [.. bytes];
        AddressLines = [.. addressLines];
        Errors = [.. errors];
        Segments = [.. segments];
    }

    /// <summary>The address of the first byte of <see cref="Bytes"/>.</summary>
    public int Origin { get; }

    /// <summary>The image, from the lowest address written to the highest, gaps filled with zeros; empty when there are errors.</summary>
    public ImmutableArray<byte> Bytes { get; }

    /// <summary>Which line each address came from, in the order of the source.</summary>
    public ImmutableArray<AddressLine> AddressLines { get; }

    /// <summary>The errors, in the order of the source.</summary>
    public ImmutableArray<AssemblerError> Errors { get; }

    /// <summary>What each piece of the source is, in the order of the source, for the editor to colour.</summary>
    public ImmutableArray<SourceSegment> Segments { get; }

    /// <summary>Whether the source assembled, with no error.</summary>
    public bool Succeeded => Errors.IsEmpty;

    /// <summary>The line the byte at <paramref name="address"/> came from, or <see langword="null"/> for a gap or an address outside the image.</summary>
    public int? LineAt(int address)
    {
        foreach (var entry in AddressLines)
        {
            if (address >= entry.Address && address < entry.Address + entry.Length)
                return entry.Line;
        }
        return null;
    }
}

/// <summary>The bytes one line of the source wrote.</summary>
/// <param name="Address">The address of the first.</param>
/// <param name="Length">How many, at least 1.</param>
/// <param name="Line">The line, from 1.</param>
public sealed record AddressLine(int Address, int Length, int Line);

/// <summary>An error in a source, as a message key with typed arguments.</summary>
/// <param name="Key">The key of its message, prefixed with the mod's id: <c>core.asm.error.unknown-mnemonic</c>.</param>
/// <param name="Line">Its line, from 1.</param>
/// <param name="Column">Its column, from 1: where it starts on the line, a tab counting as one character.</param>
/// <param name="Arguments">The arguments of its message.</param>
public sealed record AssemblerError(string Key, int Line, int Column, IReadOnlyList<TextArgument> Arguments)
{
    /// <summary>The same key at the same place, with the same arguments in the same order.</summary>
    public bool Equals(AssemblerError? other) =>
        other is not null && Key == other.Key && Line == other.Line && Column == other.Column && Arguments.SequenceEqual(other.Arguments);

    public override int GetHashCode() => (Key.Length * 31 + Line) * 31 + Column;
}

/// <summary>A piece of a source and what it is, for the editor to colour.</summary>
/// <param name="Line">Its line, from 1.</param>
/// <param name="Column">Its first column, from 1.</param>
/// <param name="Length">How many characters it covers, at least 1.</param>
/// <param name="Kind">What it is.</param>
public sealed record SourceSegment(int Line, int Column, int Length, SegmentKind Kind);

/// <summary>What a <see cref="SourceSegment"/> is.</summary>
public enum SegmentKind
{
    /// <summary>An instruction's mnemonic: <c>lda</c>.</summary>
    Mnemonic,

    /// <summary>Part of an operand that is neither a number nor a string: a symbol, <c>#</c>, an index, an operator.</summary>
    Operand,

    /// <summary>A label, or the name a symbol is given: <c>loop:</c>, <c>PORTB</c> in <c>PORTB = $6000</c>.</summary>
    Label,

    /// <summary>A directive: <c>.org</c>.</summary>
    Directive,

    /// <summary>A number: <c>$ff</c>, <c>%1010</c>, <c>42</c>.</summary>
    Number,

    /// <summary>A string or a character between quotes: <c>"Hello"</c>.</summary>
    String,

    /// <summary>A comment, from <c>;</c> to the end of the line.</summary>
    Comment,

    /// <summary>Where an error lies.</summary>
    Error,
}
