using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The third tech of a career, <em>Reset</em>, played through the three channels on the real logic thread, with the
/// core mod: scenarios, stage 1, step 5. RESB, pin 40, sits at e10: a 1 kΩ resistor from b10 to b5, whose strip is
/// wired to the top + rail, pulls it up; the push-button straddles the groove at columns 6 and 7, its column 6 wired
/// to RESB's strip and its column 7 to the top − rail.
/// </summary>
public sealed class ResetTests
{
    private const int Board = 1, Cpu = 3, Clock = 4, Pull = 5, Button = 6;
    private const long Millisecond = 1_000_000;

    /// <summary>How long the clock module's pulse lasts in step mode.</summary>
    private const long Pulse = 20 * Millisecond;

    [Fact]
    public void Placing_the_clock_module_unlocks_Reset_which_puts_resistors_and_a_push_button_on_sale_and_pays_20()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());
        client.WaitFor(_ => true);

        TheBareProcessorTests.PlaceMainBuild(client);
        PlaceClock(client);
        var built = client.WaitForAllCommands();

        Assert.Contains(new TechUnlocked("core.reset", "core.tech.reset"), client.Events);
        Assert.Equal(["core.clock", "core.reset", "core.the-bare-processor"], built.Career.UnlockedTechs);
        Assert.Equal(new Money(6000 - TheBareProcessorTests.MainBuildCost - ClockCost), built.Career.Money);
        Assert.Equal(0, built.Career.Copies("core.resistor-1k"));
        Assert.Equal(0, built.Career.Copies("core.push-button"));
    }

    [Fact]
    public void The_pull_up_holds_RESB_at_1_and_the_button_pressed_takes_it_to_0()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());
        client.WaitFor(_ => true);
        TheBareProcessorTests.PlaceMainBuild(client);
        PlaceClock(client);
        PlaceReset(client);
        client.Send(id => new SetPower(id, On: true));
        var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);

        Assert.Equal(NetValue.Weak1, Resb(on));

        client.Send(id => new SetControl(id, Button, "press", 1));
        var pressed = client.WaitForAllCommands();
        Assert.Equal(NetValue.Strong0, Resb(pressed));
        Assert.Equal(on.Topology.NetCount, pressed.Topology.NetCount);
        Assert.Equal(on.TrialsBrokenAt, pressed.TrialsBrokenAt);

        client.Send(id => new SetControl(id, Button, "press", 0));
        Assert.Equal(NetValue.Weak1, Resb(client.WaitForAllCommands()));
        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Empty(client.Events.OfType<ShortCircuit>());
    }

    [Fact]
    public void Released_the_processor_runs_its_seven_cycle_reset_and_reads_its_vector_at_FFFC_and_FFFD()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());
        client.WaitFor(_ => true);
        TheBareProcessorTests.PlaceMainBuild(client);
        PlaceClock(client);
        PlaceReset(client);
        client.Send(id => new SetControl(id, Clock, "step-mode", 1));
        client.Send(id => new SetPower(id, On: true));
        client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);

        // Held: each pulse starts the reset again, at the program counter.
        client.Send(id => new SetControl(id, Button, "press", 1));
        var held = new[] { Step(client), Step(client) };
        Assert.Equal(held[0], held[1]);
        client.Send(id => new SetControl(id, Button, "press", 0));

        // Released: the six cycles left, one per pulse.
        var cycles = new List<int> { held[1] };
        for (var pulse = 0; pulse < 6; pulse++)
            cycles.Add(Step(client));

        Assert.Equal(held[1], cycles[1]);
        Assert.All(cycles[2..5], address => Assert.Equal(0x01, address >> 8));
        // The stack pointer comes up at chance, and wraps around within page 1: below $0100 comes $01FF.
        Assert.Equal([StackBelow(cycles[2], 1), StackBelow(cycles[2], 2)], cycles[3..5]);
        Assert.Equal([0xFFFC, 0xFFFD], cycles[5..7]);
        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Empty(client.Events.OfType<PartExceptionThrown>());
    }

    /// <summary>The address <paramref name="count"/> bytes further down the stack, which stays in page 1.</summary>
    private static int StackBelow(int address, int count) => 0x0100 | ((address - count) & 0xFF);

    /// <summary>Presses the clock module's step button once and returns the address the processor shows after the pulse.</summary>
    private static int Step(FakeClient client)
    {
        client.Send(id => new SetControl(id, Clock, "step", 1));
        client.Send(id => new SetControl(id, Clock, "step", 0));
        var pressedAt = client.WaitForAllCommands().SimulatedTime;
        return Address(client.WaitFor(snapshot => snapshot.SimulatedTime > pressedAt + Pulse + 5 * Millisecond));
    }

    /// <summary>What <see cref="PlaceClock"/> buys, in cents: the clock module and ten wires.</summary>
    internal static long ClockCost => TheBareProcessorTests.Price("core.clock-module") + 10 * TheBareProcessorTests.Price("core.wire");

    /// <summary>What <see cref="PlaceReset"/> buys, in cents: a 1k resistor, the push button and ten wires.</summary>
    internal static long ResetCost => TheBareProcessorTests.Price("core.resistor-1k") + TheBareProcessorTests.Price("core.push-button") + 10 * TheBareProcessorTests.Price("core.wire");

    /// <summary>Plugs the clock module into row j from column 40 and wires GND, +5 V and CLK, the last to PHI2's strip; RESB is left to the reset circuit.</summary>
    internal static void PlaceClock(FakeClient client)
    {
        client.WaitForAllCommands(snapshot => snapshot.Career.UnlockedTechs.Contains("core.clock"));
        TheBareProcessorTests.Buy(client, "core.clock-module");
        TheBareProcessorTests.Buy(client, "core.wire", 10);
        client.Send(id => new PlacePart(id, Clock, "core.clock-module", "slow", new WorkbenchPoint(3900, 1400),
            [new(1, Board, "j40"), new(2, Board, "j41"), new(3, Board, "j42")]));
        Wire(client, 30, "i40", "bn10");
        Wire(client, 31, "i41", "bp10");
        Wire(client, 32, "i42", "a13");   // PHI2, pin 37, sits at e13.
    }

    /// <summary>The reset circuit: the pull-up from RESB's strip to column 5, wired to +5 V, and the button to ground.</summary>
    internal static void PlaceReset(FakeClient client)
    {
        client.WaitForAllCommands(snapshot => snapshot.Career.UnlockedTechs.Contains("core.reset"));
        TheBareProcessorTests.Buy(client, "core.resistor-1k");
        TheBareProcessorTests.Buy(client, "core.push-button");
        TheBareProcessorTests.Buy(client, "core.wire", 10);
        client.Send(id => new PlacePart(id, Pull, "core.resistor-1k", null, default, [new(1, Board, "b10"), new(2, Board, "b5")]));
        Wire(client, 40, "a5", "tp5");
        client.Send(id => new PlacePart(id, Button, "core.push-button", null, default,
            [new(1, Board, "f6"), new(2, Board, "f7"), new(3, Board, "e7"), new(4, Board, "e6")]));
        Wire(client, 41, "c10", "c6");
        Wire(client, 42, "a7", "tn7");
    }

    private static void Wire(FakeClient client, int placed, string from, string to) =>
        client.Send(id => new AddWire(id, placed, "core.wire", null, CircuitPoint.AtHole(Board, from), CircuitPoint.AtHole(Board, to)));

    private static NetValue Resb(Snapshot snapshot) => FakeClient.ValueAtPin(snapshot, Cpu, 40);

    /// <summary>The address on A0–A15 in a snapshot, each line read at its pin of the CPU.</summary>
    private static int Address(Snapshot snapshot)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.w65c02s", out var cpu));
        var address = 0;
        for (var bit = 0; bit < 16; bit++)
        {
            var pin = cpu.Data.Pins.Single(each => each.Name == $"A{bit}").Number;
            var value = FakeClient.ValueAtPin(snapshot, Cpu, pin);
            Assert.True(value.IsHigh() || value.IsLow(), $"A{bit} is {value}");
            address |= value.IsHigh() ? 1 << bit : 0;
        }
        return address;
    }
}
