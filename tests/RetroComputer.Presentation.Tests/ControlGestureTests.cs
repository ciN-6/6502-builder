using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// A module plugged into the breadboard, and its controls operated with the pointer, each turned into a command,
/// against a real logic loop run by hand.
/// </summary>
public sealed class ControlGestureTests
{
    private const int BoardId = 1, ClockId = 2;
    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithAClock());
    private readonly WorkbenchViewModel _workbench;

    public ControlGestureTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _ => { });
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
    }

    /// <summary>The test career, with a clock module owned at the fast grade.</summary>
    private static Game.Career CareerWithAClock()
    {
        var career = TestParts.Career();
        career.Inventory.Add(ClockModule.Data.Id);
        career.OwnGrade(ClockModule.Data.Id, ClockModule.Fast);
        return career;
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

    /// <summary>The clock module dropped with its pin 1 a little off hole j40, so that its connector plugs into j40 to j42.</summary>
    private LaidPart PlaceClock()
    {
        var body = PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data));
        _workbench.DropPart(ClockModule.Data.Id, Hole("j40") + body.Centre + new PaintPoint(30, -20));
        Frame();
        return _workbench.Layout.Part(ClockId)!;
    }

    private PaintPoint Centre(LaidPart clock, string controlId) =>
        clock.Origin + ClockModule.Data.Controls.Single(control => control.Id == controlId).Bounds!.Value.Centre;

    private List<SetControl> ControlsSent() => [.. _channels.Sent.OfType<SetControl>()];

    [Fact]
    public void A_module_dropped_near_holes_plugs_its_connector_into_them_at_the_grade_the_career_owns()
    {
        PlaceClock();

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(
            [new PlantedPin(1, BoardId, "j40"), new PlantedPin(2, BoardId, "j41"), new PlantedPin(3, BoardId, "j42")],
            place.PlantedPins);
        Assert.Equal(ClockModule.Fast, place.Grade);
        Assert.Equal(Hole("j40"), _workbench.Layout.Part(ClockId)!.Pins[0]);
    }

    [Fact]
    public void A_module_dropped_away_from_holes_lies_on_the_workbench()
    {
        _workbench.DropPart(TestParts.Module.Id, new PaintPoint(150, 4000));

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Empty(place.PlantedPins ?? []);
    }

    [Fact]
    public void A_click_on_the_knob_turns_it_to_its_next_open_position_and_back_to_the_first_after_the_last()
    {
        var clock = PlaceClock();

        for (var click = 0; click < ClockModule.Frequencies.Length; click++)
        {
            Assert.True(_workbench.PressControl(Centre(clock, "frequency")));
            _workbench.ReleaseControl();
            Frame();
            clock = _workbench.Layout.Part(ClockId)!;
        }

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 0], ControlsSent().Select(command => command.Value));
        Assert.All(ControlsSent(), command => Assert.Equal((ClockId, "frequency"), (command.PlacedId, command.ControlId)));
    }

    [Fact]
    public void A_click_on_the_switch_flips_it_and_the_button_is_pressed_while_held()
    {
        var clock = PlaceClock();

        _workbench.PressControl(Centre(clock, "step-mode"));
        _workbench.ReleaseControl();
        Frame();
        _workbench.PressControl(Centre(clock, "step"));
        Frame();
        Assert.Equal([0, 1, 1], _workbench.Layout.Part(ClockId)!.Part.ControlValues);
        _workbench.ReleaseControl();
        Frame();

        Assert.Equal([("step-mode", 1), ("step", 1), ("step", 0)], ControlsSent().Select(command => (command.ControlId, command.Value)));
        Assert.Equal([0, 1, 0], _workbench.Layout.Part(ClockId)!.Part.ControlValues);
    }

    [Fact]
    public void A_press_away_from_any_control_is_left_to_the_other_gestures()
    {
        var clock = PlaceClock();

        Assert.False(_workbench.PressControl(clock.Pins[0]));
        Assert.False(_workbench.PressControl(Hole("a1")));
        Assert.Empty(ControlsSent());
    }

    [Fact]
    public void The_build_is_drawn_with_each_part_s_controls_and_grade()
    {
        var clock = PlaceClock();
        _workbench.PressControl(Centre(clock, "step-mode"));
        _workbench.ReleaseControl();
        Frame();

        var painter = new RecordingPainter();
        new BuildPainter(new ViewLog()).Draw(painter, _workbench.Layout);

        var expected = new RecordingPainter(controls: [0, 1, 0], grade: ClockModule.Data.Grade(ClockModule.Fast));
        ClockModule.Data.Drawing!.Draw(expected);
        var shown = painter.Calls.OfType<TextCall>().Single(call => call.Text.Text == "core.part.clock-module.runs-at");
        Assert.Equal(expected.Calls.OfType<TextCall>().Single(call => call.Text.IsKey).Text, shown.Text);
        var lever = expected.Calls.OfType<RectangleCall>().Last();
        Assert.Contains(painter.Calls.OfType<RectangleCall>(), call =>
            call.Rectangle == lever.Rectangle with { X = lever.Rectangle.X + clock.Origin.X, Y = lever.Rectangle.Y + clock.Origin.Y });
    }

    [Fact]
    public void A_module_s_board_holds_its_controls_and_its_name_above_them()
    {
        var body = PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data));

        Assert.All(ClockModule.Data.Controls, control =>
        {
            var bounds = control.Bounds!.Value;
            Assert.True(body.Contains(new PaintPoint(bounds.X, bounds.Y)) && body.Contains(new PaintPoint(bounds.Right, bounds.Bottom)));
            Assert.True(bounds.Y - body.Y >= PackageGeometry.ModuleNameMargin);
        });
        Assert.True(body.Bottom < 0);
    }
}
