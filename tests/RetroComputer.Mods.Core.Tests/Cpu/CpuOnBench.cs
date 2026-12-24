using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Cpu;

/// <summary>One bus cycle as seen on the pins while PHI2 is high.</summary>
/// <param name="Address">The address bus.</param>
/// <param name="Data">The byte on the data bus.</param>
/// <param name="Write">Whether RWB was low.</param>
/// <param name="Sync">Whether SYNC was high: an opcode fetch.</param>
/// <param name="Vector">Whether VPB was low: a vector fetch.</param>
internal readonly record struct BusCycle(int Address, int Data, bool Write, bool Sync = false, bool Vector = false)
{
    public override string ToString() =>
        $"${Address:X4} {(Write ? "W" : "R")} ${Data:X2}{(Sync ? " sync" : "")}{(Vector ? " vector" : "")}";
}

/// <summary>
/// A W65C02S on the part test bench, each pin on a net of its own, with the bench playing the clock and,
/// when asked, a 64 KB memory on the buses.
/// </summary>
internal sealed class CpuOnBench
{
    private readonly Dictionary<string, BenchNet> _nets = new(StringComparer.Ordinal);

    public CpuOnBench(ulong seed = 1)
    {
        Bench = new PartTestBench(seed);
        Cpu = new W65C02S();
        var part = Part = Bench.Place(W65C02S.Data, Cpu);
        for (var pin = 1; pin <= 40; pin++)
        {
            var net = Bench.AddNet();
            Bench.Connect(part, pin, net);
            _nets[W65C02S.Data.Pins[pin - 1].Name] = net;
        }
    }

    public PartTestBench Bench { get; }

    public W65C02S Cpu { get; }

    public BenchPart Part { get; }

    /// <summary>The 64 KB the bench answers reads with and stores writes into.</summary>
    public byte[] Memory { get; } = new byte[0x10000];

    public NetValue this[string pin] => Bench.Read(Net(pin));

    public BenchNet Net(string pin) => _nets[pin];

    public void Drive(string pin, NetValue value) => Bench.Drive(Net(pin), value);

    /// <summary>Powers the CPU and ties RDY, IRQB, NMIB, BE, SOB and RESB high, the clock low.</summary>
    public CpuOnBench PowerOn()
    {
        TieInputsHigh();
        Drive("PHI2", NetValue.Strong0);
        Drive("VSS", NetValue.Strong0);
        Drive("VDD", NetValue.Strong1);
        return this;
    }

    public void TieInputsHigh()
    {
        foreach (var pin in new[] { "RDY", "IRQB", "NMIB", "BE", "SOB", "RESB" })
            Drive(pin, NetValue.Strong1);
    }

    /// <summary>Holds RESB low for two cycles, then releases it: the next cycle starts the reset sequence.</summary>
    public void Reset()
    {
        Drive("RESB", NetValue.Strong0);
        Clock();
        Clock();
        Drive("RESB", NetValue.Strong1);
    }

    /// <summary>One clock pulse: PHI2 rises, then falls.</summary>
    public void Clock()
    {
        Drive("PHI2", NetValue.Strong1);
        Drive("PHI2", NetValue.Strong0);
    }

    /// <summary>
    /// One bus cycle with the bench playing memory: PHI2 rises, the bench answers a read from
    /// <see cref="Memory"/> or stores a write into it, PHI2 falls and the bench releases the data bus.
    /// </summary>
    public BusCycle Cycle()
    {
        Drive("PHI2", NetValue.Strong1);
        var address = AddressBus;
        var write = this["RWB"].IsLow();
        int data;
        if (write)
        {
            data = DataBus;
            Memory[address] = (byte)data;
        }
        else
        {
            data = Memory[address];
            DriveDataBus(data, NetValue.Strong0, NetValue.Strong1);
        }

        var cycle = new BusCycle(address, data, write, this["SYNC"].IsHigh(), this["VPB"].IsLow());
        Drive("PHI2", NetValue.Strong0);
        if (!write)
            ReleaseDataBus();
        return cycle;
    }

    public List<BusCycle> Cycles(int count)
    {
        var cycles = new List<BusCycle>(count);
        for (var i = 0; i < count; i++)
            cycles.Add(Cycle());
        return cycles;
    }

    /// <summary>One clock pulse with the bench only watching: the bus cycle seen while PHI2 is high.</summary>
    public BusCycle Watch()
    {
        Drive("PHI2", NetValue.Strong1);
        var cycle = new BusCycle(AddressBus, DataBus, this["RWB"].IsLow(), this["SYNC"].IsHigh(), this["VPB"].IsLow());
        Drive("PHI2", NetValue.Strong0);
        return cycle;
    }

    /// <summary>The address bus, A15–A0.</summary>
    public int AddressBus => Word("A", 16);

    /// <summary>The data bus, D7–D0.</summary>
    public int DataBus => Word("D", 8);

    public void DriveDataBus(int value, NetValue zero, NetValue one)
    {
        for (var bit = 0; bit < 8; bit++)
            Drive("D" + bit, ((value >> bit) & 1) != 0 ? one : zero);
    }

    public void ReleaseDataBus()
    {
        for (var bit = 0; bit < 8; bit++)
            Drive("D" + bit, NetValue.Z);
    }

    private int Word(string prefix, int bits)
    {
        var value = 0;
        for (var bit = 0; bit < bits; bit++)
        {
            var level = this[prefix + bit];
            if (level.IsHigh()) value |= 1 << bit;
            else if (!level.IsLow()) throw new InvalidOperationException($"{prefix}{bit} is at {level}, not a level.");
        }
        return value;
    }
}
