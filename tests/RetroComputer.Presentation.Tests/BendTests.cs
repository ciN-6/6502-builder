using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>Bending the wire selected: its Bends added, moved and removed, each change one <see cref="BendWire"/>.</summary>
public sealed class BendTests
{
    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), TestParts.Career());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    public BendTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
        _workbench.ConnectHoles(Hole("a5"), Hole("a15"));
        Frame();
        Assert.Empty(_refusals);
    }

    private LaidWire Wire => Assert.Single(_workbench.Layout.Wires);

    /// <summary>The middle of the wire as it is drawn: it sags below the straight line between its ends.</summary>
    private PaintPoint OnCurve => Wire.Curve.Samples[Wire.Curve.Samples.Count / 2].At;

    [Fact]
    public void A_click_on_the_curve_selects_the_wire_and_a_click_on_the_straight_line_away_from_it_does_not()
    {
        var straight = new PaintPoint((Hole("a5").X + Hole("a15").X) / 2, Hole("a5").Y);
        Assert.True(OnCurve.Y - straight.Y > WorkbenchLayout.WireReachMils);

        _workbench.Select(straight);
        Assert.NotEqual(new WorkbenchItem(Wire.Wire.Wire.Id, IsWire: true), _workbench.Selected);

        _workbench.Select(OnCurve);
        Assert.Equal(new WorkbenchItem(Wire.Wire.Wire.Id, IsWire: true), _workbench.Selected);
    }

    [Fact]
    public void A_wire_not_selected_does_not_bend_and_its_holes_still_draw_wires()
    {
        Assert.False(_workbench.GrabWire(OnCurve));

        _workbench.Select(OnCurve);
        Assert.True(_workbench.GrabWire(OnCurve));
        // Over a hole, the wire selected is taken first.
        Assert.NotNull(_workbench.Layout.HoleAt(OnCurve));
    }

    [Fact]
    public void Adding_moving_and_removing_bends_sends_all_of_them_in_order_along_the_wire()
    {
        _workbench.Select(OnCurve);
        var bend = new PaintPoint(1500, -400);

        Assert.True(_workbench.GrabWire(OnCurve));
        _workbench.DragBendTo(new PaintPoint(1200.4, -300.3));
        Assert.Equal([new BendHandle(new PaintPoint(1200, -300), false)], _workbench.SelectedBends);
        Assert.Equal(3, _workbench.Preview?.Pins.Count);
        _workbench.DragBendTo(bend);
        _workbench.DropBend();
        Frame();

        var first = Assert.IsType<BendWire>(_channels.Sent[^1]);
        Assert.Equal(Wire.Wire.Wire.Id, first.PlacedId);
        Assert.Equal([new WorkbenchPoint(1500, -400)], first.Bends);
        Assert.Null(_workbench.Preview);

        // A Bend between the first and the one there: it goes first.
        var early = Wire.Curve.Samples.First(sample => sample.Segment == 0 && sample.At.X > Hole("a5").X + 200).At;
        Assert.True(_workbench.GrabWire(early));
        _workbench.DragBendTo(new PaintPoint(600, -200));
        _workbench.DropBend();
        Frame();
        Assert.Equal([new WorkbenchPoint(600, -200), new WorkbenchPoint(1500, -400)], Assert.IsType<BendWire>(_channels.Sent[^1]).Bends);

        // The Bend there, dragged elsewhere.
        Assert.True(_workbench.GrabWire(bend + new PaintPoint(10, 10)));
        _workbench.DragBendTo(new PaintPoint(1500, -600));
        _workbench.DropBend();
        Frame();
        Assert.Equal([new WorkbenchPoint(600, -200), new WorkbenchPoint(1500, -600)], Assert.IsType<BendWire>(_channels.Sent[^1]).Bends);

        // A right click on a Bend takes it off and keeps the wire.
        Assert.True(_workbench.RemoveBendAt(new PaintPoint(600, -200)));
        Frame();
        Assert.Equal([new WorkbenchPoint(1500, -600)], Assert.IsType<BendWire>(_channels.Sent[^1]).Bends);
        Assert.Single(_workbench.Layout.Wires);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void Escape_while_bending_sends_nothing_and_Delete_removes_the_whole_wire()
    {
        _workbench.Select(OnCurve);
        var sent = _channels.Sent.Count;

        _workbench.GrabWire(OnCurve);
        _workbench.DragBendTo(new PaintPoint(1200, -300));
        _workbench.Cancel();
        _workbench.DropBend();
        // Taken and let go without moving: nothing either.
        _workbench.GrabWire(OnCurve);
        _workbench.DropBend();

        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Null(_workbench.Preview);
        Assert.NotNull(_workbench.Selected);

        _workbench.RemoveSelected();
        Assert.Equal(new RemoveWire(_workbench.LastCommandId, Wire.Wire.Wire.Id), _channels.Sent[^1]);
    }

    private BendWire LastBend() => Assert.IsType<BendWire>(_channels.Sent[^1]);

    /// <summary>Selects the wire and gives it a soft Bend at <paramref name="at"/>, then lets the loop answer.</summary>
    private void BendAt(PaintPoint at)
    {
        _workbench.Select(OnCurve);
        Assert.True(_workbench.GrabWire(OnCurve));
        _workbench.DragBendTo(at);
        _workbench.DropBend();
        Frame();
    }

    [Fact]
    public void A_double_click_on_the_wire_selected_adds_one_corner_in_its_place_along_the_wire()
    {
        BendAt(new PaintPoint(1500, -400));
        var sent = _channels.Sent.Count;
        var early = Wire.Curve.Samples.First(sample => sample.Segment == 0 && sample.At.X > Hole("a5").X + 200).At;

        Assert.True(_workbench.DoubleClickAt(early));
        Frame();

        Assert.Equal(sent + 1, _channels.Sent.Count);
        Assert.Equal([new WorkbenchPoint((int)Math.Round(early.X), (int)Math.Round(early.Y), true), new WorkbenchPoint(1500, -400)], LastBend().Bends);
        Assert.Equal([true, false], _workbench.SelectedBends.Select(bend => bend.Corner));
        Assert.Empty(_refusals);
    }

    [Fact]
    public void A_double_click_on_a_wire_not_selected_sends_nothing()
    {
        var sent = _channels.Sent.Count;

        Assert.False(_workbench.DoubleClickAt(OnCurve));

        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void A_double_click_turns_a_soft_bend_into_a_corner_and_a_corner_into_a_soft_bend_one_point_each_time()
    {
        BendAt(new PaintPoint(1500, -400));

        Assert.True(_workbench.DoubleClickAt(new PaintPoint(1510, -390)));
        Frame();
        Assert.Equal([new WorkbenchPoint(1500, -400, true)], LastBend().Bends);
        Assert.Equal([new BendHandle(new PaintPoint(1500, -400), true)], _workbench.SelectedBends);

        Assert.True(_workbench.DoubleClickAt(new PaintPoint(1500, -400)));
        Frame();
        Assert.Equal([new WorkbenchPoint(1500, -400)], LastBend().Bends);
    }

    [Fact]
    public void The_click_part_of_a_double_click_sends_nothing_by_itself()
    {
        BendAt(new PaintPoint(1500, -400));
        var sent = _channels.Sent.Count;

        Assert.True(_workbench.GrabWire(new PaintPoint(1500, -400)));
        _workbench.DropBend();
        Assert.True(_workbench.GrabWire(new PaintPoint(1500, -400)));
        Assert.True(_workbench.DoubleClickAt(new PaintPoint(1500, -400)));
        _workbench.DropBend();

        Assert.Equal(sent + 1, _channels.Sent.Count);
        Assert.False(_workbench.IsBending);
    }

    [Fact]
    public void Dragging_a_corner_moves_it_and_it_stays_a_corner_while_dragging_the_wire_still_adds_a_soft_bend()
    {
        BendAt(new PaintPoint(1500, -400));
        _workbench.DoubleClickAt(new PaintPoint(1500, -400));
        Frame();

        Assert.True(_workbench.GrabWire(new PaintPoint(1500, -400)));
        _workbench.DragBendTo(new PaintPoint(1600, -500));
        _workbench.DropBend();
        Frame();
        Assert.Equal([new WorkbenchPoint(1600, -500, true)], LastBend().Bends);

        var early = Wire.Curve.Samples.First(sample => sample.Segment == 0 && sample.At.X > Hole("a5").X + 200).At;
        Assert.True(_workbench.GrabWire(early));
        _workbench.DragBendTo(new PaintPoint(600, -200));
        _workbench.DropBend();
        Frame();
        Assert.Equal([new WorkbenchPoint(600, -200), new WorkbenchPoint(1600, -500, true)], LastBend().Bends);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void A_point_dragged_onto_its_direct_neighbour_joins_into_one_corner_on_the_point_that_did_not_move(bool movedIsCorner, bool neighbourIsCorner)
    {
        BendAt(new PaintPoint(1500, -400));
        var early = Wire.Curve.Samples.First(sample => sample.Segment == 0 && sample.At.X > Hole("a5").X + 200).At;
        Assert.True(_workbench.GrabWire(early));
        _workbench.DragBendTo(new PaintPoint(600, -200));
        _workbench.DropBend();
        Frame();
        if (movedIsCorner)
            _workbench.DoubleClickAt(new PaintPoint(600, -200));
        Frame();
        if (neighbourIsCorner)
            _workbench.DoubleClickAt(new PaintPoint(1500, -400));
        Frame();
        var sent = _channels.Sent.Count;

        Assert.True(_workbench.GrabWire(new PaintPoint(600, -200)));
        _workbench.DragBendTo(new PaintPoint(1500 - 45, -400));
        // Before the release, the preview already shows the one Corner.
        Assert.Equal([new BendHandle(new PaintPoint(1500, -400), true)], _workbench.SelectedBends);
        Assert.Equal([false, true, false], _workbench.Preview!.Corners);
        _workbench.DropBend();
        Frame();

        Assert.Equal(sent + 1, _channels.Sent.Count);
        Assert.Equal([new WorkbenchPoint(1500, -400, true)], LastBend().Bends);
    }

    [Fact]
    public void Moving_away_from_the_neighbour_before_the_release_or_Escape_joins_nothing_and_a_wire_end_or_far_point_is_no_neighbour()
    {
        BendAt(new PaintPoint(1500, -400));
        var early = Wire.Curve.Samples.First(sample => sample.Segment == 0 && sample.At.X > Hole("a5").X + 200).At;
        _workbench.GrabWire(early);
        _workbench.DragBendTo(new PaintPoint(600, -200));
        _workbench.DropBend();
        Frame();
        var sent = _channels.Sent.Count;

        // Within reach, then away: a plain move.
        _workbench.GrabWire(new PaintPoint(600, -200));
        _workbench.DragBendTo(new PaintPoint(1500, -400));
        _workbench.DragBendTo(new PaintPoint(1500 - 46, -400));
        Assert.Equal(2, _workbench.SelectedBends.Count);
        _workbench.DropBend();
        Frame();
        Assert.Equal([new WorkbenchPoint(1454, -400), new WorkbenchPoint(1500, -400)], LastBend().Bends);
        Assert.Equal(sent + 1, _channels.Sent.Count);

        // Within reach, then Escape.
        _workbench.GrabWire(new PaintPoint(1454, -400));
        _workbench.DragBendTo(new PaintPoint(1500, -400));
        _workbench.Cancel();
        _workbench.DropBend();
        Assert.Equal(sent + 1, _channels.Sent.Count);

        // Dropped on an end of the wire: no neighbour there, so no join.
        _workbench.GrabWire(new PaintPoint(1454, -400));
        _workbench.DragBendTo(Hole("a15"));
        Assert.Equal(2, _workbench.SelectedBends.Count);
        _workbench.CancelBend();
    }

    [Fact]
    public void A_right_click_on_a_corner_takes_it_off_and_keeps_the_wire()
    {
        BendAt(new PaintPoint(1500, -400));
        _workbench.DoubleClickAt(new PaintPoint(1500, -400));
        Frame();

        Assert.True(_workbench.RemoveBendAt(new PaintPoint(1500, -400)));
        Frame();

        Assert.Empty(LastBend().Bends);
        Assert.Single(_workbench.Layout.Wires);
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
}
