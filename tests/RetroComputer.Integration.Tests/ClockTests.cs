using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The second tech of a career, <em>Clock</em>, played through the three channels on the real logic thread, with
/// the core mod: scenarios, stage 1, step 4. The clock module is plugged into row j from column 40 (GND, +5V, CLK),
/// its strips wired to the bottom rails and to PHI2.
/// </summary>
public sealed class ClockTests : IDisposable
{
    private const int Board = 1, Cpu = 3, Clock = 4;
    private const long Millisecond = 1_000_000;

    /// <summary>How long the clock module's pulse lasts in step mode.</summary>
    private const long Pulse = 20 * Millisecond;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Placing_the_processor_unlocks_Clock_which_hands_out_the_clock_module_and_20()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());
        client.WaitFor(_ => true);

        TheBareProcessorTests.PlaceMainBuild(client);
        var built = client.WaitForAllCommands();

        Assert.Contains(new TechUnlocked("core.clock", "core.tech.clock"), client.Events);
        Assert.Equal(["core.clock", "core.the-bare-processor"], built.Career.UnlockedTechs);
        Assert.Equal(new Money(4000), built.Career.Money);
        Assert.Equal(1, built.Career.Inventory["core.clock-module"]);
        Assert.Equal("slow", built.Career.EquipmentGrades["core.clock-module"]);
    }

    [Fact]
    public void Wired_to_PHI2_the_clock_moves_the_address_bus_at_its_rhythm_and_a_press_in_step_mode_advances_one_cycle()
    {
        // Ten looks per bus cycle, however busy the machine: none goes by unseen.
        using var client = new FakeClient(CoreMod.Loaded, new Career(), timePerLook: TimeSpan.FromMilliseconds(10));
        client.WaitFor(_ => true);
        TheBareProcessorTests.PlaceMainBuild(client);
        PlaceClock(client);
        client.Send(id => new SetControl(id, Clock, "frequency", 3));
        client.WaitForAllCommands();
        Assert.Empty(client.Events.OfType<Rejected>());

        // Run mode at 10 Hz: a falling edge, and a new bus cycle, every 100 ms.
        client.Send(id => new SetPower(id, On: true));
        var samples = Watch(client, until: 650 * Millisecond);
        var running = AddressesPerCycle(samples, cycles: 6);
        var changes = Changes(samples);
        Assert.InRange(changes, 3, 7);

        // Operating a control while it runs leaves the trial running.
        var before = client.WaitForAllCommands();
        client.Send(id => new SetControl(id, Clock, "frequency", 2));
        var after = client.WaitForAllCommands();
        Assert.Equal(before.TrialsBrokenAt, after.TrialsBrokenAt);

        // The same run again in step mode: each press gives exactly the next bus cycle.
        client.Send(id => new SetPower(id, On: false));
        client.Send(id => new SetControl(id, Clock, "step-mode", 1));
        client.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        var stepping = new List<int> { Address(client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0)) };
        var idle = client.WaitFor(snapshot => snapshot.SimulatedTime > 300 * Millisecond);
        Assert.Equal(stepping[0], Address(idle));
        for (var press = 1; press < running.Count; press++)
        {
            client.Send(id => new SetControl(id, Clock, "step", 1));
            client.Send(id => new SetControl(id, Clock, "step", 0));
            var pressedAt = client.WaitForAllCommands().SimulatedTime;
            stepping.Add(Address(client.WaitFor(snapshot => snapshot.SimulatedTime > pressedAt + Pulse + 5 * Millisecond)));
        }

        Assert.Equal(running, stepping);
        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Empty(client.Events.OfType<PartExceptionThrown>());
    }

    [Fact]
    public void The_clock_module_s_control_values_and_grade_come_back_with_the_saved_career()
    {
        var data = new DataFolder(_folder);
        using (var client = new FakeClient(CoreMod.Loaded, career: null, data))
        {
            client.Send(id => new NewCareer(id));
            TheBareProcessorTests.PlaceMainBuild(client);
            PlaceClock(client);
            client.Send(id => new SetControl(id, Clock, "frequency", 2));
            client.Send(id => new SetControl(id, Clock, "step-mode", 1));
            client.WaitForAllCommands();
        }

        var saved = Assert.Single(data.ListCareers());
        using var reopened = new FakeClient(CoreMod.Loaded, career: null, data);
        reopened.Send(id => new OpenCareer(id, saved.Id));
        var opened = reopened.WaitForAllCommands();

        var clock = opened.Topology.Parts.Single(part => part.Part.Id == Clock);
        Assert.Equal([2, 1, 0], clock.ControlValues);
        Assert.Equal("slow", clock.Part.Grade);
        Assert.Equal("slow", opened.Career.EquipmentGrades["core.clock-module"]);
    }

    /// <summary>Plugs the clock module into row j from column 40 and wires GND, +5 V and CLK, the last to PHI2's strip; RESB is tied high.</summary>
    private static void PlaceClock(FakeClient client)
    {
        client.WaitForAllCommands(snapshot => snapshot.Career.Inventory.ContainsKey("core.clock-module"));
        client.Send(id => new PlacePart(id, Clock, "core.clock-module", "slow", new WorkbenchPoint(3900, 1400),
            [new(1, Board, "j40"), new(2, Board, "j41"), new(3, Board, "j42")]));
        var wire = 30;
        void Wire(string from, string to)
        {
            var placed = wire++;
            client.Send(id => new AddWire(id, placed, "core.wire", null, CircuitPoint.AtHole(Board, from), CircuitPoint.AtHole(Board, to)));
        }
        Wire("i40", "bn10");
        Wire("i41", "bp10");
        Wire("i42", "a13");   // PHI2, pin 37, sits at e13.
        Wire("a10", "tp4");   // RESB, pin 40, sits at e10.
    }

    /// <summary>Snapshots taken until simulated time passes <paramref name="until"/>: each one's time and the address the CPU shows.</summary>
    private static List<(long Time, int Address)> Watch(FakeClient client, long until)
    {
        var samples = new List<(long, int)>();
        client.WaitFor(snapshot =>
        {
            if (snapshot.IsPowered && snapshot.SimulatedTime > 0)
                samples.Add((snapshot.SimulatedTime, Address(snapshot)));
            return snapshot.SimulatedTime > until;
        });
        return samples;
    }

    /// <summary>The address of each bus cycle in run mode at 10 Hz: cycle k runs from k × 100 ms to the next falling edge.</summary>
    private static List<int> AddressesPerCycle(List<(long Time, int Address)> samples, int cycles)
    {
        var addresses = new List<int>();
        for (var cycle = 0; cycle < cycles; cycle++)
        {
            var (start, end) = (cycle * 100 * Millisecond + 5 * Millisecond, (cycle + 1) * 100 * Millisecond - 5 * Millisecond);
            var inCycle = samples.Where(sample => sample.Time > start && sample.Time < end).Select(sample => sample.Address).Distinct().ToList();
            addresses.Add(Assert.Single(inCycle));
        }
        return addresses;
    }

    private static int Changes(List<(long Time, int Address)> samples)
    {
        var changes = 0;
        for (var i = 1; i < samples.Count; i++)
            changes += samples[i].Address != samples[i - 1].Address ? 1 : 0;
        return changes;
    }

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
