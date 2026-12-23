using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Simulation;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>A cable traced with the hand: each end a row of plugs, turned with the rotation key, against a real logic loop run by hand.</summary>
public sealed class CableHandTests
{
    private const int BoardId = 1;

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithCables());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    private static Career CareerWithCables()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Cable.Id, 3);
        return career;
    }

    public CableHandTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
    }

    private void Frame()
    {
        _workbench.RequestSnapshot();
        _workbench.TryTakeSnapshot(out _);
        _workbench.TakeEvents();
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private static CircuitPoint H(string name) => CircuitPoint.AtHole(BoardId, name);

    private void Take(string partId) =>
        _workbench.Inventory.TakeCommand.Execute(_workbench.Inventory.Items.Single(item => item.PartId == partId));

    [Fact]
    public void A_cable_takes_a_click_for_each_end_each_a_row_of_plugs_running_right_from_plug_1()
    {
        Take(TestParts.Cable.Id);

        _workbench.PointHandAt(Hole("a5"));
        Assert.Equal([Hole("a5"), Hole("a6"), Hole("a7"), Hole("a8")], _workbench.Preview!.FirstPlugs);
        Assert.False(_workbench.Preview.IsBlocked);
        _workbench.PlaceInHand(Hole("a5"));
        _workbench.PlaceInHand(Hole("a20"));

        var add = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(new WireEnd([H("a5"), H("a6"), H("a7"), H("a8")]), add.From);
        Assert.Equal(new WireEnd([H("a20"), H("a21"), H("a22"), H("a23")]), add.To);
        Assert.Null(_workbench.Inventory.InHand);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void The_rotation_key_turns_the_end_being_placed_and_each_end_keeps_its_own_orientation()
    {
        Take(TestParts.Cable.Id);

        _workbench.PointHandAt(Hole("a5"));
        _workbench.Turn();
        Assert.Equal([Hole("a5"), Hole("b5"), Hole("c5"), Hole("d5")], _workbench.Preview!.FirstPlugs);
        _workbench.PlaceInHand(Hole("a5"));
        Assert.Equal([Hole("a5"), Hole("b5"), Hole("c5"), Hole("d5")], _workbench.Preview!.FirstPlugs);

        // The second end starts as the first and is turned on its own: left, plug 1 on the right.
        _workbench.PointHandAt(Hole("a23"));
        _workbench.Turn();
        Assert.Equal([Hole("a23"), Hole("a22"), Hole("a21"), Hole("a20")], _workbench.Preview!.LastPlugs);
        Assert.Equal([Hole("a5"), Hole("b5"), Hole("c5"), Hole("d5")], _workbench.Preview.FirstPlugs);
        _workbench.PlaceInHand(Hole("a23"));

        var add = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(new WireEnd([H("a5"), H("b5"), H("c5"), H("d5")], Orientation.Quarter), add.From);
        Assert.Equal(new WireEnd([H("a23"), H("a22"), H("a21"), H("a20")], Orientation.Half), add.To);
        Frame();
        var placed = _workbench.Layout.Wires.Single();
        Assert.Equal(4, placed.Wire.Wire.Conductors);
    }

    [Fact]
    public void Turning_the_other_way_goes_up()
    {
        Take(TestParts.Cable.Id);
        _workbench.PointHandAt(Hole("e5"));

        _workbench.Turn(clockwise: false);

        Assert.Equal(Orientation.ThreeQuarters, _workbench.HandOrientation);
        Assert.Equal([Hole("e5"), Hole("d5"), Hole("c5"), Hole("b5")], _workbench.Preview!.FirstPlugs);
    }

    [Fact]
    public void A_row_that_is_not_all_holes_is_shown_refused_and_the_first_end_is_not_planted()
    {
        Take(TestParts.Cable.Id);
        _workbench.PointHandAt(Hole("e5"));
        _workbench.Turn();

        Assert.True(_workbench.Preview!.IsBlocked);
        _workbench.PlaceInHand(Hole("e5"));

        Assert.False(_workbench.IsFirstEndPlanted);
        Assert.Equal(RejectionKeys.CableEndNotARow, Assert.Single(_refusals).Key);
        Assert.Single(_channels.Sent);
    }

    [Fact]
    public void A_second_end_that_does_not_make_a_row_is_sent_so_that_the_logic_says_why()
    {
        Take(TestParts.Cable.Id);
        _workbench.PlaceInHand(Hole("a5"));

        // Plugs on holes from j62, running right, fall off the board: two plugs only.
        _workbench.PlaceInHand(Hole("j62"));
        Frame();

        var add = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(2, add.To.Plugs.Count);
        Assert.Equal(RejectionKeys.CableWrongPlugCount, Assert.Single(_refusals).Key);
        Assert.NotNull(_workbench.Inventory.InHand);
    }

    [Fact]
    public void A_taken_hole_in_the_row_is_shown_refused()
    {
        Take(TestParts.Wire.Id);
        _workbench.PlaceInHand(Hole("a7"));
        _workbench.PlaceInHand(Hole("a30"));
        Frame();
        Take(TestParts.Cable.Id);

        _workbench.PointHandAt(Hole("a5"));

        Assert.True(_workbench.Preview!.IsBlocked);
        Assert.Equal([Hole("a7")], _workbench.Preview.TakenHoles);
    }

    [Fact]
    public void The_rotation_key_does_nothing_to_a_wire_of_one_conductor()
    {
        Take(TestParts.Wire.Id);
        _workbench.PointHandAt(Hole("a5"));

        _workbench.Turn();

        Assert.Equal(Orientation.None, _workbench.HandOrientation);
        Assert.Null(_workbench.Preview!.FirstPlugs);
        Assert.Equal(2, _workbench.Preview.Pins.Count);
    }

    [Fact]
    public void Dragging_between_holes_with_the_hand_empty_draws_a_wire_never_a_cable()
    {
        _workbench.ConnectHoles(Hole("a5"), Hole("a9"));

        var add = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(TestParts.Wire.Id, add.PartId);
    }

    [Fact]
    public void The_pointer_on_a_cable_plug_names_nothing_and_a_pin_of_another_part_under_a_plug_is_named()
    {
        _workbench.DropPart(TestParts.Module.Id, new PaintPoint(300, 3000));
        Frame();
        var module = _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Module.Id);
        Take(TestParts.Cable.Id);
        _workbench.PlaceInHand(Hole("a5"));
        _workbench.PlaceInHand(module.Pins[0]);
        Frame();
        Assert.Empty(_refusals);

        Assert.Null(_workbench.Layout.PinTagAt(Hole("a5")));
        Assert.Null(_workbench.Layout.PinTagAt(Hole("a6")));
        var tag = _workbench.Layout.PinTagAt(module.Pins[0]);
        Assert.NotNull(tag);
        Assert.Equal(module.Pins[0], tag.At);
    }

    [Fact]
    public void A_cable_is_bent_and_removed_like_a_wire()
    {
        Take(TestParts.Cable.Id);
        _workbench.PlaceInHand(Hole("a5"));
        _workbench.PlaceInHand(Hole("a20"));
        Frame();
        var id = _workbench.Layout.Wires.Single().Wire.Wire.Id;

        var middle = _workbench.Layout.Wires.Single().Curve.Samples[_workbench.Layout.Wires.Single().Curve.Samples.Count / 2].At;
        _workbench.Select(middle);
        Assert.Equal(new WorkbenchItem(id, IsWire: true), _workbench.Selected);
        Assert.True(_workbench.GrabWire(middle));
        _workbench.DragBendTo(middle + new PaintPoint(0, 400));
        _workbench.DropBend();
        Frame();
        var bend = Assert.IsType<BendWire>(_channels.Sent[^1]);
        Assert.Equal(id, bend.PlacedId);
        Assert.Single(bend.Bends);
        Assert.Equal(4, _workbench.Layout.Wires.Single().Wire.Wire.Conductors);

        _workbench.RemoveSelected();
        Frame();

        Assert.IsType<RemoveWire>(_channels.Sent[^1]);
        Assert.Empty(_workbench.Layout.Wires);
    }

    [Fact]
    public void The_preview_draws_the_housing_over_the_row_and_marks_each_hole_it_goes_in_taken_ones_included()
    {
        Take(TestParts.Wire.Id);
        _workbench.PlaceInHand(Hole("a7"));
        _workbench.PlaceInHand(Hole("a30"));
        Frame();
        Take(TestParts.Cable.Id);
        _workbench.PointHandAt(Hole("a5"));
        var painter = new RecordingPainter();

        new PreviewPainter(new ViewLog()).Draw(painter, _workbench.Preview!);

        var housing = Assert.Single(painter.Calls.OfType<RectangleCall>(), call => call.Fill == PackagePainter.PlugHousing);
        Assert.All(new[] { "a5", "a6", "a7", "a8" }, name => Assert.True(housing.Rectangle.Contains(Hole(name))));
        Assert.Equal(4, painter.Calls.OfType<EllipseCall>().Count(call => call.Stroke is not null));
    }

    // ---- Moving an end of a placed cable. ----

    private static readonly PaintPoint Nowhere = new(3000, 5000);

    /// <summary>A cable from holes <c>a5</c>–<c>a8</c> to <c>a20</c>–<c>a23</c>, its command and the hand forgotten.</summary>
    private int PlaceCable()
    {
        Take(TestParts.Cable.Id);
        _workbench.PlaceInHand(Hole("a5"));
        _workbench.PlaceInHand(Hole("a20"));
        Frame();
        return _workbench.Layout.Wires[^1].Wire.Wire.Id;
    }

    private void Drag(PaintPoint from, PaintPoint to)
    {
        Assert.True(_workbench.GrabEnd(from));
        _workbench.DragEndTo(to);
    }

    private static WireEnd Ends(params string[] holes) => new([.. holes.Select(H)]);

    [Fact]
    public void Dragging_a_plug_moves_its_end_the_plug_grabbed_staying_under_the_pointer()
    {
        var id = PlaceCable();

        Drag(Hole("a7"), Hole("c32"));
        _workbench.DropEnd(Hole("c32"));

        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal((id, WireEndSide.From, Ends("c30", "c31", "c32", "c33")), (move.PlacedId, move.Side, move.End));
        Frame();
        Assert.Empty(_refusals);
        Assert.Equal(Hole("c30"), _workbench.Layout.Wires.Single().FromPlugs![0]);
    }

    [Fact]
    public void The_other_end_is_grabbed_by_any_of_its_plugs()
    {
        PlaceCable();

        Drag(Hole("a23"), Hole("a43"));
        _workbench.DropEnd(Hole("a43"));

        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal((WireEndSide.To, Ends("a40", "a41", "a42", "a43")), (move.Side, move.End));
    }

    [Fact]
    public void The_rotation_key_turns_the_end_being_moved_around_the_plug_grabbed()
    {
        PlaceCable();

        Drag(Hole("a6"), Hole("b30"));
        _workbench.Turn();

        Assert.Equal([Hole("a30"), Hole("b30"), Hole("c30"), Hole("d30")], _workbench.Preview!.FirstPlugs);
        Assert.False(_workbench.Preview.IsBlocked);
        Assert.Equal(Orientation.None, _workbench.HandOrientation);
        _workbench.DropEnd(Hole("b30"));
        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal(new WireEnd([H("a30"), H("b30"), H("c30"), H("d30")], Orientation.Quarter), move.End);
    }

    [Fact]
    public void The_preview_shows_the_whole_cable_with_its_Bends_and_the_target_holes()
    {
        var id = PlaceCable();
        _workbench.Select(Hole("a5"));
        var middle = _workbench.Layout.Wires.Single().Curve.Samples[8].At;
        _workbench.GrabWire(middle);
        _workbench.DragBendTo(new PaintPoint(1200, 1800));
        _workbench.DropBend();
        Frame();

        // Over its own holes: they count as free.
        Drag(Hole("a5"), Hole("a6"));

        var preview = _workbench.Preview!;
        Assert.Equal(id, preview.PlacedId);
        Assert.False(preview.IsBlocked);
        Assert.Equal([Hole("a6"), new PaintPoint(1200, 1800), Hole("a20")], preview.Pins);
        Assert.Equal([Hole("a6"), Hole("a7"), Hole("a8"), Hole("a9")], preview.FirstPlugs);
        Assert.Equal([Hole("a20"), Hole("a21"), Hole("a22"), Hole("a23")], preview.LastPlugs);
        Assert.Equal(preview.FirstPlugs, preview.Holes);
        _workbench.DropEnd(Hole("a6"));
        Frame();
        Assert.Equal([new WorkbenchPoint(1200, 1800)], _workbench.Layout.Wires.Single().Wire.Wire.Bends);
        Assert.Null(_workbench.Preview);
    }

    [Fact]
    public void The_preview_of_an_end_being_moved_keeps_the_Corners_of_the_cable()
    {
        PlaceCable();
        _workbench.Select(Hole("a5"));
        _workbench.DoubleClickAt(_workbench.Layout.Wires.Single().Curve.Samples[8].At);
        Frame();

        Drag(Hole("a5"), Hole("c32"));

        Assert.Equal([false, true, false], _workbench.Preview!.Corners);
    }

    [Fact]
    public void Undo_while_an_end_is_moved_cancels_the_move_and_redo_waits()
    {
        PlaceCable();
        Drag(Hole("a5"), Hole("c32"));
        var sent = _channels.Sent.Count;

        Assert.True(_workbench.IsGestureUnderway);
        _workbench.Redo();
        _workbench.Undo();

        Assert.False(_workbench.IsMovingEnd);
        Assert.Null(_workbench.Preview);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void A_row_on_the_other_end_of_the_cable_is_shown_refused_and_the_logic_says_why()
    {
        PlaceCable();

        Drag(Hole("a5"), Hole("a19"));

        Assert.True(_workbench.Preview!.IsBlocked);
        Assert.Equal([Hole("a20"), Hole("a21"), Hole("a22")], _workbench.Preview.TakenHoles);
        _workbench.DropEnd(Hole("a19"));
        Frame();
        Assert.Equal(RejectionKeys.HoleOccupied, Assert.Single(_refusals).Key);
        Assert.Equal(Hole("a5"), _workbench.Layout.Wires.Single().FromPlugs![0]);
    }

    [Fact]
    public void A_row_that_does_not_fit_is_refused_with_its_reason_and_nothing_is_sent()
    {
        PlaceCable();
        var sent = _channels.Sent.Count;

        Drag(Hole("a5"), Hole("j62"));

        Assert.True(_workbench.Preview!.IsBlocked);
        _workbench.DropEnd(Hole("j62"));
        Assert.Equal(RejectionKeys.CableEndNotARow, Assert.Single(_refusals).Key);
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Null(_workbench.Preview);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Letting_an_end_go_on_nothing_or_where_it_was_sends_nothing(bool back)
    {
        PlaceCable();
        var sent = _channels.Sent.Count;
        var to = back ? Hole("a6") : Nowhere;

        Drag(Hole("a6"), Nowhere);
        _workbench.DragEndTo(to);
        _workbench.DropEnd(to);

        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Empty(_refusals);
        Assert.Null(_workbench.Preview);
    }

    [Fact]
    public void Escape_leaves_the_cable_as_it_was()
    {
        PlaceCable();
        var sent = _channels.Sent.Count;
        Drag(Hole("a5"), Hole("c30"));

        _workbench.Cancel();

        Assert.False(_workbench.IsMovingEnd);
        Assert.Null(_workbench.Preview);
        _workbench.DropEnd(Hole("c30"));
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void A_press_on_a_plug_without_a_drag_selects_the_cable()
    {
        var id = PlaceCable();
        var sent = _channels.Sent.Count;

        Assert.True(_workbench.GrabEnd(Hole("a7")));
        _workbench.DropEnd(Hole("a7"));

        Assert.Equal(new WorkbenchItem(id, IsWire: true), _workbench.Selected);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void An_end_on_pins_is_moved_and_of_two_cables_there_the_one_drawn_last_is_taken()
    {
        _workbench.DropPart(TestParts.Module.Id, new PaintPoint(300, 3000));
        Frame();
        var pin = _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Module.Id).Pins[0];
        foreach (var hole in new[] { "a5", "a20" })
        {
            Take(TestParts.Cable.Id);
            _workbench.PlaceInHand(Hole(hole));
            _workbench.PlaceInHand(pin);
            Frame();
        }
        var last = _workbench.Layout.Wires[^1].Wire.Wire.Id;

        Drag(pin, Hole("a40"));
        _workbench.DropEnd(Hole("a40"));

        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal((last, WireEndSide.To), (move.PlacedId, move.Side));
        Frame();
        Drag(Hole("a40"), pin);
        _workbench.DropEnd(pin);
        Frame();
        Assert.Empty(_refusals);
        Assert.Equal(pin, _workbench.Layout.Wires[^1].ToPlugs![0]);
    }

    [Fact]
    public void A_wire_of_one_conductor_has_no_end_to_grab()
    {
        Take(TestParts.Wire.Id);
        _workbench.PlaceInHand(Hole("a5"));
        _workbench.PlaceInHand(Hole("a30"));
        Frame();

        Assert.False(_workbench.GrabEnd(Hole("a5")));
    }
}
