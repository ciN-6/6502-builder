namespace RetroComputer.Modding.Tests;

public sealed class PartDataTests
{
    private static readonly PinData[] InverterPins =
    [
        new(1, "A", PinKind.Input),
        new(2, "GND", PinKind.Power),
        new(3, "Y", PinKind.PushPull),
        new(4, "VCC", PinKind.Power),
    ];

    [Fact]
    public void A_part_keeps_its_data()
    {
        var part = Inverter();

        Assert.Equal("test.inverter", part.Id);
        Assert.Equal("test", part.ModId);
        Assert.Equal("test.part.inverter", part.NameKey);
        Assert.Equal(4, part.Pins.Count);
        Assert.Equal(new DipPackage(4, DipWidth.Narrow), part.Package);
        Assert.Equal(new Money(50), part.Price);
    }

    [Theory]
    [InlineData("inverter")]
    [InlineData(".inverter")]
    [InlineData("test.")]
    [InlineData("")]
    [InlineData("test .inverter")]
    public void An_id_needs_the_prefix_of_its_mod(string id)
    {
        Assert.Throws<ArgumentException>(() => Inverter(id: id));
    }

    [Fact]
    public void Pins_are_numbered_from_one_in_order()
    {
        PinData[] pins = [new(1, "A", PinKind.Input), new(3, "Y", PinKind.PushPull)];

        Assert.Throws<ArgumentException>(() => Inverter(pins: pins, package: new TwoLeadPackage()));
    }

    [Fact]
    public void The_package_has_as_many_pins_as_the_part()
    {
        Assert.Throws<ArgumentException>(() => Inverter(package: new DipPackage(8, DipWidth.Narrow)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void A_DIP_has_an_even_number_of_pins(int pinCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DipPackage(pinCount, DipWidth.Narrow));
    }

    [Fact]
    public void Packages_say_their_geometry()
    {
        Assert.Equal(100, Package.PinPitchMils);
        Assert.Equal(300, DipWidth.Narrow.RowSpacingMils());
        Assert.Equal(600, DipWidth.Wide.RowSpacingMils());
        Assert.Equal(2, new TwoLeadPackage().PinCount);
        Assert.Equal(16, new ModulePackage(16).PinCount);
    }

    [Fact]
    public void Several_pins_may_share_a_name()
    {
        PinData[] pins = [new(1, "GND", PinKind.Power), new(2, "GND", PinKind.Power)];

        var part = Inverter(pins: pins, package: new TwoLeadPackage());

        Assert.Equal(2, part.Pins.Count);
    }

    [Fact]
    public void Optional_data_defaults_to_none()
    {
        var part = Inverter();

        Assert.Empty(part.Controls);
        Assert.Empty(part.VisualChannels);
        Assert.Null(part.Reading);
    }

    [Fact]
    public void A_part_that_declares_no_grade_has_one_implicit_standard_grade_at_its_price()
    {
        var part = Inverter();

        var grade = Assert.Single(part.Grades);
        Assert.Equal(("standard", "core.grade.standard", part.Price), (grade.Id, grade.NameKey, grade.Price));
        Assert.Same(grade, part.Grade("standard"));
    }

    [Fact]
    public void A_part_that_declares_grades_gets_no_implicit_one()
    {
        var part = new PartData(
            "test.dial", "test.part.dial", [new(1, "A", PinKind.PushPull), new(2, "B", PinKind.Power)], new ModulePackage(2),
            new Money(100), grades: [new("only", "test.grade.only", new Money(100))]);

        Assert.Equal(["only"], part.Grades.Select(grade => grade.Id));
    }

    [Fact]
    public void A_part_declares_grades_controls_visual_channels_and_a_reading()
    {
        var part = new PartData(
            "test.clock-module",
            "test.part.clock-module",
            [new(1, "OUT", PinKind.PushPull), new(2, "GND", PinKind.Power)],
            new ModulePackage(2),
            new Money(900),
            grades: [new("slow", "test.grade.slow", new Money(900)), new("fast", "test.grade.fast", new Money(2500))],
            controls: [new("mode", "test.control.mode", ControlKind.Selector, ["test.control.mode.run", "test.control.mode.step"]),
                       new("step", "test.control.step", ControlKind.PushButton)],
            visualChannels: [new("led")],
            reading: new ReadingLayout([new("cycles", ReadingFieldKind.Number, 1), new("log", ReadingFieldKind.Bytes, 256)]));

        Assert.Equal(["slow", "fast"], part.Grades.Select(grade => grade.Id));
        Assert.Equal(2, part.Controls[0].PositionKeys.Count);
        Assert.Empty(part.Controls[1].PositionKeys);
        Assert.Equal("led", part.VisualChannels[0].Id);
        Assert.Equal(257, part.Reading!.Size);
    }

    [Fact]
    public void Grade_ids_are_unique_within_a_part()
    {
        GradeData[] grades = [new("slow", "a", new Money(1)), new("slow", "b", new Money(2))];

        Assert.Throws<ArgumentException>(() => Inverter(grades: grades));
    }

    [Fact]
    public void Grades_come_from_the_cheapest_to_the_dearest_so_that_the_first_is_the_lowest()
    {
        GradeData[] grades = [new("fast", "a", new Money(30)), new("slow", "b", new Money(10))];

        Assert.Throws<ArgumentException>(() => Inverter(grades: grades));
    }

    [Fact]
    public void The_lowest_grade_is_the_first()
    {
        GradeData[] grades = [new("slow", "a", new Money(10)), new("fast", "b", new Money(30))];

        Assert.Equal("slow", Inverter(grades: grades).LowestGrade.Id);
        Assert.Equal("standard", Inverter().LowestGrade.Id);
    }

    [Fact]
    public void A_declared_grade_named_standard_keeps_its_own_name_key_where_the_implicit_one_has_the_parts()
    {
        var declared = Inverter(grades: [new("standard", "test.grade.mine", new Money(50))]);

        Assert.False(declared.IsImplicitGrade("standard"));
        Assert.Equal("test.grade.mine", declared.NameKeyAt("standard"));

        var implicitly = Inverter();

        Assert.True(implicitly.IsImplicitGrade("standard"));
        Assert.True(implicitly.IsImplicitGrade(null));
        Assert.Equal("test.part.inverter", implicitly.NameKeyAt("standard"));
    }

    [Fact]
    public void A_declared_standard_grade_named_like_the_part_counts_as_unnamed()
    {
        var declared = Inverter(grades: [new("standard", "test.part.inverter", new Money(50)), new("powered", "test.grade.powered", new Money(90))]);

        Assert.False(declared.HasImplicitGrade);
        Assert.True(declared.IsImplicitGrade("standard"));
        Assert.True(declared.IsImplicitGrade(null));
        Assert.False(declared.IsImplicitGrade("powered"));
        Assert.Equal("test.part.inverter", declared.NameKeyAt("standard"));
        Assert.Equal("test.grade.powered", declared.NameKeyAt("powered"));
    }

    [Fact]
    public void Control_ids_are_unique_within_a_part()
    {
        ControlData[] controls = [new("run", "a", ControlKind.Switch), new("run", "b", ControlKind.PushButton)];

        Assert.Throws<ArgumentException>(() => Inverter(controls: controls));
    }

    [Fact]
    public void Visual_channel_ids_are_unique_within_a_part()
    {
        Assert.Throws<ArgumentException>(() => new PartData(
            "test.led", "test.part.led",
            [new(1, "A", PinKind.Analog), new(2, "K", PinKind.Analog)],
            new TwoLeadPackage(), new Money(5),
            visualChannels: [new("glow"), new("glow")]));
    }

    [Fact]
    public void Only_a_selector_has_positions()
    {
        Assert.Throws<ArgumentException>(() => new ControlData("run", "a", ControlKind.Switch, ["on", "off"]));
    }

    [Fact]
    public void Reading_field_ids_are_unique_within_a_reading()
    {
        Assert.Throws<ArgumentException>(() => new ReadingLayout(
            [new("log", ReadingFieldKind.Bytes, 4), new("log", ReadingFieldKind.Number, 1)]));
    }

    [Fact]
    public void A_selector_has_at_least_two_positions()
    {
        Assert.Throws<ArgumentException>(() => new ControlData("mode", "a", ControlKind.Selector, ["only"]));
    }

    [Fact]
    public void A_reading_field_holds_at_least_one_value()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReadingField("log", ReadingFieldKind.Bytes, 0));
    }

    [Fact]
    public void A_grade_carries_its_quantities_and_how_far_it_opens_a_selector()
    {
        ControlData[] controls =
        [
            new("frequency", "test.control.frequency", ControlKind.Selector, ["test.1hz", "test.2hz", "test.5hz"], new PaintRectangle(0, -300, 200, 200)),
            new("step", "test.control.step", ControlKind.PushButton),
        ];
        GradeData[] grades =
        [
            new("slow", "test.grade.slow", new Money(900))
            {
                Quantities = [new GradeQuantity("frequency", 2, "Hz")],
                SelectorLimits = [new SelectorLimit("frequency", 2)],
            },
            new("fast", "test.grade.fast", new Money(2500)),
        ];

        var part = Inverter(grades: grades, controls: controls);

        Assert.Equal(new GradeQuantity("frequency", 2, "Hz"), part.Grade("slow")!.Quantity("frequency"));
        Assert.Null(part.Grade("slow")!.Quantity("voltage"));
        Assert.Equal(2, part.Grade("slow")!.OpenPositions("frequency", 3));
        Assert.Equal(3, part.Grade("fast")!.OpenPositions("frequency", 3));
        Assert.Null(part.Grade("medium"));
        Assert.Equal((0, 1, -1), (part.ControlIndex("frequency"), part.ControlIndex("step"), part.ControlIndex("mode")));
        Assert.Equal((3, 2), (part.Controls[0].ValueCount, part.Controls[1].ValueCount));
        Assert.Equal(new PaintRectangle(0, -300, 200, 200), part.Controls[0].Bounds);
        Assert.Null(part.Controls[1].Bounds);
    }

    [Theory]
    [InlineData("step", 1)]
    [InlineData("speed", 1)]
    [InlineData("frequency", 0)]
    [InlineData("frequency", 4)]
    public void A_grade_limits_only_a_selector_of_the_part_to_some_of_its_positions(string control, int positions)
    {
        ControlData[] controls =
        [
            new("frequency", "test.control.frequency", ControlKind.Selector, ["test.1hz", "test.2hz", "test.5hz"]),
            new("step", "test.control.step", ControlKind.PushButton),
        ];
        GradeData[] grades = [new("slow", "test.grade.slow", new Money(900)) { SelectorLimits = [new SelectorLimit(control, positions)] }];

        Assert.Throws<ArgumentException>(() => Inverter(grades: grades, controls: controls));
    }

    [Fact]
    public void A_part_is_used_up_in_a_build_unless_it_is_equipment()
    {
        Assert.False(Inverter().IsEquipment);
        Assert.True(new PartData("test.scope", "test.part.scope", [], new BoardPackage(), new Money(1), isEquipment: true).IsEquipment);
    }

    [Fact]
    public void A_push_button_joins_its_paired_legs_always_and_its_two_sides_while_it_is_pressed()
    {
        var part = new PartData(
            "test.button", "test.part.button", [.. Enumerable.Range(1, 4).Select(pin => new PinData(pin, $"{pin}", PinKind.Passive))],
            new DipPackage(4, DipWidth.Narrow), new Money(10),
            controls: [new ControlData("press", "test.press", ControlKind.PushButton)],
            contacts: [new ContactData([1, 4]), new ContactData([2, 3]), new ContactData([1, 2], "press")]);

        Assert.Equal([null, null, "press"], part.Contacts.Select(contact => contact.ControlId));
        Assert.Equal([1, 2], part.Contacts[2].Pins);
        Assert.Empty(part.Resistors);
    }

    [Fact]
    public void A_resistor_joins_two_pins_with_a_resistance_and_its_leads_reach_a_few_holes_apart()
    {
        var part = new PartData(
            "test.resistor", "test.part.resistor", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
            new TwoLeadPackage(maxSpan: 6), new Money(10), resistors: [new ResistorData(1, 2, 1000)]);

        Assert.Equal(1000, Assert.Single(part.Resistors).Ohms);
        Assert.Equal(6, ((TwoLeadPackage)part.Package).MaxSpan);
        Assert.Null(new TwoLeadPackage().MaxSpan);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TwoLeadPackage(maxSpan: 0));
    }

    [Fact]
    public void Contacts_and_resistors_join_pins_the_part_has_and_a_contact_follows_a_switch_or_a_push_button()
    {
        ControlData[] controls = [new("mode", "test.mode", ControlKind.Selector, ["test.a", "test.b"]), new("press", "test.press", ControlKind.PushButton)];

        Assert.Throws<ArgumentException>(() => new ContactData([1]));
        Assert.Throws<ArgumentException>(() => new ContactData([1, 1]));
        Assert.Throws<ArgumentException>(() => new ResistorData(2, 2, 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResistorData(1, 2, 0));
        Assert.Throws<ArgumentException>(() => Inverter(controls: controls, contacts: [new ContactData([1, 5])]));
        Assert.Throws<ArgumentException>(() => Inverter(controls: controls, contacts: [new ContactData([1, 2], "mode")]));
        Assert.Throws<ArgumentException>(() => Inverter(controls: controls, contacts: [new ContactData([1, 2], "missing")]));
        Assert.Throws<ArgumentException>(() => Inverter(resistors: [new ResistorData(1, 9, 1000)]));
        Assert.Single(Inverter(controls: controls, contacts: [new ContactData([1, 2], "press")]).Contacts);
    }

    [Fact]
    public void An_instrument_s_board_puts_its_pins_in_headers_across_or_down_from_its_top_left_corner()
    {
        var board = new HeaderPackage(1000, 500,
            [new PinHeader(100, 100, HeaderDirection.Across, [3, 1]), new PinHeader(900, 200, HeaderDirection.Down, [2, 4])]);

        Assert.Equal(4, board.PinCount);
        Assert.Equal((1000, 500), (board.WidthMils, board.HeightMils));
        Assert.Equal(new PaintPoint(200, 100), board.PinOffset(1));
        Assert.Equal(new PaintPoint(900, 200), board.PinOffset(2));
        Assert.Equal(new PaintPoint(100, 100), board.PinOffset(3));
        Assert.Equal(new PaintPoint(900, 300), board.PinOffset(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => board.PinOffset(5));
        Assert.Equal(board, new HeaderPackage(1000, 500,
            [new PinHeader(100, 100, HeaderDirection.Across, [3, 1]), new PinHeader(900, 200, HeaderDirection.Down, [2, 4])]));
        Assert.NotEqual(board, new HeaderPackage(1000, 500,
            [new PinHeader(100, 100, HeaderDirection.Across, [1, 3]), new PinHeader(900, 200, HeaderDirection.Down, [2, 4])]));
    }

    [Fact]
    public void Each_pin_of_an_instrument_s_board_is_in_one_header_numbered_from_one_with_no_gap()
    {
        Assert.Throws<ArgumentException>(() => new HeaderPackage(1000, 500, [new PinHeader(0, 0, HeaderDirection.Across, [1, 1])]));
        Assert.Throws<ArgumentException>(() => new HeaderPackage(1000, 500, [new PinHeader(0, 0, HeaderDirection.Across, [1, 3])]));
        Assert.Throws<ArgumentException>(() => new PinHeader(0, 0, HeaderDirection.Down, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeaderPackage(0, 500, [new PinHeader(0, 0, HeaderDirection.Across, [1])]));
    }

    [Fact]
    public void A_reading_says_where_each_field_starts_and_equals_another_with_the_same_fields()
    {
        var layout = new ReadingLayout([new("count", ReadingFieldKind.Number, 1), new("log", ReadingFieldKind.Bytes, 8), new("pins", ReadingFieldKind.Number, 3)]);

        Assert.Equal((0, 1, 9), (layout.Offset("count"), layout.Offset("log"), layout.Offset("pins")));
        Assert.Throws<ArgumentException>(() => layout.Offset("missing"));
        Assert.Equal(layout, new ReadingLayout([new("count", ReadingFieldKind.Number, 1), new("log", ReadingFieldKind.Bytes, 8), new("pins", ReadingFieldKind.Number, 3)]));
        Assert.NotEqual(layout, new ReadingLayout([new("count", ReadingFieldKind.Number, 1)]));
    }

    private static PartData Inverter(
        string id = "test.inverter",
        PinData[]? pins = null,
        Package? package = null,
        GradeData[]? grades = null,
        ControlData[]? controls = null,
        ContactData[]? contacts = null,
        ResistorData[]? resistors = null) =>
        new(
            id,
            "test.part.inverter",
            pins ?? InverterPins,
            package ?? new DipPackage(4, DipWidth.Narrow),
            new Money(50),
            grades: grades,
            controls: controls,
            contacts: contacts,
            resistors: resistors);

    [Fact]
    public void A_part_declares_its_analog_elements_and_the_internal_resistance_of_its_outputs()
    {
        var part = Analog(new SourceElementData(1, 0.001, 5), new OneWayElementData(1, 2, 2, 10));

        Assert.Equal([1], part.AnalogElements[0].Pins);
        Assert.Equal([1, 2], part.AnalogElements[1].Pins);
        Assert.Equal((50, 0), (part.Pins[0].OutputOhms, part.Pins[1].OutputOhms));
    }

    [Fact]
    public void An_analog_element_or_an_output_no_part_can_have_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Analog(new SourceElementData(3, 0.001, 5)));
        Assert.Throws<ArgumentException>(() => Analog(new OneWayElementData(1, 3, 2, 10)));
        Assert.Throws<ArgumentException>(() => new OneWayElementData(1, 1, 2, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OneWayElementData(1, 2, -1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OneWayElementData(1, 2, 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceElementData(1, -1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceElementData(1, 1, double.NaN));
        Assert.Throws<ArgumentException>(() => new PartData(
            "test.output", "test.part.output", [new(1, "OUT", PinKind.PushPull) { OutputOhms = -1 }], new ModulePackage(1), new Money(1)));
    }

    [Fact]
    public void An_element_may_have_a_name_and_a_limit_and_a_resistor_s_power_gives_its_current()
    {
        var part = new PartData(
            "test.limits", "test.part.limits", [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)], new ModulePackage(2), new Money(1),
            resistors: [new ResistorData(1, 2, 100) { MaxWatts = 0.25 }, new ResistorData(1, 2, 100)],
            analogElements: [new SourceElementData(1, 0.001, 5), new OneWayElementData(1, 2, 2, 10) { NameKey = "test.backlight", MaxAmperes = 0.09 }]);

        // Analog elements first, then resistors; one with no limit never burns out.
        Assert.Equal(4, part.ElementCount);
        Assert.Equal([null, 0.09, 0.05, null], Enumerable.Range(0, 4).Select(part.MaxAmperes));
        Assert.Equal((null, "test.backlight"), (part.AnalogElements[0].NameKey, part.AnalogElements[1].NameKey));
        Assert.Throws<ArgumentOutOfRangeException>(() => part.MaxAmperes(4));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void A_limit_is_more_than_0_and_finite(double limit)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OneWayElementData(1, 2, 2, 10) { MaxAmperes = limit });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResistorData(1, 2, 100) { MaxWatts = limit });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ElementOverload(limit));
    }

    private static PartData Analog(params AnalogElementData[] elements) => new(
        "test.analog", "test.part.analog",
        [new(1, "OUT", PinKind.PushPull) { OutputOhms = 50 }, new(2, "K", PinKind.Passive)],
        new ModulePackage(2), new Money(1), analogElements: elements);
}
