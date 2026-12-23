using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Simulation;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>Moving one end of a placed wire of one conductor, the other end and its Bends staying.</summary>
public sealed class WireEndHandTests
{
    private const int BoardId = 1;
    private static readonly PaintPoint Nowhere = new(12000, 12000);

    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithWires());
    private readonly Localizer _localizer = new();
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    private static Career CareerWithWires()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Wire.Id, 3);
        return career;
    }

    public WireEndHandTests()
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

    private static WireEnd End(string hole) => new([CircuitPoint.AtHole(BoardId, hole)]);

    private int PlaceWire(PaintPoint from, PaintPoint to)
    {
        _workbench.Inventory.TakeCommand.Execute(_workbench.Inventory.Items.Single(item => item.PartId == TestParts.Wire.Id));
        _workbench.PlaceInHand(from);
        _workbench.PlaceInHand(to);
        Frame();
        return _workbench.Layout.Wires[^1].Wire.Wire.Id;
    }

    private PaintPoint ModulePin()
    {
        _workbench.DropPart(TestParts.Module.Id, new PaintPoint(300, 3000));
        Frame();
        return _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Module.Id).Pins[0];
    }

    private void Move(PaintPoint from, PaintPoint to)
    {
        Assert.True(_workbench.GrabEnd(from));
        _workbench.DragEndTo(to);
        _workbench.DropEnd(to);
        Frame();
    }

    private PlacedWire Laid(int id) => _workbench.Layout.Wires.Single(wire => wire.Wire.Wire.Id == id).Wire.Wire;

    [Theory]
    [InlineData("a5", WireEndSide.From, false)]
    [InlineData("a30", WireEndSide.To, false)]
    [InlineData("a5", WireEndSide.From, true)]
    public void An_end_in_a_hole_is_moved_whether_or_not_the_wire_is_selected(string grabbed, WireEndSide side, bool selected)
    {
        var id = PlaceWire(Hole("a5"), Hole("a30"));
        if (selected)
            _workbench.Select(_workbench.Layout.Wires.Single().Curve.Samples[8].At);

        Move(Hole(grabbed), Hole("c40"));

        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal((id, side, End("c40")), (move.PlacedId, move.Side, move.End));
        Assert.Empty(_refusals);
        Assert.Equal(End("c40"), side == WireEndSide.From ? Laid(id).From : Laid(id).To);
        Assert.Equal(side == WireEndSide.From ? End("a30") : End("a5"), side == WireEndSide.From ? Laid(id).To : Laid(id).From);
    }

    [Fact]
    public void The_preview_keeps_the_Bends_and_Corners_and_the_move_leaves_them()
    {
        var id = PlaceWire(Hole("a5"), Hole("a30"));
        _workbench.Select(_workbench.Layout.Wires.Single().Curve.Samples[8].At);
        _workbench.DoubleClickAt(_workbench.Layout.Wires.Single().Curve.Samples[8].At);
        Frame();
        var bends = Laid(id).Bends;
        var bend = new PaintPoint(bends[0].XMils, bends[0].YMils);

        Assert.True(_workbench.GrabEnd(Hole("a5")));
        _workbench.DragEndTo(Hole("c40"));

        var preview = _workbench.Preview!;
        Assert.Equal(id, preview.PlacedId);
        Assert.False(preview.IsBlocked);
        Assert.Equal([Hole("c40"), bend, Hole("a30")], preview.Pins);
        Assert.Equal([false, true, false], preview.Corners);
        Assert.Equal([Hole("c40")], preview.Holes);
        _workbench.DropEnd(Hole("c40"));
        Frame();
        Assert.Equal(bends, Laid(id).Bends);
    }

    [Fact]
    public void The_rotation_key_does_not_turn_the_end_of_a_wire()
    {
        PlaceWire(Hole("a5"), Hole("a30"));
        Assert.True(_workbench.GrabEnd(Hole("a5")));
        _workbench.DragEndTo(Hole("c40"));

        _workbench.Turn();
        _workbench.DropEnd(Hole("c40"));

        Assert.Equal(Orientation.None, Assert.IsType<MoveWireEnd>(_channels.Sent[^1]).End.Orientation);
    }

    [Fact]
    public void An_end_on_a_pin_is_grabbed_only_when_the_wire_is_selected_even_under_a_wire_drawn_later()
    {
        var pin = ModulePin();
        var first = PlaceWire(Hole("a5"), pin);
        PlaceWire(Hole("a20"), pin);
        Assert.False(_workbench.GrabEnd(pin));

        _workbench.Select(Hole("a5"));
        Move(pin, Hole("a40"));

        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal((first, WireEndSide.To, End("a40")), (move.PlacedId, move.Side, move.End));
        Assert.Empty(_refusals);
    }

    [Fact]
    public void A_hole_end_is_moved_onto_a_pin()
    {
        var pin = ModulePin();
        var id = PlaceWire(Hole("a5"), Hole("a30"));

        Move(Hole("a30"), pin);

        Assert.Empty(_refusals);
        Assert.Equal(pin, _workbench.Layout.Wires.Single(wire => wire.Wire.Wire.Id == id).ToPlugs![0]);
    }

    [Theory]
    [InlineData("a30")]
    [InlineData("a20")]
    public void An_occupied_hole_the_other_end_included_is_shown_refused_and_nothing_changes(string target)
    {
        var id = PlaceWire(Hole("a5"), Hole("a30"));
        PlaceWire(Hole("a20"), Hole("a45"));

        Assert.True(_workbench.GrabEnd(Hole("a5")));
        _workbench.DragEndTo(Hole(target));
        Assert.True(_workbench.Preview!.IsBlocked);
        _workbench.DropEnd(Hole(target));
        Frame();

        Assert.Equal(End("a5"), Laid(id).From);
        Assert.Equal(End("a30"), Laid(id).To);
    }

    [Fact]
    public void Letting_an_end_go_on_nothing_sends_nothing()
    {
        PlaceWire(Hole("a5"), Hole("a30"));
        var sent = _channels.Sent.Count;

        Move(Hole("a5"), Nowhere);

        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Empty(_refusals);
        Assert.Null(_workbench.Preview);
    }

    [Fact]
    public void Undo_and_redo_move_the_end_back_and_again_freeing_and_taking_the_holes()
    {
        var id = PlaceWire(Hole("a5"), Hole("a30"));
        Move(Hole("a5"), Hole("c40"));

        _workbench.Undo();
        Frame();
        Assert.Equal(End("a5"), Laid(id).From);
        Assert.True(_workbench.Layout.IsTaken(BoardId, "a5"));
        Assert.False(_workbench.Layout.IsTaken(BoardId, "c40"));

        _workbench.Redo();
        Frame();
        Assert.Equal(End("c40"), Laid(id).From);
        Assert.True(_workbench.Layout.IsTaken(BoardId, "c40"));
        Assert.False(_workbench.Layout.IsTaken(BoardId, "a5"));
    }

    [Fact]
    public void A_click_on_an_end_selects_the_wire_and_a_double_click_there_adds_no_Corner()
    {
        var id = PlaceWire(Hole("a5"), Hole("a30"));
        var sent = _channels.Sent.Count;

        Assert.True(_workbench.GrabEnd(Hole("a5")));
        _workbench.DropEnd(Hole("a5"));

        Assert.Equal(new WorkbenchItem(id, IsWire: true), _workbench.Selected);
        Assert.False(_workbench.DoubleClickAt(Hole("a5")));
        Assert.Equal(sent, _channels.Sent.Count);
    }
}
