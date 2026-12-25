using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>Planting the two ends of an instrument's probes by hand: dragged from the instrument to holes, and back.</summary>
public sealed class ProbeGestureTests
{
    private const int BoardId = 1;
    private const int OscilloscopeId = 2;

    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithOscilloscope());
    private readonly Localizer _localizer = new();
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    private static Career CareerWithOscilloscope()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Wire.Id, 2);
        career.Inventory.Add(Oscilloscope.Data.Id, "100-mhz");
        return career;
    }

    public ProbeGestureTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        _workbench.DropPart(Oscilloscope.Data.Id, new PaintPoint(3100, 5000));
        Frame();
    }

    private void Frame()
    {
        _workbench.RequestSnapshot();
        _workbench.TryTakeSnapshot(out _);
        _workbench.TakeEvents();
    }

    private LaidPart LaidOscilloscope => _workbench.Layout.Part(OscilloscopeId)!;

    /// <summary>Where a pin's probe end rests while planted nowhere.</summary>
    private PaintPoint Rest(int pin) => LaidOscilloscope.Origin + LaidOscilloscope.Orientation.Rotate(PackageGeometry.PinOffsets(Oscilloscope.Data)[pin - 1]);

    private PaintPoint Hole(string name) => _workbench.Layout.PointOf(CircuitPoint.AtHole(BoardId, name))!.Value;

    private IEnumerable<(int Pin, string Hole)> Planted => LaidOscilloscope.Part.Part.PlantedPins.Select(pin => (pin.Pin, pin.Hole));

    private void Drag(PaintPoint from, PaintPoint to)
    {
        Assert.True(_workbench.GrabProbe(from));
        _workbench.DragProbeTo(to);
        _workbench.DropProbe(to);
        Frame();
    }

    [Fact]
    public void An_end_dragged_from_the_instrument_to_a_hole_is_planted_there()
    {
        Drag(Rest(Oscilloscope.Tip1), Hole("a5"));
        Drag(Rest(Oscilloscope.Ground1), Hole("a7"));

        Assert.Equal([(1, "a5"), (2, "a7")], Planted.Order());
        Assert.Equal(Hole("a5"), LaidOscilloscope.Pins[0]);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void A_planted_end_moves_to_another_hole_or_comes_out_and_the_other_end_stays()
    {
        Drag(Rest(Oscilloscope.Tip1), Hole("a5"));
        Drag(Rest(Oscilloscope.Ground1), Hole("a7"));

        Drag(Hole("a5"), Hole("c20"));
        Assert.Equal([(1, "c20"), (2, "a7")], Planted.Order());

        Drag(Hole("c20"), Rest(Oscilloscope.Tip1));
        Assert.Equal([(2, "a7")], Planted);
    }

    [Fact]
    public void While_an_end_is_held_it_is_shown_under_the_pointer_red_over_a_taken_hole_which_refuses_it()
    {
        Drag(Rest(Oscilloscope.Tip1), Hole("a5"));

        Assert.True(_workbench.GrabProbe(Rest(Oscilloscope.Tip2)));
        _workbench.DragProbeTo(Hole("a9"));
        Assert.Equal(new ProbeInHand(OscilloscopeId, 1, true, Rest(Oscilloscope.Tip2), Hole("a9"), false), _workbench.ProbeInHand);
        _workbench.DragProbeTo(Hole("a5"));
        Assert.True(_workbench.ProbeInHand!.IsBlocked);
        _workbench.DropProbe(Hole("a5"));
        Frame();

        Assert.Null(_workbench.ProbeInHand);
        Assert.Equal(RejectionKeys.HoleOccupied, Assert.Single(_refusals).Key);
        Assert.Equal([(1, "a5")], Planted);
    }

    [Fact]
    public void Escape_leaves_the_end_where_it_was_and_a_click_on_it_selects_the_instrument()
    {
        Assert.True(_workbench.GrabProbe(Rest(Oscilloscope.Tip1)));
        _workbench.DragProbeTo(Hole("a5"));
        var sent = _channels.Sent.Count;
        _workbench.Cancel();
        Assert.False(_workbench.IsMovingProbe);

        Assert.True(_workbench.GrabProbe(Rest(Oscilloscope.Tip1)));
        _workbench.DropProbe(Rest(Oscilloscope.Tip1));

        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Equal(new WorkbenchItem(OscilloscopeId, IsWire: false), _workbench.Selected);
    }

    [Fact]
    public void No_wire_starts_on_a_probe_s_end()
    {
        Assert.Null(_workbench.Layout.ConnectionAt(Rest(Oscilloscope.Tip1)));
        Assert.False(_workbench.GrabProbe(Hole("a5")));
    }

    [Fact]
    public void Moving_and_turning_the_instrument_leaves_its_probes_in_their_holes()
    {
        Drag(Rest(Oscilloscope.Tip1), Hole("a5"));
        var origin = LaidOscilloscope.Origin;
        var grab = origin + new PaintPoint(3500, 2300);

        Assert.True(_workbench.GrabPart(grab));
        _workbench.MoveGrabbedTo(grab + new PaintPoint(500, 200));
        Assert.Equal(Hole("a5"), _workbench.Preview!.Pins[0]);
        Assert.False(_workbench.Preview.IsBlocked);
        _workbench.DropGrabbed(grab + new PaintPoint(500, 200));
        Frame();
        Assert.Equal(origin + new PaintPoint(500, 200), LaidOscilloscope.Origin);
        Assert.Equal([(1, "a5")], Planted);

        _workbench.Select(LaidOscilloscope.Origin + new PaintPoint(3500, 2300));
        _workbench.Turn();
        Frame();
        Assert.NotEqual(Orientation.None, LaidOscilloscope.Orientation);
        Assert.Equal([(1, "a5")], Planted);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void Moving_the_breadboard_takes_the_probes_ends_along_and_not_the_instrument()
    {
        Drag(Rest(Oscilloscope.Tip1), Hole("a5"));
        var origin = LaidOscilloscope.Origin;
        var board = _workbench.Layout.Part(BoardId)!;
        var grab = new PaintPoint(board.Bounds.X + 5, board.Bounds.Y + 5);

        Assert.True(_workbench.GrabPart(grab));
        _workbench.MoveGrabbedTo(grab + new PaintPoint(1000, 0));
        Assert.Empty(_workbench.Preview!.CarriedParts);
        _workbench.DropGrabbed(grab + new PaintPoint(1000, 0));
        Frame();

        Assert.Equal(origin, LaidOscilloscope.Origin);
        Assert.Equal([(1, "a5")], Planted);
        Assert.Equal(Hole("a5"), LaidOscilloscope.Pins[0]);
    }
}
