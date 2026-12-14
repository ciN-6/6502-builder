using System.Collections.Immutable;

namespace RetroComputer.Modding;

/// <summary>
/// The opcode table of a processor of the 6502 family: for each of the 256 byte values, what the
/// processor does with it. The processor part declares it in its data, and the assembler shares it, so
/// both read one description of the instruction set.
/// </summary>
/// <remarks>Frozen once built: it never changes, so it can be shared freely.</remarks>
public sealed class OpcodeTable
{
    private readonly ImmutableArray<OpcodeData> _opcodes;

    /// <param name="opcodes">One entry per byte value, opcode <c>n</c> at index <c>n</c>.</param>
    /// <exception cref="ArgumentException">There are not exactly 256 entries.</exception>
    public OpcodeTable(IReadOnlyList<OpcodeData> opcodes)
    {
        ArgumentNullException.ThrowIfNull(opcodes);
        if (opcodes.Count != 256)
            throw new ArgumentException($"An opcode table has one entry per byte value, 256; this one has {opcodes.Count}.", nameof(opcodes));

        var builder = ImmutableArray.CreateBuilder<OpcodeData>(256);
        for (var code = 0; code < opcodes.Count; code++)
            builder.Add(opcodes[code] ?? throw new ArgumentException($"Opcode ${code:X2} has no entry.", nameof(opcodes)));
        _opcodes = builder.MoveToImmutable();
    }

    /// <summary>How many opcodes the table holds: 256.</summary>
    public int Count => _opcodes.Length;

    /// <summary>What the processor does with this opcode.</summary>
    public OpcodeData this[byte code] => _opcodes[code];
}

/// <summary>What a processor does with one opcode.</summary>
public sealed record OpcodeData
{
    /// <param name="mnemonic">
    /// The mnemonic, in capitals (<c>LDA</c>, <c>BBR0</c>), or <see langword="null"/> for an opcode the
    /// datasheet leaves undefined, which the assembler never writes; the processor still runs it, as an
    /// instruction of <paramref name="bytes"/> and <paramref name="cycles"/>.
    /// </param>
    /// <param name="mode">How the instruction finds its operand.</param>
    /// <param name="bytes">How far the program counter moves past the instruction, opcode included: 1 to 3.</param>
    /// <param name="cycles">
    /// The clock cycles it takes on its shortest path: no page crossed, no branch taken (a branch that is
    /// always taken counts it), binary mode.
    /// </param>
    /// <exception cref="ArgumentException">The mnemonic is empty or not in capitals.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The bytes or the cycles are out of range.</exception>
    public OpcodeData(string? mnemonic, AddressingMode mode, int bytes, int cycles)
    {
        if (mnemonic is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(mnemonic);
            foreach (var character in mnemonic)
            {
                if (character is not ((>= 'A' and <= 'Z') or (>= '0' and <= '9')))
                    throw new ArgumentException($"A mnemonic is written in capitals and digits: '{mnemonic}'.", nameof(mnemonic));
            }
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(bytes, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytes, 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(cycles, 1);

        Mnemonic = mnemonic;
        Mode = mode;
        Bytes = bytes;
        Cycles = cycles;
    }

    /// <summary>The mnemonic, or <see langword="null"/> for an undefined opcode.</summary>
    public string? Mnemonic { get; }

    /// <summary>How the instruction finds its operand.</summary>
    public AddressingMode Mode { get; }

    /// <summary>How far the program counter moves past the instruction, opcode included.</summary>
    public int Bytes { get; }

    /// <summary>The clock cycles it takes on its shortest path.</summary>
    public int Cycles { get; }
}

/// <summary>How an instruction of the 6502 family finds its operand, with the datasheet's notation.</summary>
public enum AddressingMode
{
    /// <summary><c>i</c>: no operand.</summary>
    Implied,

    /// <summary><c>A</c>: the accumulator.</summary>
    Accumulator,

    /// <summary><c>#</c>: the byte after the opcode.</summary>
    Immediate,

    /// <summary><c>zp</c>: a byte of page zero.</summary>
    ZeroPage,

    /// <summary><c>zp,x</c>: page zero, indexed with X.</summary>
    ZeroPageX,

    /// <summary><c>zp,y</c>: page zero, indexed with Y.</summary>
    ZeroPageY,

    /// <summary><c>(zp,x)</c>: through a pointer in page zero, indexed with X first.</summary>
    ZeroPageXIndirect,

    /// <summary><c>(zp),y</c>: through a pointer in page zero, then indexed with Y.</summary>
    ZeroPageIndirectY,

    /// <summary><c>(zp)</c>: through a pointer in page zero.</summary>
    ZeroPageIndirect,

    /// <summary><c>a</c>: a full address.</summary>
    Absolute,

    /// <summary><c>a,x</c>: a full address, indexed with X.</summary>
    AbsoluteX,

    /// <summary><c>a,y</c>: a full address, indexed with Y.</summary>
    AbsoluteY,

    /// <summary><c>(a)</c>: through a pointer at a full address.</summary>
    AbsoluteIndirect,

    /// <summary><c>(a,x)</c>: through a pointer at a full address indexed with X.</summary>
    AbsoluteXIndirect,

    /// <summary><c>r</c>: a branch, relative to the program counter.</summary>
    Relative,

    /// <summary><c>zp,r</c>: a byte of page zero, then a relative branch.</summary>
    ZeroPageRelative,

    /// <summary><c>s</c>: the stack.</summary>
    Stack,
}
