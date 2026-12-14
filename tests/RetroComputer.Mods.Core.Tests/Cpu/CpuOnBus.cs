using RetroComputer.Modding;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Cpu;

/// <summary>
/// A W65C02S driven through the chip interface alone, by a context of its own that plays the clock and a
/// 64 KB memory on its pins, with no bench in between: fast enough for suites of a hundred million cycles.
/// </summary>
/// <remarks>
/// It follows the contract as the part test bench does, for one part whose pins each sit on a net of their
/// own: a pin reads what the context puts on it, or what the CPU drives on it, and the CPU is called once
/// per edge of PHI2.
/// </remarks>
internal sealed class CpuOnBus : IChipContext
{
    private const int PHI2 = 37, RWB = 34, SYNC = 7;

    private static readonly int[] DataPins = [33, 32, 31, 30, 29, 28, 27, 26];

    /// <summary>For each pin, the bit of the address bus (0–15) or of the data bus (16–23) it carries, or −1.</summary>
    private static readonly int[] BusBit = BusBits();

    private readonly NetValue[] _inputs = new NetValue[41];
    private readonly NetValue[] _driven = new NetValue[41];

    /// <summary>The address bus in bits 0–15 and the data bus in bits 16–23, as the CPU drives them, kept up to date.</summary>
    private int _buses;

    /// <summary>Powers the CPU with RDY, IRQB, NMIB, BE, SOB and RESB high and the clock low.</summary>
    public CpuOnBus(ulong seed = 1)
    {
        Random = new SeededRandom(seed);
        foreach (var pin in new[] { 2, 4, 6, 36, 38, 40, 8 })
            _inputs[pin] = NetValue.Strong1;
        _inputs[21] = NetValue.Strong0;
        _inputs[PHI2] = NetValue.Strong0;
        Cpu.OnPowerOn(this);
        Cpu.OnInputsChanged(this);
    }

    public W65C02S Cpu { get; } = new();

    public byte[] Memory { get; } = new byte[0x10000];

    /// <summary>Holds RESB low for two cycles, then releases it.</summary>
    public void Reset()
    {
        _inputs[40] = NetValue.Strong0;
        Cpu.OnInputsChanged(this);
        Cycle();
        Cycle();
        _inputs[40] = NetValue.Strong1;
        Cpu.OnInputsChanged(this);
    }

    /// <summary>One bus cycle: PHI2 rises, memory answers the read or takes the write, PHI2 falls.</summary>
    /// <returns>The address of the cycle, with bit 16 set if it was an opcode fetch (SYNC high).</returns>
    public int Cycle()
    {
        _inputs[PHI2] = NetValue.Strong1;
        Cpu.OnInputsChanged(this);

        var address = _buses & 0xFFFF;
        if (_driven[RWB] == NetValue.Strong0)
        {
            Memory[address] = (byte)(_buses >> 16);
        }
        else
        {
            var value = Memory[address];
            for (var bit = 0; bit < 8; bit++)
                _inputs[DataPins[bit]] = ((value >> bit) & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0;
        }

        var sync = _driven[SYNC] == NetValue.Strong1;
        _inputs[PHI2] = NetValue.Strong0;
        Cpu.OnInputsChanged(this);
        return sync ? address | 0x10000 : address;
    }

    long IChipContext.Now => 0;

    public SeededRandom Random { get; }

    public NetValue Read(int pin) => _driven[pin] != NetValue.Z ? _driven[pin] : _inputs[pin];

    public void Drive(int pin, NetValue value)
    {
        _driven[pin] = value;
        var bit = BusBit[pin];
        if (bit < 0) return;
        if (value == NetValue.Strong1) _buses |= 1 << bit; else _buses &= ~(1 << bit);
    }

    private static int[] BusBits()
    {
        var bits = new int[41];
        Array.Fill(bits, -1);
        for (var bit = 0; bit < 16; bit++)
            bits[bit < 12 ? 9 + bit : 10 + bit] = bit;
        for (var bit = 0; bit < 8; bit++)
            bits[DataPins[bit]] = 16 + bit;
        return bits;
    }

    public void Schedule(long delayNanoseconds, int eventId) =>
        throw new NotSupportedException("The W65C02S schedules nothing.");
}
