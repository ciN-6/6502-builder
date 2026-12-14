using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

public sealed class PowerModuleTests
{
    [Fact]
    public void The_power_module_plugs_into_both_pairs_of_rails_at_one_end_of_the_breadboard()
    {
        var data = PowerModule.Data;

        Assert.Equal("core.power-module", data.Id);
        Assert.Equal("core.part.power-module", data.NameKey);
        Assert.Equal(
            [("+5V", PinKind.PushPull), ("GND", PinKind.PushPull), ("+5V", PinKind.PushPull), ("GND", PinKind.PushPull)],
            data.Pins.Select(pin => (pin.Name, pin.Kind)));
        Assert.Equal(new ModulePackage(4), data.Package);
        Assert.Equal(["tp1", "tn1", "bp1", "bn1"], PowerModule.RailHoles);
    }

    [Fact]
    public void Switched_on_it_drives_its_5_V_pins_strongly_high_and_its_ground_pins_strongly_low()
    {
        var bench = new PartTestBench(seed: 1);
        var module = bench.Place(PowerModule.Data, new PowerModule());
        var nets = new BenchNet[4];
        for (var pin = 1; pin <= 4; pin++)
        {
            nets[pin - 1] = bench.AddNet();
            bench.Connect(module, pin, nets[pin - 1]);
        }

        bench.Advance(1000);

        Assert.Equal(
            [NetValue.Strong1, NetValue.Strong0, NetValue.Strong1, NetValue.Strong0],
            nets.Select(bench.Read));
    }
}
