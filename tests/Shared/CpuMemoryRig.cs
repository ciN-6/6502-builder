using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Testing.Shared;

/// <summary>
/// A W65C02S on the part test bench with a 64 KB memory played by the bench, wired once so that a bus
/// cycle allocates nothing: every pin's net is resolved up front, no string is built per cycle. Shared,
/// as a linked source file, by the zero-allocation guard and the benchmark.
/// </summary>
internal sealed class CpuMemoryRig
{
    private readonly BenchNet _phi2;
    private readonly BenchNet _rwb;
    private readonly BenchNet[] _address = new BenchNet[16];
    private readonly BenchNet[] _data = new BenchNet[8];

    public CpuMemoryRig()
    {
        Bench = new PartTestBench(seed: 1);
        Cpu = new W65C02S();
        var part = Bench.Place(W65C02S.Data, Cpu);
        var nets = new Dictionary<string, BenchNet>(StringComparer.Ordinal);
        for (var pin = 1; pin <= 40; pin++)
        {
            var net = Bench.AddNet();
            Bench.Connect(part, pin, net);
            nets[W65C02S.Data.Pins[pin - 1].Name] = net;
        }

        _phi2 = nets["PHI2"];
        _rwb = nets["RWB"];
        for (var bit = 0; bit < 16; bit++) _address[bit] = nets["A" + bit];
        for (var bit = 0; bit < 8; bit++) _data[bit] = nets["D" + bit];

        foreach (var name in new[] { "RDY", "IRQB", "NMIB", "BE", "SOB", "RESB" })
            Bench.Drive(nets[name], NetValue.Strong1);
        Bench.Drive(_phi2, NetValue.Strong0);
        Bench.Drive(nets["VSS"], NetValue.Strong0);
        Bench.Drive(nets["VDD"], NetValue.Strong1);

        // Two clocks with RESB low, then released: the next cycle starts the reset sequence.
        var resb = nets["RESB"];
        Bench.Drive(resb, NetValue.Strong0);
        Cycle();
        Cycle();
        Bench.Drive(resb, NetValue.Strong1);
    }

    public PartTestBench Bench { get; }

    public W65C02S Cpu { get; }

    /// <summary>The 64 KB the bench answers reads with and stores writes into.</summary>
    public byte[] Memory { get; } = new byte[0x10000];

    /// <summary>Loads a 64 KB image and points the reset vector at <paramref name="start"/>.</summary>
    public void Load(byte[] image, int start)
    {
        image.AsSpan(0, 0x10000).CopyTo(Memory);
        Memory[0xFFFC] = (byte)start;
        Memory[0xFFFD] = (byte)(start >> 8);
    }

    /// <summary>One bus cycle: PHI2 rises, the bench answers a read or stores a write, PHI2 falls.</summary>
    public void Cycle()
    {
        Bench.Drive(_phi2, NetValue.Strong1);
        var address = Word(_address);
        if (Bench.Read(_rwb).IsLow())
        {
            Memory[address] = (byte)Word(_data);
        }
        else
        {
            var data = Memory[address];
            for (var bit = 0; bit < 8; bit++)
                Bench.Drive(_data[bit], ((data >> bit) & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
        }

        Bench.Drive(_phi2, NetValue.Strong0);
        for (var bit = 0; bit < 8; bit++)
            Bench.Drive(_data[bit], NetValue.Z);
    }

    private int Word(BenchNet[] nets)
    {
        var value = 0;
        for (var bit = 0; bit < nets.Length; bit++)
        {
            var level = Bench.Read(nets[bit]);
            if (level.IsHigh()) value |= 1 << bit;
            else if (!level.IsLow()) throw new InvalidOperationException("A bus line is not at a level.");
        }
        return value;
    }
}
