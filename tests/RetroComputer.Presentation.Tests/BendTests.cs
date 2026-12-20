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
        Assert.Equal([new PaintPoint(1200, -300)], _workbench.SelectedBends);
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
