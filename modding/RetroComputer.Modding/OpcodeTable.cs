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
    /// <param name="mnemonics">
    /// What each mnemonic of <paramref name="opcodes"/> does, for the player to read: exactly one entry for each
    /// mnemonic some opcode has, none for any other.
    /// </param>
    /// <exception cref="ArgumentException">
    /// There are not exactly 256 entries, a mnemonic has no description, or a description is for a mnemonic no opcode has.
    /// </exception>
    public OpcodeTable(IReadOnlyList<OpcodeData> opcodes, IReadOnlyDictionary<string, MnemonicData> mnemonics)
    {
        ArgumentNullException.ThrowIfNull(opcodes);
        ArgumentNullException.ThrowIfNull(mnemonics);
        if (opcodes.Count != 256)
            throw new ArgumentException($"An opcode table has one entry per byte value, 256; this one has {opcodes.Count}.", nameof(opcodes));

        var builder = ImmutableArray.CreateBuilder<OpcodeData>(256);
        for (var code = 0; code < opcodes.Count; code++)
            builder.Add(opcodes[code] ?? throw new ArgumentException($"Opcode ${code:X2} has no entry.", nameof(opcodes)));
        _opcodes = builder.MoveToImmutable();

        var used = _opcodes.Where(opcode => opcode.Mnemonic is not null).Select(opcode => opcode.Mnemonic!).ToHashSet(StringComparer.Ordinal);
        var missing = used.Where(mnemonic => !mnemonics.ContainsKey(mnemonic)).Order(StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
            throw new ArgumentException($"These mnemonics have no description: {string.Join(", ", missing)}.", nameof(mnemonics));

        var unknown = mnemonics.Keys.Where(mnemonic => !used.Contains(mnemonic)).Order(StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
            throw new ArgumentException($"These mnemonics are described but no opcode has them: {string.Join(", ", unknown)}.", nameof(mnemonics));

        Mnemonics = mnemonics.ToImmutableSortedDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
    }

    /// <summary>What each mnemonic of the table does, in the order of the mnemonics.</summary>
    public IReadOnlyDictionary<string, MnemonicData> Mnemonics { get; }

    /// <summary>How many opcodes the table holds: 256.</summary>
    public int Count => _opcodes.Length;

    /// <summary>What the processor does with this opcode.</summary>
    public OpcodeData this[byte code] => _opcodes[code];
}

/// <summary>
/// What an instruction does, for the player to read in the Opcode sheet: a short description, translated, and the flags it
/// changes.
/// </summary>
public sealed record MnemonicData
{
    /// <param name="descriptionKey">The key of the translated short description.</param>
    /// <param name="modifies">The status flags the instruction changes.</param>
    /// <exception cref="ArgumentException">The key is empty.</exception>
    public MnemonicData(string descriptionKey, StatusFlags modifies)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(descriptionKey);
        DescriptionKey = descriptionKey;
        Modifies = modifies;
    }

    /// <summary>The key of the translated short description.</summary>
    public string DescriptionKey { get; }

    /// <summary>The status flags the instruction changes.</summary>
    public StatusFlags Modifies { get; }
}

/// <summary>The flags of the status register of the 6502 family.</summary>
[Flags]
public enum StatusFlags
{
    /// <summary>No flag.</summary>
    None = 0,

    /// <summary><c>C</c>: carry.</summary>
    Carry = 1,

    /// <summary><c>Z</c>: zero.</summary>
    Zero = 2,

    /// <summary><c>I</c>: interrupt disable.</summary>
    InterruptDisable = 4,

    /// <summary><c>D</c>: decimal mode.</summary>
    Decimal = 8,

    /// <summary><c>B</c>: break.</summary>
    Break = 16,

    /// <summary><c>V</c>: overflow.</summary>
    Overflow = 64,

    /// <summary><c>N</c>: negative.</summary>
    Negative = 128,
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
    /// <param name="pageCrossedCycles">
    /// The cycles added when the address it reaches is in another page than the one it started from: an indexed
    /// instruction crossing a page, a branch to another page (after <paramref name="branchTakenCycles"/>); 0 by default.
    /// </param>
    /// <param name="branchTakenCycles">
    /// The cycles added when a conditional branch is taken; 0 by default and for a branch that is always taken, whose
    /// <paramref name="cycles"/> count it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The mnemonic is empty or not in capitals, an undefined opcode adds cycles, a branch is taken by an instruction that
    /// is not relative, or a page is crossed by an instruction that is neither indexed nor relative.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The bytes or the cycles are out of range.</exception>
    public OpcodeData(string? mnemonic, AddressingMode mode, int bytes, int cycles, int pageCrossedCycles = 0, int branchTakenCycles = 0)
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
        ArgumentOutOfRangeException.ThrowIfNegative(pageCrossedCycles);
        ArgumentOutOfRangeException.ThrowIfNegative(branchTakenCycles);

        var relative = mode is AddressingMode.Relative or AddressingMode.ZeroPageRelative;
        if (mnemonic is null && (pageCrossedCycles > 0 || branchTakenCycles > 0))
            throw new ArgumentException("An undefined opcode adds no cycles.", nameof(mnemonic));
        if (branchTakenCycles > 0 && !relative)
            throw new ArgumentException($"A branch is taken by a relative instruction, not by one in mode {mode}.", nameof(branchTakenCycles));
        if (pageCrossedCycles > 0 && !relative && mode is not (AddressingMode.AbsoluteX or AddressingMode.AbsoluteY or AddressingMode.ZeroPageIndirectY))
            throw new ArgumentException($"A page is crossed by an indexed or relative instruction, not by one in mode {mode}.", nameof(pageCrossedCycles));

        Mnemonic = mnemonic;
        Mode = mode;
        Bytes = bytes;
        Cycles = cycles;
        PageCrossedCycles = pageCrossedCycles;
        BranchTakenCycles = branchTakenCycles;
    }

    /// <summary>The mnemonic, or <see langword="null"/> for an undefined opcode.</summary>
    public string? Mnemonic { get; }

    /// <summary>How the instruction finds its operand.</summary>
    public AddressingMode Mode { get; }

    /// <summary>How far the program counter moves past the instruction, opcode included.</summary>
    public int Bytes { get; }

    /// <summary>The clock cycles it takes on its shortest path.</summary>
    public int Cycles { get; }

    /// <summary>The cycles added when a page is crossed; 0 when crossing one costs nothing.</summary>
    public int PageCrossedCycles { get; }

    /// <summary>The cycles added when a conditional branch is taken; 0 for any other instruction.</summary>
    public int BranchTakenCycles { get; }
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
