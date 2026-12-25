using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class CrystalOscillatorAllocationTests
{
    /// <summary>The 1 MHz oscillator ticking on its own, thousands of edges on: it allocates nothing.</summary>
    [Fact]
    public void The_crystal_oscillator_ticking_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 5);
        var part = bench.Place(CrystalOscillator.Data, new CrystalOscillator());
        var output = bench.AddNet();
        bench.Connect(part, CrystalOscillator.Output, output);
        bench.Advance(10_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        bench.Advance(5_000_000);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(NetValue.Strong0, bench.Read(output));
    }
}
