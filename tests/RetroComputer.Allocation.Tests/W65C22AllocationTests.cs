using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class W65C22AllocationTests
{
    /// <summary>The 65C22 written and read through its four port registers, over and over: it allocates nothing.</summary>
    [Fact]
    public void Writing_and_reading_the_ports_do_not_allocate()
    {
        var bench = new PartTestBench(seed: 5);
        var chip = bench.Place(W65C22.Data, new W65C22());
        var data = new BenchNet[8];
        var select = new BenchNet[4];
        for (var bit = 0; bit < 8; bit++)
            bench.Connect(chip, W65C22.DataPins[bit], data[bit] = bench.AddNet());
        for (var bit = 0; bit < 4; bit++)
            bench.Connect(chip, W65C22.RegisterSelectPins[bit], select[bit] = bench.AddNet());
        var portB0 = bench.AddNet();
        bench.Connect(chip, W65C22.PortBPins[0], portB0);
        var (rwb, phi2, cs1, cs2b, resb) = (bench.AddNet(), bench.AddNet(), bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Connect(chip, W65C22.Rwb, rwb);
        bench.Connect(chip, W65C22.Phi2, phi2);
        bench.Connect(chip, W65C22.Cs1, cs1);
        bench.Connect(chip, W65C22.Cs2b, cs2b);
        bench.Connect(chip, W65C22.Resb, resb);
        bench.Drive(resb, NetValue.Strong1);
        bench.Drive(cs1, NetValue.Strong1);
        bench.Drive(cs2b, NetValue.Strong0);
        Cycle(bench, data, select, rwb, phi2, 16);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Cycle(bench, data, select, rwb, phi2, 4096);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(NetValue.Strong1, bench.Read(portB0));
    }

    /// <summary>
    /// The data bus handed over between a strong driver, a conflict (X, which the chip answers by letting go of the line) and
    /// nothing, over and over: the hold of the last byte allocates nothing.
    /// </summary>
    [Fact]
    public void Holding_the_data_bus_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 6);
        var chip = bench.Place(W65C22.Data, new W65C22());
        var data = new BenchNet[8];
        for (var bit = 0; bit < 8; bit++)
            bench.Connect(chip, W65C22.DataPins[bit], data[bit] = bench.AddNet());
        var phi2 = bench.AddNet();
        bench.Connect(chip, W65C22.Phi2, phi2);
        bench.Drive(phi2, NetValue.Strong0);
        HandOver(bench, data, phi2, 16);

        var before = GC.GetAllocatedBytesForCurrentThread();
        HandOver(bench, data, phi2, 4096);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    private static void HandOver(PartTestBench bench, BenchNet[] data, BenchNet phi2, int count)
    {
        for (var i = 0; i < count; i++)
        {
            for (var bit = 0; bit < 8; bit++)
                bench.Drive(data[bit], ((i * 37) >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            bench.Drive(phi2, NetValue.Strong1);
            bench.Drive(phi2, NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                bench.Drive(data[bit], (i + bit & 3) == 0 ? NetValue.X : NetValue.Z);
        }
    }

    /// <summary>Writes then reads registers 0 to 3 in turn, each value written odd; ends with port B an output at 1.</summary>
    private static void Cycle(PartTestBench bench, BenchNet[] data, BenchNet[] select, BenchNet rwb, BenchNet phi2, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var register = i & 3;
            for (var bit = 0; bit < 4; bit++)
                bench.Drive(select[bit], (register >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            bench.Drive(rwb, NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                bench.Drive(data[bit], ((i | 1) >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            bench.Drive(phi2, NetValue.Strong1);
            bench.Drive(phi2, NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                bench.Drive(data[bit], NetValue.Z);
            bench.Drive(rwb, NetValue.Strong1);
            bench.Drive(phi2, NetValue.Strong1);
            bench.Drive(phi2, NetValue.Strong0);
        }
    }
}
