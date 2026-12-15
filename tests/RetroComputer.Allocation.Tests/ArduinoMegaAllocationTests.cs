using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class ArduinoMegaAllocationTests
{
    /// <summary>
    /// The Arduino Mega logging the bus at each rising edge of a 500 Hz clock, past the end of its ring, with half its
    /// lines floating and then with its ground unplugged: its sketch allocates nothing.
    /// </summary>
    [Fact]
    public void The_Arduino_logging_the_bus_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 3);
        var (gnd, vcc, clk) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Drive(gnd, NetValue.Strong0);
        bench.Drive(vcc, NetValue.Strong1);
        var module = bench.Place(ClockModule.Data, new ClockModule(), ClockModule.Fast);
        bench.Connect(module, "GND", gnd);
        bench.Connect(module, "+5V", vcc);
        bench.Connect(module, "CLK", clk);
        bench.SetControl(module, "frequency", 8);
        var arduino = bench.Place(ArduinoMega.Data, new ArduinoMega());
        bench.Connect(arduino, ArduinoMega.Clock, clk);
        bench.Connect(arduino, ArduinoMega.GroundPins[0], gnd);
        for (var pin = 22; pin <= 53; pin += 2)
            bench.Connect(arduino, pin, pin % 4 == 0 ? vcc : gnd);
        bench.Advance(10_000_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        bench.Advance(500_000_000);
        bench.Drive(gnd, NetValue.Z);
        bench.Advance(100_000_000);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.True(bench.Reading(arduino)[ArduinoMega.CountOffset] > ArduinoMega.RingLength);
    }
}
