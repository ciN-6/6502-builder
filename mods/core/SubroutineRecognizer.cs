namespace RetroComputer.Mods.Core;

/// <summary>What <see cref="SubroutineRecognizer.Push"/> made of the cycle it was given.</summary>
public enum BusEvent
{
    /// <summary>Nothing that ends with this cycle.</summary>
    None,

    /// <summary>The cycle ends a <c>jsr</c>.</summary>
    Jsr,

    /// <summary>The cycle ends an <c>rts</c>.</summary>
    Rts,

    /// <summary>The cycle ends a reset: <c>$FFFC</c> read, then <c>$FFFD</c>.</summary>
    Reset,
}

/// <summary>
/// Recognises a <c>jsr</c> and an <c>rts</c> of the W65C02S in the cycles the Arduino Mega logs (address, byte, R/W),
/// and nothing else: shared by the validations that follow subroutines (<see cref="StackJudge"/>). The whole run of
/// cycles makes the pattern, the internal ones included, so no other instruction (an interrupt, a <c>brk</c>, a
/// <c>pha</c>, a <c>pla</c>) passes for one. It allocates nothing once made.
/// </summary>
/// <remarks>
/// <para>
/// With S the stack pointer before the instruction, and <c>stack(n)</c> the address <c>$0100 + (n mod 256)</c>, which
/// stays in page 1 when S goes round:
/// </para>
/// <list type="bullet">
/// <item><description>
/// <c>jsr</c> at A, six reads and writes: a read of <c>$20</c> at A, a read at A + 1, a read at <c>stack(S)</c>, a write
/// at <c>stack(S)</c> of the high byte of A + 2, a write at <c>stack(S − 1)</c> of its low byte, a read at A + 2.
/// </description></item>
/// <item><description>
/// <c>rts</c> at B, five reads: of <c>$60</c> at B, at B + 1, at <c>stack(S)</c>, at <c>stack(S + 1)</c>, at
/// <c>stack(S + 2)</c>. The bytes it pulls are not looked at: they are whatever the stack holds.
/// </description></item>
/// </list>
/// <para>
/// A reset, the cycles that read <c>$FFFC</c> then <c>$FFFD</c>, forgets what came before it.
/// </para>
/// </remarks>
public sealed class SubroutineRecognizer
{
    private const int Depth = 6, Page1 = 0x0100, VectorLow = 0xFFFC, VectorHigh = 0xFFFD, Jsr = 0x20, Rts = 0x60;

    private readonly int[] _address = new int[Depth], _data = new int[Depth];
    private readonly bool[] _read = new bool[Depth];
    private int _latest, _length;

    /// <summary>
    /// After <see cref="BusEvent.Jsr"/>: the address of the first byte it wrote, the high one of the return address,
    /// <c>$01FF</c> when S was <c>$FF</c>. After <see cref="BusEvent.Rts"/>: the address of the low byte it pulled, the
    /// one above the stack's top.
    /// </summary>
    public int StackAddress { get; private set; }

    /// <summary>After <see cref="BusEvent.Jsr"/>: the address of its last byte, which it wrote on the stack (A + 2).</summary>
    public int ReturnAddress { get; private set; }

    /// <summary>Forgets every cycle seen: what follows starts a pattern from nothing.</summary>
    public void Clear() => _length = 0;

    /// <summary>One more cycle the Arduino logged, in order, and what ends with it.</summary>
    public BusEvent Push(int address, int data, bool isRead)
    {
        _latest = (_latest + 1) % Depth;
        _address[_latest] = address;
        _data[_latest] = data;
        _read[_latest] = isRead;
        if (_length < Depth)
            _length++;

        if (isRead && address == VectorHigh && _length >= 2 && Read(1) && Address(1) == VectorLow)
        {
            Clear();
            return BusEvent.Reset;
        }
        if (IsJsr())
            return BusEvent.Jsr;
        if (IsRts())
            return BusEvent.Rts;
        return BusEvent.None;
    }

    /// <summary>The cycle <paramref name="back"/> cycles before the last one, 0 for the last.</summary>
    private int Index(int back) => (_latest - back + Depth) % Depth;

    private int Address(int back) => _address[Index(back)];

    private bool Read(int back) => _read[Index(back)];

    private bool IsJsr()
    {
        if (_length < 6 || !Read(5) || _data[Index(5)] != Jsr)
            return false;

        var at = Address(5);
        var returns = (at + 2) & 0xFFFF;
        var stack = Address(3);
        if (Address(4) != ((at + 1) & 0xFFFF) || !Read(4) || !Read(3) || stack >> 8 != 1)
            return false;
        if (Read(2) || Address(2) != stack || _data[Index(2)] != returns >> 8)
            return false;
        if (Read(1) || Address(1) != (Page1 | ((stack - 1) & 0xFF)) || _data[Index(1)] != (returns & 0xFF))
            return false;
        if (!Read(0) || Address(0) != returns)
            return false;

        StackAddress = stack;
        ReturnAddress = returns;
        return true;
    }

    private bool IsRts()
    {
        if (_length < 5 || !Read(4) || _data[Index(4)] != Rts)
            return false;

        var stack = Address(2);
        if (Address(3) != ((Address(4) + 1) & 0xFFFF) || !Read(3) || !Read(2) || stack >> 8 != 1)
            return false;
        if (!Read(1) || Address(1) != (Page1 | ((stack + 1) & 0xFF)) || !Read(0) || Address(0) != (Page1 | ((stack + 2) & 0xFF)))
            return false;

        StackAddress = Address(1);
        return true;
    }
}
