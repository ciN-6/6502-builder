namespace RetroComputer.Modding.Testing.Tests;

/// <summary>Analog nets on the part test bench: what a modder checks of an LED or of a part that sets a voltage.</summary>
public sealed class AnalogBenchTests
{
    private const double OneMillivolt = 0.001;

    private static readonly PartData LedData = new(
        "test.led", "test.part.led",
        [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1),
        visualChannels: [new VisualChannelData("milliamperes")], analogElements: [new OneWayElementData(1, 2, 2, 10)]);

    /// <summary>A pin whose voltage a control sets, one volt a position, behind 1 kΩ.</summary>
    private static readonly PartData DialData = new(
        "test.dial", "test.part.dial", [new(1, "OUT", PinKind.Analog)], new ModulePackage(1), new Money(1),
        controls: [new ControlData("volts", "test.control.volts", ControlKind.Selector, ["0", "1", "2", "3", "4", "5"])],
        analogElements: [new SourceElementData(1, 0.001, 0)]);

    [Fact]
    public void Two_resistors_divide_the_voltage_between_two_nets_the_bench_drives()
    {
        var bench = new PartTestBench(seed: 1);
        var (high, middle, low) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        foreach (var (first, second) in new[] { (high, middle), (middle, low) })
        {
            var resistor = bench.Place(TestParts.ResistorData, null);
            bench.Connect(resistor, 1, first);
            bench.Connect(resistor, 2, second);
        }
        bench.Drive(high, NetValue.Strong1);
        bench.Drive(low, NetValue.Strong0);

        // Two levels that disagree, while nothing takes a voltage; then a meter does.
        Assert.Equal((NetValue.X, 2.5), (bench.Read(middle), bench.Voltage(middle)));
        bench.Connect(bench.Place(DialData, new Dial()), 1, middle);

        // The dial's 1 kΩ to 0 V joins the lower resistor.
        Assert.Equal(5 / 3.0, bench.Voltage(middle), OneMillivolt);
        Assert.Equal((5, 0), (bench.Voltage(high), bench.Voltage(low)));
    }

    [Fact]
    public void An_led_shows_its_current_and_carries_none_backwards_or_while_a_lead_is_in_the_air()
    {
        var bench = new PartTestBench(seed: 1);
        var (anode, middle, cathode) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        var led = bench.Place(LedData, new LedMeter());
        bench.Connect(led, "A", anode);
        bench.Drive(anode, NetValue.Strong1);
        Assert.Equal(0, bench.Current(led, 0));

        bench.Connect(led, "K", middle);
        Assert.Equal(0, bench.Current(led, 0));

        var resistor = bench.Place(TestParts.ResistorData, null);
        bench.Connect(resistor, 1, middle);
        bench.Connect(resistor, 2, cathode);
        bench.Drive(cathode, NetValue.Strong0);
        Assert.Equal(3.0 / 1010, bench.Current(led, 0), 1e-7);
        Assert.Equal(3000.0 / 1010, bench.Visual(led, "milliamperes"), 1e-3);

        bench.Drive(anode, NetValue.Strong0);
        bench.Drive(cathode, NetValue.Strong1);
        Assert.Equal((0, 0), (bench.Current(led, 0), bench.Visual(led, "milliamperes")));
    }

    [Theory]
    [InlineData(1, NetValue.Weak0, NetValue.Strong1)]
    [InlineData(2, NetValue.X, NetValue.X)]
    [InlineData(4, NetValue.Weak1, NetValue.Strong0)]
    public void A_digital_input_reads_the_voltage_a_chip_sets_as_0_X_or_1(int position, NetValue read, NetValue inverted)
    {
        var bench = new PartTestBench(seed: 1);
        var (input, output) = (bench.AddNet(), bench.AddNet());
        var dial = bench.Place(DialData, new Dial());
        var inverter = bench.Place(TestParts.InverterData, new Inverter());
        bench.Connect(dial, 1, input);
        bench.Connect(inverter, "A", input);
        bench.Connect(inverter, "Y", output);

        bench.SetControl(dial, "volts", position);

        Assert.Equal((read, inverted), (bench.Read(input), bench.Read(output)));
        Assert.Equal(position, bench.Voltage(input), OneMillivolt);
    }

    [Fact]
    public void An_output_gives_way_behind_its_internal_resistance_and_still_reads_as_a_clean_level()
    {
        var output = new PartData(
            "test.output", "test.part.output", [new(1, "OUT", PinKind.PushPull) { OutputOhms = 50 }], new ModulePackage(1), new Money(1));
        var bench = new PartTestBench(seed: 1);
        var (anode, cathode) = (bench.AddNet(), bench.AddNet());
        var led = bench.Place(LedData, new LedMeter());
        bench.Connect(led, "A", anode);
        bench.Connect(led, "K", cathode);
        bench.Connect(bench.Place(output, new Tie(NetValue.Strong1)), 1, anode);
        bench.Drive(cathode, NetValue.Strong0);

        Assert.Equal(3.0 / 60, bench.Current(led, 0), 1e-7);
        Assert.Equal((NetValue.Strong1, 2.5), (bench.Read(anode), Math.Round(bench.Voltage(anode), 3)));
    }

    /// <summary>Shows the current of its element, in milliamperes.</summary>
    private sealed class LedMeter : IChip
    {
        public void OnInputsChanged(IChipContext context) => context.SetVisual(0, context.Current(0) * 1000);

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    /// <summary>Sets its pin's voltage to its control's position.</summary>
    private sealed class Dial : IChip
    {
        public void OnInputsChanged(IChipContext context) { }

        public void OnControlChanged(IChipContext context, int control) => context.SetElement(0, 0.001, context.Control(0));

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
