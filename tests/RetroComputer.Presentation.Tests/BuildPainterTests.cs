using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>A build drawn with no view: packages from the data alone, parts' own drawings over them, wires on top.</summary>
public sealed class BuildPainterTests
{
    private static readonly PartData Throwing = new(
        "test.throwing", "test.part.throwing", [new(1, "A", PinKind.Input), new(2, "B", PinKind.Input)],
        new DipPackage(2, DipWidth.Narrow), new Money(1), drawing: new ThrowingDrawing());

    private static readonly PartData Cable8 = new("test.cable8", "test.part.cable8", [], new WirePackage(8), new Money(100));

    /// <summary>The layout of a build made by placing parts with the given commands on a real loop.</summary>
    private static WorkbenchLayout Layout(params Command[] commands)
    {
        var registry = TestParts.Registry();
        registry.Register(Throwing);
        registry.Register(Cable8);
        var career = TestParts.Career();
        career.Inventory.Add(Throwing.Id);
        career.Inventory.Add(TestParts.Cable.Id);
        career.Inventory.Add(Cable8.Id);
        var loop = new LogicLoop(registry, career);
        foreach (var command in commands)
            loop.Send(command);
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeEvent(out var refused) is false, $"Refused: {refused}");
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return WorkbenchLayout.Of(snapshot.Topology);
    }

    private static PlacePart Board(long id) => new(id, 1, Breadboard.Data.Id, null, new WorkbenchPoint(0, 0));

    private static PlacePart Dip(long id, int placedId, PartData data, int column) => new(
        id, placedId, data.Id, null, new WorkbenchPoint((column - 1) * 100, 1000),
        [.. Enumerable.Range(1, data.Pins.Count).Select(pin => pin <= data.Pins.Count / 2
            ? new PlantedPin(pin, 1, $"f{column + pin - 1}")
            : new PlantedPin(pin, 1, $"e{column + data.Pins.Count - pin}"))]);

    [Fact]
    public void A_DIP_is_drawn_from_its_data_its_legs_in_their_holes_its_name_translated()
    {
        var layout = Layout(Board(1), Dip(2, 2, TestParts.Chip, 10));
        var chip = layout.Part(2)!;
        var painter = new RecordingPainter(chip.Pins.Select(pin => pin - chip.Origin).ToList());

        PackagePainter.Draw(painter, TestParts.Chip);

        var legs = painter.Calls.OfType<RectangleCall>().Where(call => call.Fill == PackagePainter.Metal).ToList();
        Assert.Equal(14, legs.Count);
        Assert.Contains(legs, leg => leg.Rectangle.Contains(new PaintPoint(0, 0)));
        Assert.Contains(legs, leg => leg.Rectangle.Contains(new PaintPoint(600, -300)));
        var name = Assert.Single(painter.Calls.OfType<TextCall>());
        Assert.Equal(PaintText.Translated("test.part.chip"), name.Text);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void A_module_with_its_own_drawing_and_no_control_on_it_carries_no_name(bool marked, int names)
    {
        var painter = new RecordingPainter(PackageGeometry.PinOffsets(PowerModule.Data));

        PackagePainter.Draw(painter, PowerModule.Data, marked);

        Assert.Equal(names, painter.Calls.OfType<TextCall>().Count(call => call.Text == PaintText.Translated(PowerModule.Data.NameKey)));
    }

    [Fact]
    public void A_module_with_controls_on_it_keeps_its_name_whatever_draws_over_it()
    {
        var painter = new RecordingPainter(PackageGeometry.PinOffsets(ClockModule.Data));

        PackagePainter.Draw(painter, ClockModule.Data, marked: false);

        Assert.Equal(PaintText.Translated(ClockModule.Data.NameKey), Assert.Single(painter.Calls.OfType<TextCall>()).Text);
    }

    [Fact]
    public void A_breadboard_is_drawn_from_its_data_every_hole_and_the_groove()
    {
        var painter = new RecordingPainter();

        PackagePainter.Draw(painter, Breadboard.Data);

        var holes = painter.Calls.OfType<RectangleCall>().Where(call => call.Fill == PackagePainter.HoleColour);
        Assert.Equal(830, holes.Count());
        var groove = Assert.Single(painter.Calls.OfType<RectangleCall>(), call => call.Fill == PackagePainter.Groove);
        Assert.Equal(850, groove.Rectangle.Centre.Y);
    }

    [Fact]
    public void An_instrument_s_board_is_drawn_from_its_data_with_a_socket_on_each_header_pin()
    {
        var board = Assert.IsType<HeaderPackage>(ArduinoMega.Data.Package);
        var painter = new RecordingPainter(PackageGeometry.PinOffsets(ArduinoMega.Data));

        PackagePainter.Draw(painter, ArduinoMega.Data);

        var body = Assert.IsType<RectangleCall>(painter.Calls[0]);
        Assert.Equal((new PaintRectangle(0, 0, 4000, 2100), PackagePainter.InstrumentBody), (body.Rectangle, body.Fill));
        var headers = painter.Calls.OfType<RectangleCall>().Where(call => call.Fill == PackagePainter.HeaderBody).ToList();
        Assert.Equal(board.Headers.Count, headers.Count);
        var sockets = painter.Calls.OfType<RectangleCall>().Where(call => call.Stroke?.Colour == PackagePainter.Metal).ToList();
        Assert.Equal(86, sockets.Count);
        Assert.Contains(sockets, socket => socket.Rectangle.Contains(board.PinOffset(22)));
        Assert.Contains(headers, header => header.Rectangle.Contains(board.PinOffset(53)));
    }

    [Fact]
    public void The_build_draws_each_package_then_the_part_s_own_drawing_in_its_coordinates_then_the_wires()
    {
        var layout = Layout(
            Board(1),
            new AddWire(2, 2, TestParts.Wire.Id, null, CircuitPoint.AtHole(1, "a1"), CircuitPoint.AtHole(1, "a9")));
        var painter = new RecordingPainter();

        var threw = new BuildPainter(new ViewLog()).Draw(painter, layout);

        Assert.False(threw);
        var calls = painter.Calls;
        var boardBody = calls.OfType<RectangleCall>().First();
        Assert.Equal(PackagePainter.BoardBody, boardBody.Fill);
        // The Breadboard's own drawing: its rails' lines, from its origin, which is the workbench's here.
        Assert.Equal(4, calls.OfType<LineCall>().Count(line => line.Stroke.Colour != PackagePainter.Metal));
        // The wire last, along its curve, its ends stripped into a1 and a9.
        var wire = Assert.IsType<PathCall>(calls[^1]);
        Assert.IsType<CubicTo>(wire.Path.Segments[1]);
        Assert.Contains(calls.OfType<EllipseCall>(), call => call.Centre == new PaintPoint(0, 300) && call.Fill == PackagePainter.Metal);
        Assert.Contains(calls.OfType<EllipseCall>(), call => call.Centre == new PaintPoint(800, 300) && call.Fill == PackagePainter.Metal);
    }

    private static WorkbenchLayout CableLayout(PartData cable, int plugs) => Layout(
        Board(1),
        new AddWire(2, 2, cable.Id, null,
            new WireEnd([.. Enumerable.Range(1, plugs).Select(i => CircuitPoint.AtHole(1, $"a{i}"))]),
            new WireEnd([.. Enumerable.Range(20, plugs).Select(i => CircuitPoint.AtHole(1, $"a{i}"))])));

    private static double RibbonWidth(RecordingPainter painter) => painter.Calls.OfType<PathCall>().Max(call => call.Stroke!.Value.Thickness);

    [Fact]
    public void A_cable_is_drawn_as_a_ribbon_that_widens_with_its_conductors_a_wire_keeping_its_own_look()
    {

        double Width(PartData part, int plugs)
        {
            var painter = new RecordingPainter();
            new BuildPainter(new ViewLog()).Draw(painter, CableLayout(part, plugs));
            return RibbonWidth(painter);
        }

        Assert.Equal(30, Width(TestParts.Wire, 1));
        var four = Width(TestParts.Cable, 4);
        Assert.True(four > 30, "A ribbon is wider than a wire.");
        Assert.True(Width(Cable8, 8) > four, "More conductors, a wider ribbon.");
    }

    [Fact]
    public void A_cable_has_a_colour_stripe_on_conductor_1_and_a_plug_housing_with_a_plug_each_at_both_ends()
    {
        var layout = CableLayout(TestParts.Cable, 4);
        var painter = new RecordingPainter();

        new BuildPainter(new ViewLog()).Draw(painter, layout);

        var colour = PackagePainter.WireColours[2 % PackagePainter.WireColours.Count];
        var stripe = Assert.Single(painter.Calls.OfType<PathCall>(), call => call.Stroke?.Colour == colour);
        // The stripe runs beside the ribbon's middle, on the side of plug 1.
        Assert.True(stripe.Stroke!.Value.Thickness < RibbonWidth(painter) / 2);
        var housings = painter.Calls.OfType<RectangleCall>().Where(call => call.Fill == PackagePainter.PlugHousing).ToList();
        Assert.Equal(2, housings.Count);
        // Each housing covers the four holes of its row, a1 to a4 and a20 to a23.
        Assert.All(new[] { 0, 100, 200, 300 }, x => Assert.Contains(housings, h => h.Rectangle.Contains(new PaintPoint(x, 300))));
        Assert.All(new[] { 1900, 2000, 2100, 2200 }, x => Assert.Contains(housings, h => h.Rectangle.Contains(new PaintPoint(x, 300))));
        Assert.Equal(8, painter.Calls.OfType<EllipseCall>().Count(call => call.Fill == PackagePainter.Metal && call.Centre.Y == 300));
    }

    [Fact]
    public void The_build_writes_each_part_s_pin_names_once_legible_under_its_wires()
    {
        var layout = Layout(
            Board(1), Dip(2, 2, TestParts.Chip, 10),
            new AddWire(3, 3, TestParts.Wire.Id, null, CircuitPoint.AtHole(1, "a1"), CircuitPoint.AtHole(1, "a9")));
        var names = TestParts.Chip.Pins.Select(pin => pin.Name).ToHashSet();

        var near = new OrientedRecordingPainter();
        new BuildPainter(new ViewLog()).Draw(near, layout, PinLabels.LegibleZoom(TestParts.Chip));

        Assert.Equal(14, near.Texts.Count(text => !text.Text.IsKey && names.Contains(text.Text.Text)));
        var lastLabel = near.Calls.Select((call, index) => (call, index)).Last(each => each.call is TextCall { Text.IsKey: false }).index;
        var wire = near.Calls.Select((call, index) => (call, index)).Last(each => each.call is PathCall).index;
        Assert.True(lastLabel < wire, "The wires go over the labels.");

        var far = new OrientedRecordingPainter();
        new BuildPainter(new ViewLog()).Draw(far, layout);
        Assert.DoesNotContain(far.Texts, text => !text.Text.IsKey && names.Contains(text.Text.Text));
    }

    [Fact]
    public void A_part_s_drawing_that_throws_is_logged_and_its_package_is_then_drawn_alone()
    {
        var layout = Layout(Board(1), Dip(2, 2, Throwing, 20));
        var log = new ViewLog();
        var painter = new BuildPainter(log);

        var first = new RecordingPainter();
        Assert.True(painter.Draw(first, layout));
        Assert.DoesNotContain(first.Calls, call => call is TextCall { Text.Text: var key } && key == Throwing.NameKey);

        var failure = Assert.IsType<PartDrawingFailed>(Assert.Single(log.Entries));
        Assert.Equal(("test", Throwing.Id, 2), (failure.ModId, failure.PartId, failure.PlacedId));
        Assert.IsType<InvalidOperationException>(failure.Exception);

        var again = new RecordingPainter();
        Assert.False(painter.Draw(again, layout));
        Assert.Contains(again.Calls, call => call is RectangleCall { Fill: var fill } && fill == PackagePainter.ChipBody);
        Assert.Contains(again.Calls, call => call is TextCall { Text: { IsKey: true, Text: var key } } && key == Throwing.NameKey);
        Assert.DoesNotContain(again.Calls, call => call is EllipseCall { Fill: var fill } && fill == ThrowingDrawing.Red);
        Assert.Single(log.Entries);
    }

    /// <summary>Draws a red spot, then throws.</summary>
    private sealed class ThrowingDrawing : IPartDrawing
    {
        public static readonly PaintColor Red = new(255, 0, 0);

        public void Draw(IPainter painter)
        {
            painter.Ellipse(new PaintPoint(0, 0), 50, 50, Red);
            throw new InvalidOperationException("A bug in a mod.");
        }
    }
}
