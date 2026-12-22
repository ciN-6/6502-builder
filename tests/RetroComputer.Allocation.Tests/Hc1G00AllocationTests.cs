using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class Hc1G00AllocationTests
{
    /// <summary>The 74HC1G00's gate driven through its truth table, over and over: it allocates nothing.</summary>
    [Fact]
    public void The_NAND_gate_switching_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 5);
        var chip = bench.Place(Hc1G00.Data, new Hc1G00());
        BenchNet[] inputs = [bench.AddNet(), bench.AddNet()];
        bench.Connect(chip, Hc1G00.InputA, inputs[0]);
        bench.Connect(chip, Hc1G00.InputB, inputs[1]);
        var output = bench.AddNet();
        bench.Connect(chip, Hc1G00.Output, output);
        Switch(bench, inputs, 16);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Switch(bench, inputs, 4096);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(NetValue.Strong0, bench.Read(output));
    }

    /// <summary>Counts on the two inputs; ends with both at 1.</summary>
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
