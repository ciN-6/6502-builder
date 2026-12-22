namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The bus cycles the W65C02S makes for the instructions the stack judges look at, as the Arduino Mega logs them: the
/// address, the byte and R/W (1 for a read, 0 for a write). S is the stack pointer before the instruction. A byte the
/// processor reads and nothing answers for is whatever the bus holds, which these give as <see cref="Held"/>.
/// </summary>
internal static class CpuCycles
{
    public const int Read = 1, Write = 0, Held = 0x5A;

    public static readonly (int Address, int Data, int ReadWrite)[] Nothing = [];

    private static int Stack(int s) => 0x0100 | (s & 0xFF);

    /// <summary><c>jsr</c> at <paramref name="at"/>: the opcode, the operand's low byte, a read of the stack, the high then the low byte of at + 2 written, the operand's high byte.</summary>
    public static (int Address, int Data, int ReadWrite)[] Jsr(int at, int s, int target = 0x9000)
    {
        var returns = (at + 2) & 0xFFFF;
        return
        [
            (at, 0x20, Read), (at + 1, target & 0xFF, Read), (Stack(s), Held, Read),
            (Stack(s), returns >> 8, Write), (Stack(s - 1), returns & 0xFF, Write), (returns, target >> 8, Read),
        ];
    }

    /// <summary>
    /// <c>rts</c> at <paramref name="at"/>: the opcode, the byte after it, a read of the stack, the two bytes above it, then
    /// the byte it lands on. Whatever the stack holds is what the processor reads: <paramref name="low"/> and <paramref name="high"/>.
    /// </summary>
    public static (int Address, int Data, int ReadWrite)[] Rts(int at, int s, int low = Held, int high = Held, bool landing = true)
    {
        var cycles = new List<(int, int, int)>
        {
            (at, 0x60, Read), (at + 1, Held, Read), (Stack(s), Held, Read), (Stack(s + 1), low, Read), (Stack(s + 2), high, Read),
        };
        if (landing)
            cycles.Add(((high << 8) | low, Held, Read));
        return [.. cycles];
    }

    /// <summary><c>pha</c> at <paramref name="at"/>: the opcode, the byte after it, a write on the stack.</summary>
    public static (int Address, int Data, int ReadWrite)[] Pha(int at, int s, int value = 0x20) =>
        [(at, 0x48, Read), (at + 1, Held, Read), (Stack(s), value, Write)];

    /// <summary><c>pla</c> at <paramref name="at"/>: the opcode, the byte after it, a read of the stack, then the byte pulled.</summary>
    public static (int Address, int Data, int ReadWrite)[] Pla(int at, int s) =>
        [(at, 0x68, Read), (at + 1, Held, Read), (Stack(s), Held, Read), (Stack(s + 1), 0x60, Read)];

    /// <summary><c>brk</c> at <paramref name="at"/>: the opcode, its signature byte, the high and low bytes of at + 2 and the status written, the vector read.</summary>
    public static (int Address, int Data, int ReadWrite)[] Brk(int at, int s)
    {
        var returns = (at + 2) & 0xFFFF;
        return
        [
            (at, 0x00, Read), (at + 1, 0x20, Read), (Stack(s), returns >> 8, Write), (Stack(s - 1), returns & 0xFF, Write),
            (Stack(s - 2), 0x34, Write), (0xFFFE, 0x00, Read), (0xFFFF, 0x90, Read),
        ];
    }

    /// <summary>
    /// An interrupt taken before the instruction at <paramref name="at"/>, whose opcode, $20, is read twice: the same address
    /// as the processor reads, the high and low bytes of at and the status written, the vector read.
    /// </summary>
    public static (int Address, int Data, int ReadWrite)[] Irq(int at, int s) =>
    [
        (at, 0x20, Read), (at, 0x20, Read), (Stack(s), at >> 8, Write), (Stack(s - 1), at & 0xFF, Write),
        (Stack(s - 2), 0x24, Write), (0xFFFE, 0x00, Read), (0xFFFF, 0x90, Read),
    ];

    /// <summary>The seven cycles of a reset: two reads at the program counter, three of the stack, the vector at $FFFC and $FFFD pointing at <paramref name="vector"/>.</summary>
    public static (int Address, int Data, int ReadWrite)[] Reset(int s, int vector = 0x8000) =>
    [
        (0x1234, Held, Read), (0x1234, Held, Read), (Stack(s), Held, Read), (Stack(s - 1), Held, Read), (Stack(s - 2), Held, Read),
        (0xFFFC, vector & 0xFF, Read), (0xFFFD, vector >> 8, Read),
    ];
}
