using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The first tech of a career, <em>A hard-wired NOP</em>, played through the three channels on the real logic thread,
/// with the core mod loaded by the real mod loader: scenarios, stage 1. This class holds the shared helpers of the
/// tech's builds: buying parts and the main build (breadboard, power module and CPU); the clock, the reset circuit and
/// the Arduino are placed by <see cref="ClockTests"/>, <see cref="ResetTests"/> and <see cref="BusMonitorTests"/>.
/// </summary>
public sealed class HardWiredNopTests
{
    private const int Board = 1, Power = 2, Cpu = 3;

    // The CPU straddles the groove from column 10: pins 1–20 along row f (columns 10–29), pins 21–40
    // back along row e (columns 29–10). A wire goes from the free end of a pin's strip to a rail.
    private const int Column = 10;

    [Fact]
    public void A_new_career_starts_with_the_hard_wired_NOP_pays_80_and_the_main_build_powers_on()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());

        var start = client.WaitFor(_ => true);
        Assert.Equal(["core.hard-wired-nop"], start.Career.UnlockedTechs);
        Assert.Equal(new Money(8000), start.Career.Money);
        Assert.Empty(start.Career.Inventory);
        Assert.Equal(new TechUnlocked("core.hard-wired-nop", "core.tech.hard-wired-nop"), Assert.Single(client.Events));

        PlaceMainBuild(client);
        var built = client.WaitForAllCommands();
        Assert.Equal(3, built.Topology.Parts.Length);
        Assert.Equal(11, built.Topology.Wires.Length);
        Assert.Equal(0, built.Career.Copies("core.wire"));
        Assert.Equal(new Money(8000 - MainBuildCost), built.Career.Money);

        client.Send(id => new SetPower(id, On: true));
        var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);

        Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(on, Cpu, Pin("VDD")));
        Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(on, Cpu, Pin("RDY")));
        Assert.Equal(NetValue.Strong0, FakeClient.ValueAtPin(on, Cpu, Pin("VSS")));
        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Empty(client.Events.OfType<PartExceptionThrown>());
    }

    /// <summary>
    /// Sends the main build of <em>A hard-wired NOP</em>: the breadboard, the power module lying beside it and the CPU;
    /// two wires from the module to the bottom rails, two joining those to the top rails, and seven from the CPU's supply
    /// and inputs to the rails. Ids: board 1, power 2, CPU 3, the CPU's wires 10 to 16, the power's 90 to 93.
    /// </summary>
    internal static void PlaceMainBuild(FakeClient client)
    {
        Buy(client, "core.breadboard");
        Buy(client, "core.power-module");
        Buy(client, "core.w65c02s");
        Buy(client, "core.wire", 11);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", null, default));
        client.Send(id => new PlacePart(id, Power, "core.power-module", null, new WorkbenchPoint(-300, 0)));
        client.Send(id => new PlacePart(id, Cpu, "core.w65c02s", null, default,
            [.. Enumerable.Range(1, 40).Select(pin => new PlantedPin(pin, Board, pin <= 20 ? $"f{Column + pin - 1}" : $"e{Column + 40 - pin}"))]));

        var wire = 10;
        void Wire(string name, string rail)
        {
            var pin = Pin(name);
            var hole = pin <= 20 ? $"j{Column + pin - 1}" : $"a{Column + 40 - pin}";
            var placed = wire++;
            client.Send(id => new AddWire(id, placed, "core.wire", null, CircuitPoint.AtHole(Board, hole), CircuitPoint.AtHole(Board, rail)));
        }
        void PowerWire(int placed, CircuitPoint from, string rail) =>
            client.Send(id => new AddWire(id, placed, "core.wire", null, from, CircuitPoint.AtHole(Board, rail)));
        PowerWire(90, CircuitPoint.AtPin(Power, 1), "bp1");
        PowerWire(91, CircuitPoint.AtPin(Power, 2), "bn1");
        PowerWire(92, CircuitPoint.AtHole(Board, "bp50"), "tp50");
        PowerWire(93, CircuitPoint.AtHole(Board, "bn50"), "tn50");

        Wire("VDD", "bp2");
        Wire("VSS", "tn2");
        Wire("RDY", "bp3");
        Wire("IRQB", "bp4");
        Wire("NMIB", "bp5");
        Wire("BE", "tp2");
        Wire("SOB", "tp3");
    }

    /// <summary>What <see cref="PlaceMainBuild"/> buys, in cents: the breadboard, the power module, the CPU and eleven wires.</summary>
    internal static long MainBuildCost => Price("core.breadboard") + Price("core.power-module") + Price("core.w65c02s") + 11 * Price("core.wire");

    /// <summary>The price of one copy of a part at its lowest grade, in cents.</summary>
    internal static long Price(string partId)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet(partId, out var part));
        return part.Data.LowestGrade.Price.Cents;
    }

    /// <summary>Buys copies of a part at its lowest grade, as the player does in the Shop.</summary>
    internal static void Buy(FakeClient client, string partId, int count = 1)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet(partId, out var part));
        client.Send(id => new Buy(id, partId, part.Data.LowestGrade.Id, count));
    }

    private static int Pin(string name)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.w65c02s", out var cpu));
        return cpu.Data.Pins.Single(pin => pin.Name == name).Number;
    }
}
