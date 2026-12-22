using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Simulation;

namespace RetroComputer.Allocation.Tests;

/// <summary>The analog calculation allocates nothing, on the engine and on the part test bench.</summary>
public sealed class AnalogAllocationTests
{
    /// <summary>A clock behind 50 Ω.</summary>
    private static readonly PartData ClockData = new(
        "test.clock", "test.part.clock", [new(1, "OUT", PinKind.PushPull) { OutputOhms = 50 }], new ModulePackage(1), new Money(1));

    private static readonly PartData LedData = new(
        "test.led", "test.part.led", [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1), analogElements: [new OneWayElementData(1, 2, 2, 10)]);

    private static readonly PartData ResistorData = new(
        "test.resistor", "test.part.resistor", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1), resistors: [new ResistorData(1, 2, 220)]);

    private static readonly PartData LowData = new(
        "test.low", "test.part.low", [new(1, "GND", PinKind.PushPull)], new ModulePackage(1), new Money(1));

    /// <summary>Sets its pin's voltage each time its control changes; the control also joins its two pins.</summary>
    private static readonly PartData DialData = new(
        "test.dial", "test.part.dial", [new(1, "OUT", PinKind.Analog), new(2, "TAP", PinKind.Passive)], new ModulePackage(2), new Money(1),
        controls: [new ControlData("on", "test.control.on", ControlKind.Switch)],
        contacts: [new ContactData([1, 2], "on")], analogElements: [new SourceElementData(1, 0.001, 0)]);

    /// <summary>
    /// A clock lights an LED through 220 Ω, watched by an observer, while a switch changes a source element and joins its
    /// net to the LED's cathode.
    /// </summary>
    [Fact]
    public void Analog_nets_on_the_engine_do_not_allocate()
    {
        const int clock = 1, led = 2, resistor = 3, low = 4, dial = 5;
        var meter = new Meter();
        var engine = new SimulationEngine(seed: 5);
        engine.Load(new Circuit(
            [
                new CircuitPart(clock, ClockData, new Clock()),
                new CircuitPart(led, LedData, meter),
                new CircuitPart(resistor, ResistorData, null),
                new CircuitPart(low, LowData, new Low()),
                new CircuitPart(dial, DialData, new Dial()),
            ],
            [
                Wire(1, clock, 1, led, 1), Wire(2, led, 2, resistor, 1), Wire(3, resistor, 2, low, 1), Wire(4, dial, 2, led, 2),
            ]));
        var judge = new Judge();
        engine.Observe(led, judge);
        Run();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            Run();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.False(engine.IsStopped);
        Assert.True(meter.Lit > 500 && judge.Lit > 500, $"{meter.Lit} and {judge.Lit} calls with the LED lit");
        Assert.Equal(0, after - before);

        void Run()
        {
            engine.SetControl(dial, 0, 1);
            engine.Advance(5_000);
            engine.SetControl(dial, 0, 0);
            engine.Advance(5_000);
            _ = engine.StateFingerprint();
        }
    }

    [Fact]
    public void Analog_nets_on_the_part_test_bench_do_not_allocate()
    {
        var meter = new Meter();
        var bench = new PartTestBench(seed: 5);
        var (anode, cathode, low, tap) = (bench.AddNet(), bench.AddNet(), bench.AddNet(), bench.AddNet());
        var led = bench.Place(LedData, meter);
        var resistor = bench.Place(ResistorData, null);
        var dial = bench.Place(DialData, new Dial());
        bench.Connect(bench.Place(ClockData, new Clock()), 1, anode);
        bench.Connect(led, 1, anode);
        bench.Connect(led, 2, cathode);
        bench.Connect(resistor, 1, cathode);
        bench.Connect(resistor, 2, low);
        bench.Connect(dial, 1, tap);
        bench.Connect(dial, 2, cathode);
        bench.Drive(low, NetValue.Strong0);
        Run();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            Run();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.True(meter.Lit > 500, $"{meter.Lit} calls with the LED lit");
        Assert.Equal(0, after - before);

        void Run()
        {
            bench.SetControl(dial, "on", 1);
            bench.Advance(5_000);
            bench.SetControl(dial, "on", 0);
            bench.Advance(5_000);
            _ = bench.Voltage(cathode) + bench.Current(led, 0);
        }
    }

    /// <summary>Elements above and under their limit, their currents moving all the time, none long enough to burn out.</summary>
    [Fact]
    public void Following_the_overload_of_elements_does_not_allocate()
    {
        const int clock = 1, low = 2, led = 3, resistor = 4;
        var engine = new SimulationEngine(seed: 5);
        engine.Load(new Circuit(
            [
                new CircuitPart(clock, ClockData, new Clock()), new CircuitPart(low, LowData, new Low()),
                new CircuitPart(led, Led.Data, new LedChip()), new CircuitPart(resistor, Resistor220.Data, null),
            ],
            [Wire(1, clock, 1, led, 1), Wire(2, led, 2, low, 1), Wire(3, clock, 1, resistor, 1), Wire(4, resistor, 2, low, 1)]));
        var bench = new PartTestBench(seed: 5);
        var (output, ground) = (bench.AddNet(), bench.AddNet());
        bench.Drive(ground, NetValue.Strong0);
        var placed = bench.Place(Led.Data, new LedChip());
        bench.Connect(placed, 1, output);
        bench.Connect(placed, 2, ground);
        bench.Connect(bench.Place(ClockData, new Clock()), 1, output);
        engine.Advance(5_000);
        bench.Advance(5_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            engine.Advance(5_000);
            bench.Advance(5_000);
            _ = engine.StateFingerprint();
        }
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.InRange(engine.Overload(led, 0), 1e-6, 0.99);
        Assert.InRange(bench.Overload(placed, 0), 1e-6, 0.99);
        Assert.False(engine.IsBurnt(led, 0) || bench.IsBurnt(placed, 0));
        Assert.Equal(0, after - before);
    }

    /// <summary>A potentiometer between a supply's rails, its knob turned back and forth while the engine runs.</summary>
    [Fact]
    public void Turning_a_knob_that_sets_a_resistance_does_not_allocate()
    {
        const int high = 1, low = 2, pot = 3, load = 4;
        var engine = new SimulationEngine(seed: 5);
        engine.Load(new Circuit(
            [
                new CircuitPart(high, ClockData, new Clock()),
                new CircuitPart(low, LowData, new Low()),
                new CircuitPart(pot, Potentiometer.Data, null),
                new CircuitPart(load, ResistorData, null),
            ],
            [Wire(1, high, 1, pot, 3), Wire(2, low, 1, pot, 1), Wire(3, pot, 2, load, 1), Wire(4, load, 2, low, 1)]));
        engine.Advance(5_000);
        Turn();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            Turn();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.False(engine.IsStopped);
        Assert.Equal(0, after - before);

        void Turn()
        {
            for (var angle = 0; angle <= Potentiometer.MaxAngle; angle += 35)
            {
                engine.SetControl(pot, Potentiometer.Angle, angle);
                engine.Advance(1_000);
                _ = engine.Voltage(CircuitPoint.AtPin(pot, 2));
            }
        }
    }

    [Fact]
    public void Turning_a_knob_on_the_part_test_bench_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 5);
        var (rail, wiper, ground) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        var pot = bench.Place(Potentiometer.Data, null);
        bench.Connect(pot, 1, ground);
        bench.Connect(pot, 2, wiper);
        bench.Connect(pot, 3, rail);
        bench.Drive(rail, NetValue.Strong1);
        bench.Drive(ground, NetValue.Strong0);
        Turn();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            Turn();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);

        void Turn()
        {
            for (var angle = 0; angle <= Potentiometer.MaxAngle; angle += 35)
            {
                bench.SetControl(pot, "angle", angle);
                bench.Advance(1_000);
                _ = bench.Voltage(wiper) + bench.Current(pot, 0);
            }
        }
    }

    private static CircuitWire Wire(int id, int from, int fromPin, int to, int toPin) =>
        new(id, CircuitPoint.AtPin(from, fromPin), CircuitPoint.AtPin(to, toPin));

    private sealed class Clock : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(500, 0);
        }
    }

    private sealed class Low : IChip
    {
        public void OnInputsChanged(IChipContext context) => context.Drive(1, NetValue.Strong0);

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Dial : IChip
    {
        public void OnInputsChanged(IChipContext context) { }

        public void OnControlChanged(IChipContext context, int control) => context.SetElement(0, 0.001, context.Control(0) * 3);

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Meter : IChip
    {
        public int Lit { get; private set; }

        public void OnInputsChanged(IChipContext context)
        {
            if (context.Current(0) > 0.001 && context.Voltage(1) > 2) Lit++;
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Judge : IPartObserver
    {
        public int Lit { get; private set; }

        public void Observe(IObservedPart part)
        {
            if (part.Current(0) > 0.001 && part.Voltage(1) > 2) Lit++;
        }
    }
}
