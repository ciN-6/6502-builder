using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The expected connections the core mod declares for <em>A hard-wired NOP</em> and <em>A ROM full of instructions</em>,
/// evaluated on the real Topology of the reference build of each tech: every declared pin the figures highlight is right,
/// and a few edits of the build turn pins yellow or red as the issue says.
/// </summary>
public sealed class ExpectedConnectionsReferenceBuildTests : IDisposable
{
    private const string Nop = "core.hard-wired-nop", Rom = "core.rom-full-of-instructions", RamTech = "core.ram-for-stack", Ram = "core.as6c62256";
    private const string Cpu = "core.w65c02s", Eeprom = "core.at28c256", Via = "core.w65c22", Gate = "core.74hc1g00", Quad = "core.74hc00";
    private const int Breadboard = 1, Button = 6, ButtonWire = 41, GateToCeWire = 204;

    /// <summary>The pins each <c>pinout</c> figure of the two techs highlights, by figure of the Markdown, minus the ones left to a problem.</summary>
    private static readonly int[] CpuPins = [2, 4, 6, 8, 21, 36, 38, 37, 40, 26, 27, 28, 29, 30, 31, 32, 33, 34];
    private static readonly int[] DataPins = [26, 27, 28, 29, 30, 31, 32, 33];
    private static readonly int[] EepromPins = [14, 20, 22, 27, 28];
    private static readonly int[] GatePins = [1, 2, 3, 4, 6];
    private static readonly int[] ViaPins = [1, 20, 22, 25, 34, 35, 36, 37, 38];
    private static readonly int[] QuadPins = [7, 14];
    private static readonly int[] RamPins = [14, 20, 22, 27, 28];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly List<LogicLoop> _loops = [];
    private long _command = 100;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private LogicLoop Load(string reference)
    {
        var data = new DataFolder(_folder);
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", reference);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(reference, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(reference), overwrite: true);
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(reference, "main"), overwrite: true);
        var career = data.LoadCareer(reference, CoreMod.Loaded.Parts);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);
        loop.RunSlice();
        _loops.Add(loop);
        return loop;
    }

    private Topology TopologyOf(LogicLoop loop)
    {
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return snapshot.Topology;
    }

    private IReadOnlyDictionary<int, PinState> States(LogicLoop loop, string techId, string partId, int[] pins)
    {
        var expected = CoreMod.Loaded.Techs.Techs.Single(tech => tech.Id == techId).ExpectedConnections;
        Assert.NotNull(expected);
        return ExpectedConnectionsEvaluator.Evaluate(expected, TopologyOf(loop), partId, pins);
    }

    private void Send(LogicLoop loop, params Func<long, Command>[] commands)
    {
        foreach (var command in commands)
            loop.Send(command(++_command));
    }

    private static void AssertAll(PinState expected, IReadOnlyDictionary<int, PinState> states, params int[] pins)
    {
        foreach (var pin in pins)
            Assert.True(states[pin] == expected, $"Pin {pin}: {states[pin]}, expected {expected}.");
    }

    [Fact]
    public void On_the_reference_build_of_A_hard_wired_NOP_every_declared_pin_of_the_processor_figures_is_right()
    {
        var states = States(Load("hard-wired-nop"), Nop, Cpu, CpuPins);

        AssertAll(PinState.Right, states, CpuPins);
    }

    [Fact]
    public void On_the_reference_builds_of_A_ROM_full_of_instructions_every_declared_pin_of_its_figures_is_right()
    {
        // The 74HC00 at the optional last step, and the two 74HC1G00 of the main way: each figure on the build that has the chip.
        var quad = Load("rom-full-of-instructions");
        AssertAll(PinState.Right, States(quad, Rom, Eeprom, EepromPins), EepromPins);
        AssertAll(PinState.Right, States(quad, Rom, Via, ViaPins), ViaPins);
        AssertAll(PinState.Right, States(quad, Rom, Quad, QuadPins), QuadPins);

        var gates = Load("rom-full-of-instructions-1g00");
        AssertAll(PinState.Right, States(gates, Rom, Eeprom, EepromPins), EepromPins);
        AssertAll(PinState.Right, States(gates, Rom, Via, ViaPins), ViaPins);
    }

    [Fact]
    public void The_pins_left_to_a_problem_stay_yellow_on_the_reference_build_whatever_is_joined_to_them()
    {
        var states = States(Load("rom-full-of-instructions-1g00"), Rom, Via, [23, 24]);

        AssertAll(PinState.Pending, states, 23, 24);
    }

    [Fact]
    public void Taking_the_reset_button_wire_off_RESB_leaves_it_yellow_and_putting_it_back_makes_it_right()
    {
        var loop = Load("hard-wired-nop");

        // The wire from RESB's strip to one side of the reset button: the pull-up resistor is all that is left.
        Send(loop, id => new RemoveWire(id, ButtonWire));

        AssertAll(PinState.Pending, States(loop, Nop, Cpu, [40]), 40);
        AssertAll(PinState.Right, States(loop, Nop, Cpu, [2, 8, 21]), 2, 8, 21);

        Send(loop, id => new AddWire(id, 530, "core.wire", null, CircuitPoint.AtHole(Breadboard, "c10"), CircuitPoint.AtHole(Breadboard, "c6")));

        AssertAll(PinState.Right, States(loop, Nop, Cpu, [40]), 40);
    }

    [Fact]
    public void Wiring_D0_to_the_plus_rail_makes_it_wrong()
    {
        var loop = Load("hard-wired-nop");

        // D0 is on strip 17 (rows a-e); the rail is the top plus row of the second board half, joined to the power module.
        Send(loop, id => new AddWire(id, 500, "core.wire", null, CircuitPoint.AtHole(Breadboard, "d17"), CircuitPoint.AtHole(Breadboard, "tp30")));

        var states = States(loop, Nop, Cpu, CpuPins);
        Assert.Equal(PinState.Wrong, states[33]);
        Assert.Equal(PinState.Right, states[32]);
        Assert.Equal(PinState.Right, states[40]);
    }

    [Fact]
    public void Pressing_the_reset_button_changes_no_color()
    {
        var loop = Load("hard-wired-nop");
        var before = States(loop, Nop, Cpu, CpuPins).OrderBy(pair => pair.Key).ToArray();

        Send(loop, id => new SetControl(id, Button, "press", 1));
        var pressed = States(loop, Nop, Cpu, CpuPins).OrderBy(pair => pair.Key).ToArray();
        Send(loop, id => new SetControl(id, Button, "press", 0));
        var released = States(loop, Nop, Cpu, CpuPins).OrderBy(pair => pair.Key).ToArray();

        Assert.Equal(before, pressed);
        Assert.Equal(before, released);
        Assert.All(before, pair => Assert.Equal(PinState.Right, pair.Value));
    }

    [Theory]
    [InlineData("ram-for-stack")]
    [InlineData("ram-for-stack-74hc00")]
    public void On_the_reference_builds_of_RAM_for_the_stack_the_five_pins_of_the_RAM_figure_are_right_with_a_74HC1G00_or_a_gate_of_the_74HC00(string reference)
    {
        var loop = Load(reference);

        AssertAll(PinState.Right, States(loop, RamTech, Ram, RamPins), RamPins);
    }

    [Fact]
    public void The_RAM_s_CE_is_yellow_in_the_air_and_red_on_either_rail_and_the_other_pins_stay_right()
    {
        var loop = Load("ram-for-stack");
        const int CeWire = 927, Board = 95;

        // The gate's output wire out: CE is joined to nothing.
        Send(loop, id => new RemoveWire(id, CeWire));
        Assert.Equal(PinState.Pending, States(loop, RamTech, Ram, RamPins)[20]);
        AssertAll(PinState.Right, States(loop, RamTech, Ram, RamPins), 14, 22, 27, 28);

        // CE on the plus rail, then on the minus rail: red both times.
        Send(loop, id => new AddWire(id, 520, "core.wire", null, CircuitPoint.AtHole(Board, "a18"), CircuitPoint.AtHole(Breadboard, "tp44")));
        Assert.Equal(PinState.Wrong, States(loop, RamTech, Ram, RamPins)[20]);
        Send(loop, id => new RemoveWire(id, 520));
        TopologyOf(loop);
        Send(loop, id => new AddWire(id, 521, "core.wire", null, CircuitPoint.AtHole(Board, "a18"), CircuitPoint.AtHole(Breadboard, "tn44")));
        Assert.Equal(PinState.Wrong, States(loop, RamTech, Ram, RamPins)[20]);
    }

    [Fact]
    public void The_EEPROM_s_CE_is_right_tied_low_then_right_on_the_NAND_output()
    {
        var gates = Load("rom-full-of-instructions-1g00");
        Assert.Equal(PinState.Right, States(gates, Rom, Eeprom, [20])[20]);

        // Take the wire from the gate's output to CE out: CE is joined to nothing. Then tie CE to the minus rail.
        Send(gates, id => new RemoveWire(id, GateToCeWire));
        Assert.Equal(PinState.Pending, States(gates, Rom, Eeprom, [20])[20]);
        Send(gates, id => new AddWire(id, 520, "core.wire", null, CircuitPoint.AtHole(Breadboard, "a53"), CircuitPoint.AtHole(Breadboard, "tn31")));
        AssertAll(PinState.Right, States(gates, Rom, Eeprom, EepromPins), EepromPins);

        // And to the plus rail instead: wrong.
        Send(gates, id => new RemoveWire(id, 520));
        TopologyOf(gates);
        Send(gates, id => new AddWire(id, 521, "core.wire", null, CircuitPoint.AtHole(Breadboard, "a53"), CircuitPoint.AtHole(Breadboard, "tp32")));
        Assert.Equal(PinState.Wrong, States(gates, Rom, Eeprom, [20])[20]);
    }

    private sealed class HandClock : TimeProvider
    {
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => 0;

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch;
    }
}
