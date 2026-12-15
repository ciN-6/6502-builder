using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class Hc00AllocationTests
{
    /// <summary>The 74HC00's four gates driven through their truth table, over and over: it allocates nothing.</summary>
    [Fact]
    public void The_NAND_gates_switching_do_not_allocate()
    {
        var bench = new PartTestBench(seed: 5);
        var chip = bench.Place(Hc00.Data, new Hc00());
        var inputs = new BenchNet[8];
        for (var gate = 0; gate < 4; gate++)
        {
            inputs[2 * gate] = bench.AddNet();
            inputs[2 * gate + 1] = bench.AddNet();
            bench.Connect(chip, Hc00.InputA[gate], inputs[2 * gate]);
            bench.Connect(chip, Hc00.InputB[gate], inputs[2 * gate + 1]);
        }
        var output = bench.AddNet();
        bench.Connect(chip, Hc00.Output[0], output);
        Switch(bench, inputs, 16);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Switch(bench, inputs, 4096);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(NetValue.Strong0, bench.Read(output));
    }

    /// <summary>Counts on the eight inputs; ends with every input at 1.</summary>
    private static void Switch(PartTestBench bench, BenchNet[] inputs, int count)
    {
        for (var value = 0; value < count; value++)
        {
            for (var bit = 0; bit < inputs.Length; bit++)
                bench.Drive(inputs[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
        }
        for (var bit = 0; bit < inputs.Length; bit++)
            bench.Drive(inputs[bit], NetValue.Strong1);
    }
}
