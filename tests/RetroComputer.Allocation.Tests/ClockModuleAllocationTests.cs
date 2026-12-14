using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class ClockModuleAllocationTests
{
    /// <summary>
    /// The clock module ticking at 500 Hz, then stepped by its button, on the bench with its supply modelled: its
    /// edges and the controls operated allocate nothing.
    /// </summary>
    [Fact]
    public void The_clock_module_ticking_and_stepped_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 3, modelsSupplies: true);
        var (gnd, vcc, clk) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Drive(gnd, NetValue.Strong0);
        bench.Drive(vcc, NetValue.Strong1);
        var module = bench.Place(ClockModule.Data, new ClockModule(), ClockModule.Fast);
        bench.Connect(module, "GND", gnd);
        bench.Connect(module, "+5V", vcc);
        bench.Connect(module, "CLK", clk);
        bench.SetControl(module, "frequency", 8);
        bench.Advance(10_000_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        bench.Advance(1_000_000_000);
        bench.SetControl(module, "step-mode", 1);
        for (var press = 0; press < 10; press++)
        {
            bench.SetControl(module, "step", 1);
            bench.SetControl(module, "step", 0);
            bench.Advance(50_000_000);
        }
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(NetValue.Strong0, bench.Read(clk));
    }
}
