using RetroComputer.Modding;
using static RetroComputer.Simulation.CircuitPoint;

namespace RetroComputer.Simulation.Tests;

/// <summary>Analog nets on the engine: what chips and judges read in volts and amperes, and when they are called.</summary>
public sealed class AnalogTests
{
    private const int Supply = 1;
    private const double OneMillivolt = 0.001;

    private static readonly PartData LedData = new(
        "test.led", "test.part.led",
        [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1), analogElements: [new OneWayElementData(1, 2, 2, 10)]);

    /// <summary>A meter whose pin takes a voltage and loads nothing.</summary>
    private static readonly PartData MeterData = new(
        "test.meter", "test.part.meter", [new(1, "IN", PinKind.Analog)], new ModulePackage(1), new Money(1));

    /// <summary>An output behind 50 Ω.</summary>
    private static readonly PartData OutputData = new(
        "test.output", "test.part.output", [new(1, "OUT", PinKind.TriState) { OutputOhms = 50 }], new ModulePackage(1), new Money(1));

    /// <summary>A pin whose voltage a control sets, one volt a position, behind 1 kΩ.</summary>
    private static readonly PartData DialData = new(
        "test.dial", "test.part.dial", [new(1, "OUT", PinKind.Analog)], new ModulePackage(1), new Money(1),
        controls: [new ControlData("volts", "test.control.volts", ControlKind.Selector, ["0", "1", "2", "3", "4", "5"])],
        analogElements: [new SourceElementData(1, 0.001, 0)]);

    [Fact]
    public void Two_resistors_divide_the_supply_and_a_chip_reads_the_voltage()
    {
        var meter = new Recorder();
        var engine = Run([Resistor(2, 1000), Resistor(3, 2200), new(4, MeterData, meter)],
            (Supply, 1, 2, 1), (2, 2, 3, 1), (2, 2, 4, 1), (3, 2, Supply, 2));

        Assert.Equal(5 * 2200 / 3200.0, engine.Voltage(AtPin(4, 1)), OneMillivolt);
        Assert.Equal(engine.Voltage(AtPin(4, 1)), meter.Volts[^1]);
        Assert.Equal((5, 0), (engine.Voltage(AtPin(Supply, 1)), engine.Voltage(AtPin(Supply, 2))));
    }

    [Fact]
    public void Two_analog_nets_joined_by_a_resistor_settle_on_the_right_voltages()
    {
        var engine = Run([Resistor(2, 1000), Resistor(3, 4700), Resistor(4, 10_000), new(5, MeterData, new Recorder()), new(6, MeterData, new Recorder())],
            (Supply, 1, 2, 1), (2, 2, 3, 1), (3, 2, 4, 1), (4, 2, Supply, 2), (2, 2, 5, 1), (4, 1, 6, 1));

        Assert.Equal(5 * 14_700 / 15_700.0, engine.Voltage(AtPin(5, 1)), OneMillivolt);
        Assert.Equal(5 * 10_000 / 15_700.0, engine.Voltage(AtPin(6, 1)), OneMillivolt);
    }

    [Theory]
    [InlineData(1, 2, 3.0 / 230)]
    [InlineData(2, 1, 0)]
    public void An_led_carries_current_one_way_only(int anodeTo, int cathodeTo, double amperes)
    {
        var led = new Recorder(element: 0);
        var engine = Run([Resistor(2, 220), new(3, LedData, led)],
            (Supply, anodeTo, 3, 1), (3, 2, 2, 1), (2, 2, Supply, cathodeTo));

        Assert.Equal(amperes, engine.Current(3, 0), 1e-6);
        Assert.Equal(engine.Current(3, 0), led.Amperes[^1]);
    }

    [Theory]
    [InlineData(1, NetValue.Weak0, NetValue.Strong1)]
    [InlineData(2, NetValue.X, NetValue.X)]
    [InlineData(3, NetValue.X, NetValue.X)]
    [InlineData(4, NetValue.Weak1, NetValue.Strong0)]
    public void A_digital_input_reads_the_voltage_as_0_X_or_1(int position, NetValue read, NetValue inverted)
    {
        var engine = Run([new(2, DialData, new Dial()), new(3, TestParts.InverterData, new Inverter())],
            (2, 1, 3, 1), (Supply, 1, 3, 4), (Supply, 2, 3, 2));

        engine.SetControl(2, 0, position);

        Assert.Equal((read, inverted), (engine.Read(AtPin(3, 1)), engine.Read(AtPin(3, 3))));
        Assert.Equal(position, engine.Voltage(AtPin(3, 1)), OneMillivolt);
    }

    [Theory]
    [InlineData(NetValue.Strong1, 2, 5 * 10 / 60.0)]
    [InlineData(NetValue.Strong0, 1, 5 * 50 / 60.0)]
    public void A_strong_output_loaded_past_any_threshold_still_reads_as_a_clean_level(NetValue level, int rail, double volts)
    {
        // 10 Ω to the other rail: the voltage falls to 0.83 V from 5, or rises to 4.17 V from 0.
        var engine = Run([new(2, OutputData, new Tie(level)), Resistor(3, 10), new(4, MeterData, new Recorder())],
            (2, 1, 3, 1), (2, 1, 4, 1), (3, 2, Supply, rail));

        Assert.Equal(level, engine.Read(AtPin(4, 1)));
        Assert.Equal(volts, engine.Voltage(AtPin(4, 1)), OneMillivolt);
        Assert.Empty(engine.Reports.ToArray());
    }

    [Fact]
    public void A_chip_and_an_observer_are_called_when_a_voltage_or_a_current_changes_though_the_level_does_not()
    {
        var led = new Recorder(element: 0);
        var engine = Run([new(2, DialData, new Dial()), new(3, LedData, led)], (2, 1, 3, 1), (3, 2, Supply, 2));
        var judge = new Observer();
        engine.Observe(3, judge);
        engine.SetControl(2, 0, 4);
        var calls = led.Amperes.Count;
        var before = engine.Read(AtPin(3, 1));

        engine.SetControl(2, 0, 5);

        Assert.Equal(before, engine.Read(AtPin(3, 1)));
        Assert.Equal(calls + 1, led.Amperes.Count);
        Assert.Equal(3.0 / 1010, led.Amperes[^1], 1e-6);
        Assert.Equal((led.Volts[^1], led.Amperes[^1]), judge.Seen[^1]);
    }

    [Fact]
    public void Nothing_is_called_again_while_no_source_changes()
    {
        var meter = new Recorder();
        var engine = Run([Resistor(2, 1000), Resistor(3, 1000), new(4, MeterData, meter), new(5, TestParts.ClockData, new Clock())],
            (Supply, 1, 2, 1), (2, 2, 3, 1), (2, 2, 4, 1), (3, 2, Supply, 2));
        var calls = meter.Volts.Count;

        engine.Advance(20 * Clock.HalfPeriodNs);

        Assert.Equal(20, engine.EventCount);
        Assert.Equal(calls, meter.Volts.Count);
    }

    [Fact]
    public void A_chip_hears_of_a_source_it_changed_on_a_net_a_supply_holds()
    {
        var dial = new Dial();
        var engine = Run([new(2, DialData, dial)], (2, 1, Supply, 1));

        engine.SetControl(2, 0, 3);

        // 1 kΩ from 3 V to the 5 V rail: 2 mA flow back into the part.
        Assert.Equal(-0.002, dial.Amperes, 1e-9);
    }

    [Fact]
    public void A_recompilation_keeps_what_a_chip_set_and_tells_it_only_of_a_voltage_that_changed()
    {
        var meter = new Recorder();
        CircuitPart[] parts = [new(Supply, TestParts.SupplyData, new Supply()), new(2, DialData, new Dial()), new(3, MeterData, meter), Resistor(4, 1000)];
        var (dialWire, loadWire) = (Wire(1, 2, 1, 3, 1), Wire(2, 3, 1, 4, 1));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(parts, [dialWire]));
        engine.SetControl(2, 0, 4);
        var calls = meter.Volts.Count;

        engine.Load(new Circuit(parts, [dialWire, loadWire]));
        Assert.Equal((calls, 4.0), (meter.Volts.Count, Math.Round(engine.Voltage(AtPin(3, 1)), 3)));

        engine.Load(new Circuit(parts, [dialWire, loadWire, Wire(3, 4, 2, Supply, 2)]));
        Assert.Equal((calls + 1, 2.0), (meter.Volts.Count, Math.Round(meter.Volts[^1], 3)));
    }

    /// <summary>A push-button joins two analog nets, then a logic net to one: volts follow, and come back to levels.</summary>
    [Fact]
    public void A_contact_made_and_broken_moves_the_voltages_without_recompiling()
    {
        var button = new PartData(
            "test.contact", "test.part.contact", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
            new ModulePackage(2), new Money(1),
            controls: [new ControlData("press", "test.control.press", ControlKind.PushButton)], contacts: [new ContactData([1, 2], "press")]);
        var engine = Run([Resistor(2, 1000), new(3, button, null), Resistor(4, 1000), new(5, MeterData, new Recorder())],
            (Supply, 1, 2, 1), (2, 2, 5, 1), (2, 2, 3, 1), (3, 2, 4, 1), (4, 2, Supply, 2));
        (NetValue, double) Side(int pin) => (engine.Read(AtPin(3, pin)), Math.Round(engine.Voltage(AtPin(3, pin)), 3));
        Assert.Equal(((NetValue.Weak1, 5), (NetValue.Weak0, 0)), (Side(1), Side(2)));

        engine.SetControl(3, 0, 1);
        Assert.Equal(((NetValue.X, 2.5), (NetValue.X, 2.5)), (Side(1), Side(2)));

        engine.SetControl(3, 0, 0);
        Assert.Equal(((NetValue.Weak1, 5), (NetValue.Weak0, 0)), (Side(1), Side(2)));
    }

    /// <summary>A relaxation with no rest: the chip pulls its own pin down when it is high, and up when it is low.</summary>
    [Fact]
    public void A_part_that_never_settles_stops_after_the_last_round_with_the_same_state_each_time()
    {
        static (int Calls, ulong State, NetValue Value) Run()
        {
            var chip = new Contrary();
            var engine = AnalogTests.Run([new(2, DialData, chip)]);
            Assert.False(engine.IsStopped);
            return (chip.Calls, engine.StateFingerprint(), engine.Read(AtPin(2, 1)));
        }

        var first = Run();

        Assert.InRange(first.Calls, SimulationEngine.MaxSettlingRounds, SimulationEngine.MaxSettlingRounds + 2);
        Assert.Equal(NetValue.X, first.Value);
        Assert.Equal(first, Run());
    }

    [Fact]
    public void Switched_off_a_part_goes_back_to_the_elements_its_data_declares()
    {
        var dialData = new PartData(
            "test.powered-dial", "test.part.powered-dial",
            [new(1, "OUT", PinKind.Analog), new(2, "VCC", PinKind.Power)], new ModulePackage(2), new Money(1),
            controls: DialData.Controls, analogElements: DialData.AnalogElements);
        CircuitPart[] parts = [new(Supply, TestParts.SupplyData, new Supply()), new(2, dialData, new Dial())];
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(parts, [Wire(1, Supply, 1, 2, 2)]));
        engine.SetControl(2, 0, 4);
        Assert.Equal(4, engine.Voltage(AtPin(2, 1)), OneMillivolt);

        engine.Load(new Circuit(parts, []));

        Assert.Equal(0, engine.Voltage(AtPin(2, 1)), OneMillivolt);
    }

    [Fact]
    public void Elements_and_pins_a_part_does_not_have_are_refused()
    {
        var engine = Run([new(2, LedData, null)]);

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Current(2, 1));
        var led = engine.Observe(2, null)!;
        Assert.Throws<ArgumentOutOfRangeException>(() => led.Voltage(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((IChipContext)led).SetElement(0, 1, 1));
    }

    private static CircuitPart Resistor(int id, double ohms) => new(id, new PartData(
        "test.resistor", "test.part.resistor", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1), resistors: [new ResistorData(1, 2, ohms)]), null);

    private static CircuitWire Wire(int id, int from, int fromPin, int to, int toPin) => new(id, AtPin(from, fromPin), AtPin(to, toPin));

    /// <summary>The parts and a supply (part 1: 5 V on pin 1, 0 V on pin 2), wired pin to pin, just loaded.</summary>
    private static SimulationEngine Run(CircuitPart[] parts, params (int From, int FromPin, int To, int ToPin)[] wires)
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(
            [new CircuitPart(Supply, TestParts.SupplyData, new Supply()), .. parts],
            [.. wires.Select((wire, i) => Wire(i + 1, wire.From, wire.FromPin, wire.To, wire.ToPin))]));
        return engine;
    }

    /// <summary>Keeps the voltage of pin 1, and the current of an element, at each call.</summary>
    private sealed class Recorder(int element = -1) : IChip
    {
        public List<double> Volts { get; } = [];

        public List<double> Amperes { get; } = [];

        public void OnInputsChanged(IChipContext context)
        {
            Volts.Add(context.Voltage(1));
            if (element >= 0)
                Amperes.Add(context.Current(element));
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Observer : IPartObserver
    {
        public List<(double Volts, double Amperes)> Seen { get; } = [];

        public void Observe(IObservedPart part) => Seen.Add((part.Voltage(1), part.Current(0)));
    }

    /// <summary>Sets its pin's voltage to its control's position.</summary>
    private sealed class Dial : IChip
    {
        public double Amperes { get; private set; }

        public void OnInputsChanged(IChipContext context) => Amperes = context.Current(0);

        public void OnControlChanged(IChipContext context, int control) => context.SetElement(0, 0.001, context.Control(0));

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Contrary : IChip
    {
        public int Calls { get; private set; }

        public void OnInputsChanged(IChipContext context)
        {
            Calls++;
            context.SetElement(0, 0.001, context.Voltage(1) > 2.5 ? 0 : 5);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
