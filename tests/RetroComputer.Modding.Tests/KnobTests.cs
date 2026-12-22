namespace RetroComputer.Modding.Tests;

/// <summary>The knob control, the resistance it sets, and the package of parts whose pins stand where their data says.</summary>
public sealed class KnobTests
{
    private static ControlData Knob(int positions = 281, int initial = 140) =>
        new("angle", "test.control.angle", ControlKind.Knob, knobPositions: positions, initialValue: initial);

    [Fact]
    public void A_knob_takes_as_many_values_as_it_has_positions_and_starts_where_its_part_says()
    {
        var knob = Knob();

        Assert.Equal((281, 140), (knob.ValueCount, knob.InitialValue));
        Assert.Empty(knob.PositionKeys);
    }

    [Fact]
    public void The_other_controls_start_at_0_unless_they_say_otherwise()
    {
        var selector = new ControlData("mode", "a", ControlKind.Selector, ["x", "y", "z"], initialValue: 2);

        Assert.Equal(0, new ControlData("on", "a", ControlKind.Switch).InitialValue);
        Assert.Equal(2, selector.InitialValue);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 0)]
    [InlineData(281, 281)]
    [InlineData(281, -1)]
    public void A_knob_needs_two_positions_or_more_and_a_start_among_them(int positions, int initial)
    {
        Assert.Throws<ArgumentException>(() => Knob(positions, initial));
    }

    [Fact]
    public void Only_a_knob_has_knob_positions()
    {
        Assert.Throws<ArgumentException>(() => new ControlData("on", "a", ControlKind.Switch, knobPositions: 10));
        Assert.Throws<ArgumentException>(() => new ControlData("angle", "a", ControlKind.Knob, ["x", "y"], knobPositions: 10));
    }

    [Fact]
    public void A_variable_resistor_goes_in_a_straight_line_from_its_first_stop_to_its_last()
    {
        var resistor = new VariableResistorData(1, 2, 0, 10_000, "angle");

        Assert.Equal(VariableResistorData.MinOhms, resistor.OhmsAt(0, 281));
        Assert.Equal(5000, resistor.OhmsAt(140, 281), 1e-9);
        Assert.Equal(10_000, resistor.OhmsAt(280, 281));
        Assert.Equal(10_000, new VariableResistorData(1, 2, 10_000, 0, "angle").OhmsAt(0, 281));
        Assert.Equal(VariableResistorData.MinOhms, new VariableResistorData(1, 2, 10_000, 0, "angle").OhmsAt(280, 281));
        Assert.Equal([1, 2], resistor.Pins);
    }

    [Fact]
    public void A_variable_resistor_joins_two_pins_with_a_resistance_that_is_not_negative()
    {
        Assert.Throws<ArgumentException>(() => new VariableResistorData(1, 1, 0, 1, "angle"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VariableResistorData(1, 2, -1, 1, "angle"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VariableResistorData(1, 2, 0, double.PositiveInfinity, "angle"));
        Assert.Throws<ArgumentException>(() => new VariableResistorData(1, 2, 0, 1, " "));
    }

    private static PartData Pot(string controlId = "angle", ControlData? control = null, int pin = 3) => new(
        "test.pot", "test.part.pot", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive), new(3, "3", PinKind.Passive)],
        new ModulePackage(3), new Money(250),
        controls: [control ?? Knob()],
        analogElements: [new VariableResistorData(1, pin, 0, 10_000, controlId)]);

    [Fact]
    public void A_part_declares_the_variable_resistors_its_knob_sets()
    {
        var part = Pot();

        Assert.IsType<VariableResistorData>(Assert.Single(part.AnalogElements));
        Assert.Equal(140, part.Controls[0].InitialValue);
    }

    [Fact]
    public void A_variable_resistor_follows_a_knob_of_its_part_and_pins_it_has()
    {
        Assert.Throws<ArgumentException>(() => Pot(controlId: "other"));
        Assert.Throws<ArgumentException>(() => Pot(control: new ControlData("angle", "a", ControlKind.Switch)));
        Assert.Throws<ArgumentException>(() => Pot(pin: 4));
    }

    [Fact]
    public void A_pin_pattern_puts_each_pin_where_its_data_says_and_the_pin_layout_reads_it()
    {
        PaintPoint[] offsets = [new(0, 0), new(100, -100), new(200, 0)];
        var package = new PinPatternPackage(offsets, new PaintRectangle(-87.5, -300, 375, 375));
        var part = new PartData(
            "test.trimmer", "test.part.trimmer", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive), new(3, "3", PinKind.Passive)],
            package, new Money(1));

        Assert.Equal(3, package.PinCount);
        Assert.Equal(offsets, PinLayout.Offsets(part));
        Assert.Equal(package, new PinPatternPackage(offsets, new PaintRectangle(-87.5, -300, 375, 375)));
    }

    [Fact]
    public void A_pin_pattern_starts_at_the_origin_on_the_pin_pitch_with_no_two_pins_alike()
    {
        var body = new PaintRectangle(0, 0, 1, 1);

        Assert.Throws<ArgumentException>(() => new PinPatternPackage([], body));
        Assert.Throws<ArgumentException>(() => new PinPatternPackage([new PaintPoint(100, 0)], body));
        Assert.Throws<ArgumentException>(() => new PinPatternPackage([new PaintPoint(0, 0), new PaintPoint(50, 0)], body));
        Assert.Throws<ArgumentException>(() => new PinPatternPackage([new PaintPoint(0, 0), new PaintPoint(0, 0)], body));
    }

    [Fact]
    public void A_resistor_between_two_nets_takes_another_resistance_when_it_is_changed()
    {
        var links = new NetLinks(2, [new NetLink(0, 1, NetLinkKind.Resistor, 1000), new NetLink(0, 1, NetLinkKind.Contact)]);

        links.SetOhms(0, 250);

        Assert.Equal(250, links.Links[0].Ohms);
        Assert.Throws<InvalidOperationException>(() => links.SetOhms(1, 250));
        Assert.Throws<ArgumentOutOfRangeException>(() => links.SetOhms(0, 0));
    }
}
