using RetroComputer.Modding;

namespace RetroComputer.Simulation.Tests;

/// <summary>The player operates a part's control while the build runs: the chip reads it and hears of it, at no simulated delay.</summary>
public sealed class ControlTests
{
    /// <summary>A lever driving OUT from its switch, strongly at the grade "strong", weakly otherwise.</summary>
    private static readonly PartData LeverData = new(
        "test.lever", "test.part.lever",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(1),
        grades: [new("weak", "test.grade.weak", new Money(1)), new("strong", "test.grade.strong", new Money(2))],
        controls: [new ControlData("on", "test.control.on", ControlKind.Switch)]);

    [Fact]
    public void A_control_set_on_the_engine_reaches_the_chip_which_drives_from_it_and_its_grade()
    {
        var lever = new Lever();
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit([new CircuitPart(1, LeverData, lever, Grade: LeverData.Grade("strong"), Controls: [1])], []));
        Assert.Equal(NetValue.Strong1, engine.Read(CircuitPoint.AtPin(1, 1)));

        engine.SetControl(1, 0, 0);

        Assert.Equal(NetValue.Strong0, engine.Read(CircuitPoint.AtPin(1, 1)));
        Assert.Equal(0, engine.Now);
        Assert.Equal(1, lever.ControlsChanged);

        engine.SetControl(1, 0, 0);
        Assert.Equal(1, lever.ControlsChanged);
        Assert.Throws<ArgumentException>(() => engine.SetControl(2, 0, 1));
        Assert.Throws<ArgumentException>(() => engine.SetControl(1, 1, 1));
    }

    [Fact]
    public void A_part_staying_in_place_keeps_its_control_values_across_a_recompilation()
    {
        var lever = new Lever();
        var engine = new SimulationEngine(seed: 1);
        var circuit = new Circuit([new CircuitPart(1, LeverData, lever)], []);
        engine.Load(circuit);
        Assert.Equal(NetValue.Weak0, engine.Read(CircuitPoint.AtPin(1, 1)));

        engine.SetControl(1, 0, 1);
        engine.Load(circuit);

        Assert.Equal(NetValue.Weak1, engine.Read(CircuitPoint.AtPin(1, 1)));
    }

    [Fact]
    public void An_instrument_s_reading_is_what_its_chip_wrote_and_stays_while_it_stays_in_place()
    {
        var counter = new EdgeCounter();
        var clock = new Clock();
        var engine = new SimulationEngine(seed: 1);
        var circuit = new Circuit(
            [new CircuitPart(1, TestParts.ClockData, clock), new CircuitPart(2, TestParts.EdgeCounterData, counter)],
            [new CircuitWire(1, CircuitPoint.AtPin(1, 1), CircuitPoint.AtPin(2, 1))]);
        engine.Load(circuit);
        var atPowerOn = engine.ReadingOf(2)[0]; // IN floats for a moment, and may read a 1.

        engine.Advance(4 * Clock.HalfPeriodNs);
        engine.Load(circuit);
        engine.Advance(2 * Clock.HalfPeriodNs);

        Assert.Equal([atPowerOn + 3], engine.ReadingOf(2).ToArray());
        Assert.True(engine.ReadingOf(1).IsEmpty);
        Assert.True(engine.ReadingOf(99).IsEmpty);
    }

    private sealed class Lever : IChip
    {
        public int ControlsChanged { get; private set; }

        public void OnInputsChanged(IChipContext context) => Drive(context);

        public void OnControlChanged(IChipContext context, int control)
        {
            ControlsChanged++;
            Drive(context);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        private static void Drive(IChipContext context)
        {
            var strong = context.Grade?.Id == "strong";
            context.Drive(1, context.Control(0) == 1 ? (strong ? NetValue.Strong1 : NetValue.Weak1) : (strong ? NetValue.Strong0 : NetValue.Weak0));
        }
    }
}
