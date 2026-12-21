using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The fourth tech of a career, <em>Bus monitor</em>, played through the three channels on the real logic thread, with
/// the core mod: scenarios, stage 1, steps 7 to 11. The Arduino Mega lies off the breadboard; its pins are wired from
/// row a (top strips) or row h (bottom strips) of each CPU line, its GND to the top − rail. Each data line is tied to
/// a rail through a 1 kΩ resistor planted from row c of its strip, so that the data bus reads <c>$EA</c>.
/// </summary>
public sealed class BusMonitorTests
{
    private const int Board = 1, Clock = 4, Button = 6, Arduino = 7;
    private const long Millisecond = 1_000_000;

    /// <summary>The CPU's pin 1 sits at column 10: pins 1 to 20 at f10 to f29, pins 21 to 40 at e29 to e10.</summary>
    private const int Column = 10;

    [Fact]
    public void Placing_the_push_button_unlocks_Bus_monitor_which_puts_the_Arduino_Mega_on_sale_and_pays_20()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());
        client.WaitFor(_ => true);

        TheBareProcessorTests.PlaceMainBuild(client);
        ResetTests.PlaceClock(client);
        ResetTests.PlaceReset(client);
        var built = client.WaitForAllCommands(snapshot => snapshot.Career.UnlockedTechs.Contains("core.bus-monitor"));

        Assert.Contains(new TechUnlocked("core.bus-monitor", "core.tech.bus-monitor"), client.Events);
        Assert.Equal(0, built.Career.Copies("core.arduino-mega"));
        Assert.Equal(new Money(8000 - TheBareProcessorTests.MainBuildCost - ResetTests.ClockCost - ResetTests.ResetCost), built.Career.Money);
    }

    [Fact]
    public void Stepped_after_a_reset_the_Arduino_logs_the_vector_at_FFFC_FFFD_then_a_fetch_of_EA_every_two_cycles_from_EAEA()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());
        client.WaitFor(_ => true);
        TheBareProcessorTests.PlaceMainBuild(client);
        ResetTests.PlaceClock(client);
        ResetTests.PlaceReset(client);
        PlaceArduino(client);
        HardWireEA(client);
        client.Send(id => new SetControl(id, Clock, "step-mode", 1));
        client.Send(id => new SetPower(id, On: true));
        client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
        Assert.Empty(client.Events.OfType<Rejected>());

        // Powering on, the Arduino may catch the clock line before the module drives it: a cycle of noise.
        var atPowerOn = Cycles(client.WaitForAllCommands()).Length;
        client.Send(id => new SetControl(id, Button, "press", 1));
        Step(client);
        Step(client);
        client.Send(id => new SetControl(id, Button, "press", 0));
        (int Address, int Data, int ReadWrite)[] cycles = [];
        for (var pulse = 0; pulse < 16; pulse++)
            cycles = Step(client);

        Assert.Equal(atPowerOn + 18, cycles.Length);
        cycles = cycles[atPowerOn..];
        var vector = Array.FindIndex(cycles, cycle => cycle.Address == 0xFFFC);
        Assert.True(vector > 0, string.Join(", ", cycles.Select(cycle => $"{cycle.Address:X4} {cycle.Data:X2} {cycle.ReadWrite}")));
        Assert.Equal([(0xFFFC, 0xEA, 1), (0xFFFD, 0xEA, 1)], cycles[vector..(vector + 2)]);
        var nops = cycles[(vector + 2)..];
        Assert.True(nops.Length >= 8);
        // A NOP takes two cycles: its fetch, then a read of the next address, where the next NOP is fetched.
        for (var j = 0; 2 * j < nops.Length; j++)
        {
            Assert.Equal((0xEAEA + j, 0xEA, 1), nops[2 * j]);
            if (2 * j + 1 < nops.Length)
                Assert.Equal((0xEAEA + j + 1, 0xEA, 1), nops[2 * j + 1]);
        }
        Assert.Empty(client.Events.OfType<ShortCircuit>());
        Assert.Empty(client.Events.OfType<PartExceptionThrown>());
    }

    /// <summary>Gives one pulse of the clock module's step button and returns every cycle the Arduino logged so far, oldest first.</summary>
    private static (int Address, int Data, int ReadWrite)[] Step(FakeClient client)
    {
        client.Send(id => new SetControl(id, Clock, "step", 1));
        client.Send(id => new SetControl(id, Clock, "step", 0));
        var pressedAt = client.WaitForAllCommands().SimulatedTime;
        var snapshot = client.WaitFor(each => each.SimulatedTime > pressedAt + 25 * Millisecond);
        return Cycles(snapshot);
    }

    /// <summary>The cycles the Arduino logged, oldest first, read from its reading in the snapshot.</summary>
    private static (int Address, int Data, int ReadWrite)[] Cycles(Snapshot snapshot)
    {
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Arduino);
        var reading = snapshot.Readings.Slice(part.ReadingOffset, part.Data.Reading!.Size);
        var layout = part.Data.Reading;
        var ring = layout.Fields.Single(field => field.Id == "address").Length;
        var count = (int)reading[layout.Offset("count")];
        Assert.True(count <= ring);
        var cycles = new (int, int, int)[count];
        for (var k = 0; k < count; k++)
        {
            cycles[k] = ((int)reading[layout.Offset("address") + k], (int)reading[layout.Offset("data") + k], (int)reading[layout.Offset("rw") + k]);
        }
        return cycles;
    }

    /// <summary>
    /// Lays the Arduino beside the breadboard and wires it as the scenario does: the sixteen address lines, A15 on pin
    /// 22 down to A0 on pin 52; the clock on pin 2; GND to the top − rail; the eight data lines, D7 on pin 39 down to D0
    /// on pin 53; R/W on pin 3.
    /// </summary>
    internal static void PlaceArduino(FakeClient client)
    {
        client.WaitForAllCommands(snapshot => snapshot.Career.UnlockedTechs.Contains("core.bus-monitor"));
        TheBareProcessorTests.Buy(client, "core.arduino-mega");
        TheBareProcessorTests.Buy(client, "core.wire", 40);
        client.Send(id => new PlacePart(id, Arduino, "core.arduino-mega", null, new WorkbenchPoint(1000, -3000)));

        var wire = 50;
        void Wire(string hole, int pin)
        {
            var placed = wire++;
            client.Send(id => new AddWire(id, placed, "core.wire", null, CircuitPoint.AtHole(Board, hole), CircuitPoint.AtPin(Arduino, pin)));
        }

        for (var bit = 15; bit >= 0; bit--)
        {
            var cpuPin = bit <= 11 ? 9 + bit : 22 + bit - 12;
            Wire(HoleOf(cpuPin, top: "a", bottom: "h"), 22 + 2 * (15 - bit));
        }
        Wire("b13", 2);                       // PHI2's strip, where the clock module's CLK arrives.
        var ground = wire++;
        client.Send(id => new AddWire(id, ground, "core.wire", null, CircuitPoint.AtHole(Board, "tn20"), CircuitPoint.AtPin(Arduino, 74)));
        for (var bit = 7; bit >= 0; bit--)
            Wire(HoleOf(33 - bit, top: "a", bottom: "h"), 39 + 2 * (7 - bit));
        Wire(HoleOf(34, top: "a", bottom: "h"), 3);
    }

    /// <summary>
    /// <c>$EA</c>, <c>%11101010</c>, on the data bus: each line through a 1 kΩ resistor from row c of its strip to the
    /// rail hole above it, + for a 1, − for a 0.
    /// </summary>
    internal static void HardWireEA(FakeClient client)
    {
        (int Bit, string Rail)[] ties = [(7, "tp19"), (6, "tp18"), (5, "tp17"), (4, "tn16"), (3, "tp16"), (2, "tn15"), (1, "tp14"), (0, "tn13")];
        TheBareProcessorTests.Buy(client, "core.resistor-1k", 8);
        var placed = 80;
        foreach (var (bit, rail) in ties)
        {
            var column = Column + 40 - (33 - bit);
            var id = placed++;
            client.Send(command => new PlacePart(command, id, "core.resistor-1k", null, default, [new(1, Board, $"c{column}"), new(2, Board, rail)]));
        }
    }

    private static string HoleOf(int cpuPin, string top, string bottom) =>
        cpuPin <= 20 ? $"{bottom}{Column + cpuPin - 1}" : $"{top}{Column + 40 - cpuPin}";
}
