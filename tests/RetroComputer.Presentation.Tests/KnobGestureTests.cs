using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The potentiometer's knob turned with the pointer: press and drag, up or to the right for clockwise, Shift to go finer, the
/// same speed at every Zoom, a <see cref="SetControl"/> sent along the gesture, and the part never moved by it.
/// </summary>
public sealed class KnobGestureTests
{
    private const int BoardId = 1, PotId = 2;
    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithAPot());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    private static Career CareerWithAPot()
    {
        var career = TestParts.Career();
        career.Inventory.Add(Potentiometer.Data.Id, 2);
        return career;
    }

    public KnobGestureTests()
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

    /// <summary>The pot dropped on the breadboard with its pins in h20, g21 and h22.</summary>
    private LaidPart PlacePot()
    {
        var body = PackageGeometry.Body(Potentiometer.Data, PackageGeometry.PinOffsets(Potentiometer.Data));
        _workbench.DropPart(Potentiometer.Data.Id, Hole("h20") + body.Centre + new PaintPoint(20, 15));
        Frame();
        return _workbench.Layout.Part(PotId)!;
    }

    private PaintPoint KnobCentre(LaidPart pot) => pot.Origin + pot.Orientation.Rotate(Potentiometer.KnobBounds.Centre);

    private List<SetControl> Sent() => [.. _channels.Sent.OfType<SetControl>()];

    private int Angle() => _workbench.Layout.Part(PotId)!.Part.ControlValues[Potentiometer.Angle];

    /// <summary>Where a point of the screen is on the workbench, at the zoom the workbench has now.</summary>
    private PaintPoint OnScreen(double x, double y) => _workbench.ToWorkbench(x, y);

    /// <summary>Presses the knob, moves the pointer by (dx, dy) pixels of the screen, with or without Shift, and lets go.</summary>
    private void Drag(double dx, double dy, bool fine = false)
    {
        var pot = _workbench.Layout.Part(PotId)!;
        var start = _workbench.ToViewport(KnobCentre(pot));
        Assert.True(_workbench.PressControl(OnScreen(start.X, start.Y)));
        _workbench.DragControl(OnScreen(start.X + dx, start.Y + dy), fine);
        _workbench.ReleaseControl();
        Frame();
    }

    [Fact]
    public void The_pot_is_planted_with_its_knob_halfway()
    {
        PlacePot();

        Assert.Equal(Potentiometer.InitialAngle, Angle());
        Assert.Equal(
            [new PlantedPin(1, BoardId, "h20"), new PlantedPin(2, BoardId, "g21"), new PlantedPin(3, BoardId, "h22")],
            Assert.IsType<PlacePart>(_channels.Sent[^1]).PlantedPins);
    }

    [Fact]
    public void A_press_on_the_knob_is_a_control_gesture_that_sends_nothing_until_the_pointer_moves()
    {
        var pot = PlacePot();
        var sentBefore = _channels.Sent.Count;

        Assert.True(_workbench.PressControl(KnobCentre(pot)));

        Assert.Equal(sentBefore, _channels.Sent.Count);
        _workbench.ReleaseControl();
        Assert.Equal(sentBefore, _channels.Sent.Count);
    }

    [Theory]
    [InlineData(0, -30, 30)]
    [InlineData(30, 0, 30)]
    [InlineData(0, 30, -30)]
    [InlineData(-30, 0, -30)]
    [InlineData(20, -20, 40)]
    [InlineData(20, 20, 0)]
    public void Up_or_to_the_right_turns_the_knob_clockwise_and_down_or_to_the_left_the_other_way_a_degree_a_pixel(double dx, double dy, int degrees)
    {
        PlacePot();

        Drag(dx, dy);

        Assert.Equal(Potentiometer.InitialAngle + degrees, Angle());
    }

    [Fact]
    public void Shift_makes_the_gesture_four_times_finer()
    {
        PlacePot();

        Drag(0, -80, fine: true);

        Assert.Equal(Potentiometer.InitialAngle + 20, Angle());
    }

    [Fact]
    public void Shift_pressed_or_let_go_halfway_changes_the_speed_from_there_on()
    {
        var pot = PlacePot();
        var start = _workbench.ToViewport(KnobCentre(pot));
        _workbench.PressControl(OnScreen(start.X, start.Y));

        _workbench.DragControl(OnScreen(start.X, start.Y - 40), fine: false);
        _workbench.DragControl(OnScreen(start.X, start.Y - 80), fine: true);
        _workbench.ReleaseControl();
        Frame();

        Assert.Equal(Potentiometer.InitialAngle + 40 + 10, Angle());
    }

    [Fact]
    public void The_knob_stops_at_0_and_at_280_and_comes_back_from_there_as_soon_as_the_pointer_does()
    {
        var pot = PlacePot();
        var start = _workbench.ToViewport(KnobCentre(pot));
        _workbench.PressControl(OnScreen(start.X, start.Y));

        _workbench.DragControl(OnScreen(start.X, start.Y - 1000), fine: false);
        Frame();
        Assert.Equal(Potentiometer.MaxAngle, Angle());

        // The pointer is 720 pixels past the stop; the knob follows it back at once, not after it has made them up.
        _workbench.DragControl(OnScreen(start.X, start.Y - 1000 + 10), fine: false);
        Frame();
        Assert.Equal(Potentiometer.MaxAngle - 10, Angle());

        _workbench.DragControl(OnScreen(start.X, start.Y + 2000), fine: false);
        Frame();
        Assert.Equal(0, Angle());
        _workbench.ReleaseControl();
        Assert.All(Sent(), command => Assert.InRange(command.Value, 0, Potentiometer.MaxAngle));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.5)]
    [InlineData(4)]
    public void A_drag_of_the_same_pixels_turns_the_knob_as_far_at_every_zoom(double zoom)
    {
        _workbench.SetViewport(1200, 800);
        var pot = PlacePot();
        _workbench.ZoomAround(Math.Log(zoom) / Math.Log(1.25), 600, 400);
        Assert.Equal(zoom, _workbench.Zoom, 1e-9);

        Drag(0, -50);

        Assert.Equal(Potentiometer.InitialAngle + 50, Angle());
        Assert.NotNull(pot);
    }

    [Fact]
    public void Each_step_of_the_drag_sends_the_new_angle_while_the_pointer_is_still_down()
    {
        var pot = PlacePot();
        var start = _workbench.ToViewport(KnobCentre(pot));
        _workbench.PressControl(OnScreen(start.X, start.Y));

        _workbench.DragControl(OnScreen(start.X, start.Y - 5), fine: false);
        _workbench.DragControl(OnScreen(start.X, start.Y - 5), fine: false);
        _workbench.DragControl(OnScreen(start.X, start.Y - 12), fine: false);

        Assert.Equal([145, 152], Sent().Select(command => command.Value));
        Assert.All(Sent(), command => Assert.Equal((PotId, "angle"), (command.PlacedId, command.ControlId)));
        _workbench.ReleaseControl();
    }

    [Fact]
    public void A_drag_after_the_pointer_let_go_does_nothing()
    {
        var pot = PlacePot();
        var start = _workbench.ToViewport(KnobCentre(pot));
        _workbench.PressControl(OnScreen(start.X, start.Y));
        _workbench.ReleaseControl();

        _workbench.DragControl(OnScreen(start.X, start.Y - 50), fine: false);

        Assert.Empty(Sent());
    }

    [Fact]
    public void The_gesture_does_not_move_the_part()
    {
        var pot = PlacePot();
        var sentBefore = _channels.Sent.Count;

        Drag(60, -40);

        Assert.DoesNotContain(_channels.Sent.Skip(sentBefore), command => command is MovePart or PlacePart);
        Assert.Equal(pot.Pins, _workbench.Layout.Part(PotId)!.Pins);
        Assert.False(_workbench.IsMoving);
    }

    [Fact]
    public void R_turns_the_part_selected_as_always_and_the_knob_goes_on_turning_where_it_lies_afterwards()
    {
        var pot = PlacePot();
        Drag(0, -20);
        _workbench.Select(pot.Origin + new PaintPoint(Potentiometer.BodyBounds.X + 30, Potentiometer.BodyBounds.Y + 30));
        Frame();
        Assert.Equal(PotId, _workbench.Selected?.PlacedId);

        _workbench.Turn();
        Frame();

        var move = Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Equal(PotId, move.PlacedId);
        var turned = _workbench.Layout.Part(PotId)!;
        Assert.NotEqual(Orientation.None, turned.Orientation);
        Assert.Equal(Potentiometer.InitialAngle + 20, Angle());

        // Its knob lies elsewhere on the workbench now, and is turned there.
        var sentBefore = Sent().Count;
        Drag(0, -10);
        Assert.Equal(Potentiometer.InitialAngle + 30, Angle());
        Assert.Equal(sentBefore + 1, Sent().Count);
    }
}
