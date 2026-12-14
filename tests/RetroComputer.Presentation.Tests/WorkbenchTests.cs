using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>The workbench's gestures, each turned into a command, against a real logic loop run by hand.</summary>
public sealed class WorkbenchTests
{
    private const int BoardId = 1;
    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), TestParts.Career());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    public WorkbenchTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
    }

    /// <summary>One frame of the frame loop: events, then the snapshot asked for at the last frame.</summary>
    private void Frame()
    {
        _workbench.RequestSnapshot();
        _workbench.TryTakeSnapshot(out _);
        _workbench.TakeEvents();
    }

    /// <summary>A breadboard dropped so that its holes start at the workbench's origin, as id 1.</summary>
    private void PlaceBoard()
    {
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
        Assert.Equal(new WorkbenchPoint(0, 0), _workbench.Layout.Part(BoardId)?.Part.Part.Position);
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private InventoryItemViewModel Item(string partId) => _workbench.Inventory.Items.Single(item => item.PartId == partId);

    private static PlantedPin On(int pin, string hole) => new(pin, BoardId, hole);

    [Fact]
    public void A_breadboard_dragged_from_the_inventory_lies_where_it_is_dropped_on_the_grid()
    {
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3120, 870));

        var place = Assert.IsType<PlacePart>(Assert.Single(_channels.Sent));
        Assert.Equal(new PlacePart(1, BoardId, Breadboard.Data.Id, null, new WorkbenchPoint(0, 0)), place with { PlantedPins = null });
        Assert.Empty(place.PlantedPins ?? []);
    }

    [Fact]
    public void A_DIP_dropped_on_a_breadboard_straddles_the_groove_with_pin_1_bottom_left()
    {
        PlaceBoard();

        // Held by the middle of its body, a little off the holes.
        _workbench.DropPart(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300 + 20, -150 + 30));

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(new WorkbenchPoint(900, 1000), place.Position);
        Assert.Equal(
            [
                On(1, "f10"), On(2, "f11"), On(3, "f12"), On(4, "f13"), On(5, "f14"), On(6, "f15"), On(7, "f16"),
                On(8, "e16"), On(9, "e15"), On(10, "e14"), On(11, "e13"), On(12, "e12"), On(13, "e11"), On(14, "e10"),
            ],
            place.PlantedPins);
        Frame();
        Assert.Empty(_refusals);
        Assert.Equal(2, _workbench.Inventory.Items.Single(item => item.PartId == TestParts.Chip.Id).Count);
    }

    [Fact]
    public void A_wide_DIP_straddles_the_groove_too()
    {
        PlaceBoard();

        _workbench.DropPart(TestParts.WideChip.Id, Hole("i20") + new PaintPoint(950, -300));

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(On(1, "i20"), place.PlantedPins![0]);
        Assert.Equal(On(40, "e20"), place.PlantedPins[39]);
    }

    [Fact]
    public void A_drag_from_one_hole_to_another_draws_a_wire_from_the_inventory()
    {
        PlaceBoard();

        _workbench.ConnectHoles(Hole("a5") + new PaintPoint(20, -10), Hole("tp3"));

        var wire = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(new AddWire(2, 2, TestParts.Wire.Id, null, CircuitPoint.AtHole(BoardId, "a5"), CircuitPoint.AtHole(BoardId, "tp3")), wire);
        Frame();
        Assert.Single(_workbench.Layout.Wires);
    }

    [Fact]
    public void A_drag_that_does_not_end_on_a_hole_draws_nothing()
    {
        PlaceBoard();

        _workbench.ConnectHoles(Hole("a5"), Hole("a5") + new PaintPoint(0, -5000));

        Assert.Single(_channels.Sent);
    }

    [Fact]
    public void A_part_with_two_leads_picked_in_the_inventory_goes_from_hole_to_hole_first_lead_first()
    {
        PlaceBoard();
        var resistor = Item(TestParts.Resistor.Id);

        _workbench.Inventory.PickCommand.Execute(resistor);
        Assert.True(resistor.IsPicked);
        _workbench.ConnectHoles(Hole("c30"), Hole("c34"));

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(TestParts.Resistor.Id, place.PartId);
        Assert.Equal(new WorkbenchPoint(2900, 500), place.Position);
        Assert.Equal([On(1, "c30"), On(2, "c34")], place.PlantedPins);

        // Once placed, it is put down: the next drag draws a wire.
        Assert.Null(_workbench.Inventory.Picked);
        _workbench.ConnectHoles(Hole("d30"), Hole("d40"));
        Assert.IsType<AddWire>(_channels.Sent[^1]);
    }

    [Fact]
    public void Parts_dragged_onto_the_workbench_are_not_picked()
    {
        _workbench.Inventory.PickCommand.Execute(Item(TestParts.Chip.Id));

        Assert.Null(_workbench.Inventory.Picked);
    }

    [Fact]
    public void A_right_click_removes_the_part_or_the_wire_under_the_pointer_and_Delete_the_one_selected()
    {
        PlaceBoard();
        _workbench.DropPart(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        _workbench.ConnectHoles(Hole("a40"), Hole("a50"));
        Frame();
        var (chip, wire) = (_workbench.Layout.Parts[1].Part.Part.Id, _workbench.Layout.Wires[0].Wire.Wire.Id);

        _workbench.RemoveAt(Hole("a45"));
        Assert.Equal(new RemoveWire(_workbench.LastCommandId, wire), _channels.Sent[^1]);

        _workbench.Select(Hole("f10") + new PaintPoint(300, -150));
        Assert.Equal(new WorkbenchItem(chip, IsWire: false), _workbench.Selected);
        _workbench.RemoveSelected();
        Assert.Equal(new RemovePart(_workbench.LastCommandId, chip), _channels.Sent[^1]);
        Assert.Null(_workbench.Selected);

        _workbench.RemoveSelected();
        Assert.Equal(5, _channels.Sent.Count);
    }

    [Fact]
    public void Each_command_has_a_new_number_and_each_part_or_wire_an_id_the_build_does_not_hold()
    {
        PlaceBoard();
        _workbench.DropPart(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        _workbench.ConnectHoles(Hole("a40"), Hole("a50"));
        _workbench.ConnectHoles(Hole("a41"), Hole("a51"));

        Assert.Equal([1L, 2, 3, 4], _channels.Sent.Select(command => command.Id));
        Assert.Equal([1, 2, 3, 4], _channels.Sent.Select(command => command switch
        {
            PlacePart place => place.PlacedId,
            AddWire wire => wire.PlacedId,
            _ => 0,
        }));
    }

    [Fact]
    public void A_refused_command_shows_the_translated_message_of_its_key()
    {
        PlaceBoard();
        _workbench.ConnectHoles(Hole("a5"), Hole("a9"));
        _workbench.ConnectHoles(Hole("a5"), Hole("a12"));
        Frame();

        var refusal = Assert.Single(_refusals);
        Assert.Equal("Hole a5 is already taken.", _localizer.Format(refusal));
    }

    [Fact]
    public void A_refusal_naming_a_part_names_it_in_the_language()
    {
        PlaceBoard();
        _workbench.ConnectHoles(Hole("a5"), Hole("a9"));
        _workbench.RemoveAt(Hole("c30"));
        Frame();

        Assert.Equal("Take off what is plugged into Breadboard first.", _localizer.Format(Assert.Single(_refusals)));
    }

    [Fact]
    public void The_inventory_follows_the_career_summary_with_translated_names()
    {
        var items = _workbench.Inventory.Items;
        Assert.Equal(
            [("Breadboard", 2), ("74HC00", 3), ("Clock module", 1), ("Resistor", 4), ("W65C02S", 1), ("Jumper wire", 20)],
            items.Select(item => (item.Name.Text, item.Count)));

        var line = items[0];
        PlaceBoard();
        Assert.Same(line, items[0]);
        Assert.Equal(1, line.Count);

        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 5000));
        Frame();
        Assert.DoesNotContain(items, item => item.PartId == Breadboard.Data.Id);

        _localizer.AddTable("fr", """{ "test.part.wire": "Fil de liaison" }""");
        _localizer.Language = "fr";
        Assert.Equal("Fil de liaison", items[^1].Name.Text);
    }

    [Fact]
    public void A_drop_through_a_zoom_and_a_pan_lands_on_the_point_of_the_workbench_under_the_pointer()
    {
        _workbench.SetViewport(800, 600);
        _workbench.ZoomAround(2, 100, 100);
        _workbench.PanBy(-40, 25);

        var (x, y) = _workbench.ToViewport(new PaintPoint(3100, 850));
        _workbench.DropPart(Breadboard.Data.Id, _workbench.ToWorkbench(x, y));

        Assert.Equal(new WorkbenchPoint(0, 0), Assert.IsType<PlacePart>(_channels.Sent[^1]).Position);
    }

    [Fact]
    public void The_wheel_zooms_around_the_pointer()
    {
        var before = _workbench.ToWorkbench(300, 200);

        _workbench.ZoomAround(3, 300, 200);

        Assert.True(_workbench.Zoom > 1.9);
        var after = _workbench.ToWorkbench(300, 200);
        Assert.Equal(before.X, after.X, 6);
        Assert.Equal(before.Y, after.Y, 6);
    }

    [Fact]
    public void A_reference_highlights_its_pin_on_each_part_of_its_kind_placed_and_its_line_of_the_inventory()
    {
        PlaceBoard();
        _workbench.DropPart(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Frame();
        var first = _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Chip.Id);

        _workbench.Highlight(new ReferenceTarget(TestParts.Chip.Id, 14));

        Assert.Equal([first.Pins[13]], _workbench.Highlights.Pins);
        Assert.Empty(_workbench.Highlights.Parts);
        Assert.True(Item(TestParts.Chip.Id).IsHighlighted);
        Assert.False(Item(TestParts.Wire.Id).IsHighlighted);

        // A copy placed while the reference is hovered is highlighted too.
        _workbench.DropPart(TestParts.Chip.Id, Hole("f30") + new PaintPoint(300, -150));
        Frame();
        var second = _workbench.Layout.Parts.Last(part => part.Part.Part.PartId == TestParts.Chip.Id);
        Assert.Equal([first.Pins[13], second.Pins[13]], _workbench.Highlights.Pins);

        _workbench.Highlight(null);

        Assert.Empty(_workbench.Highlights.Pins);
        Assert.False(Item(TestParts.Chip.Id).IsHighlighted);
    }

    [Fact]
    public void A_reference_to_a_part_highlights_the_whole_part()
    {
        PlaceBoard();

        _workbench.Highlight(new ReferenceTarget(Breadboard.Data.Id));

        Assert.Equal([_workbench.Layout.Part(BoardId)!.Bounds], _workbench.Highlights.Parts);
        Assert.Empty(_workbench.Highlights.Pins);
        Assert.True(Item(Breadboard.Data.Id).IsHighlighted);
    }
}
