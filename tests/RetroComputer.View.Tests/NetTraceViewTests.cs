using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Net trace: Shift held with the pointer on a wire, a hole or a pin highlights the whole Net and names its pins.</summary>
public sealed class NetTraceViewTests
{
    private const int BoardId = 1;
    private readonly FakeChannels _channels;
    private readonly Window _window;
    private readonly CareerViewModel _career;

    public NetTraceViewTests()
    {
        CurrentApp.Localizer.AddTable("en", TestParts.Names);
        var registry = Registry();
        _channels = new FakeChannels(registry, Career);
        var shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _channels, registry);
        _window = new MainWindow { DataContext = shell };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        _career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any());
        Frames(3);
        Workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Settle(() => Workbench.Layout.Part(BoardId) is not null);
        _channels.Sent.Clear();
    }

    private static PartRegistry Registry()
    {
        var registry = TestParts.Registry();
        registry.Register(Resistor.Data);
        registry.Register(PushButton.Data);
        return registry;
    }

    private static Career Career()
    {
        var career = TestParts.Career();
        career.Inventory.Add(Resistor.Data.Id, 2);
        career.Inventory.Add(PushButton.Data.Id, 1);
        return career;
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private EffectsLayer Effects => Find<EffectsLayer>(_window, "Effects");

    private WorkbenchNetTrace Trace => Effects.NetTrace;

    private static void Frames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private void Settle(Func<bool> done)
    {
        Until(() =>
        {
            Frames(1);
            return done();
        });
        Frames(2);
    }

    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), _window)!.Value;
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    /// <summary>The pointer at a point of the workbench with Shift held.</summary>
    private void ShiftOn(PaintPoint point)
    {
        _window.MouseMove(OnScreen(point), RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
        Frames(1);
    }

    private void ShiftOff(PaintPoint point)
    {
        _window.MouseMove(OnScreen(point));
        Dispatcher.UIThread.RunJobs();
        Frames(1);
    }

    private void Wire(string from, string to)
    {
        var count = Workbench.Layout.Wires.Count;
        Workbench.ConnectHoles(Hole(from), Hole(to));
        Settle(() => Workbench.Layout.Wires.Count == count + 1);
    }

    private void Place(string partId, string pin1, PaintPoint offset)
    {
        var count = Workbench.Layout.Parts.Count;
        Workbench.DropPart(partId, Hole(pin1) + offset);
        Settle(() => Workbench.Layout.Parts.Count == count + 1);
    }

    private void PlaceChip(string pin1) => Place(TestParts.Chip.Id, pin1, new PaintPoint(300, -150));

    private void PlaceLeads(string partId, string first, string second)
    {
        var count = Workbench.Layout.Parts.Count;
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == partId));
        Workbench.PlaceInHand(Hole(first));
        Workbench.PlaceInHand(Hole(second));
        Settle(() => Workbench.Layout.Parts.Count == count + 1);
    }

    private static IReadOnlyList<string> Names(WorkbenchNetTrace trace) => [.. trace.Pins.Select(pin => pin.Name).Order()];

    /// <summary>A chip in column 10 and a wire from its strip to column 30.</summary>
    private void ChipAndWire()
    {
        PlaceChip("f10");
        Wire("j10", "a30");
    }

    [AvaloniaFact]
    public void Shift_on_a_wire_highlights_the_whole_net_with_its_wires_holes_and_pin_names()
    {
        ChipAndWire();
        var wire = Workbench.Layout.Wires.Single();

        ShiftOn(wire.Curve.Samples[wire.Curve.Samples.Count / 2].At);

        Assert.Equal(wire.Curve.Samples.Select(sample => sample.At), Assert.Single(Trace.Wires));
        Assert.Equal(["a30", "b30", "c30", "d30", "e30", "f10", "g10", "h10", "i10", "j10"], HoleNames(Trace).Order());
        Assert.Equal(["P1"], Names(Trace));
    }

    private static IEnumerable<PaintPoint> Sorted(IEnumerable<PaintPoint> points) => points.OrderBy(point => point.X).ThenBy(point => point.Y);

    private static IEnumerable<string> HoleNames(WorkbenchNetTrace trace) =>
        trace.Holes.Select(at => Breadboard.Data.Holes.Single(hole => Hole(hole.Name) == at).Name);

    [AvaloniaFact]
    public void Shift_on_a_hole_of_a_strip_shows_everything_joined_to_it()
    {
        ChipAndWire();

        ShiftOn(Hole("h10"));

        Assert.Single(Trace.Wires);
        Assert.Equal(10, Trace.Holes.Count);
        Assert.Equal(["P1"], Names(Trace));
    }

    [AvaloniaFact]
    public void Shift_on_a_hole_of_the_other_end_of_the_wire_shows_the_same_net()
    {
        ChipAndWire();
        ShiftOn(Hole("h10"));
        var first = Trace;

        ShiftOn(Hole("c30"));

        Assert.Equal(Sorted(first.Holes), Sorted(Trace.Holes));
        Assert.Equal(first.Pins.OrderBy(pin => pin.Name), Trace.Pins.OrderBy(pin => pin.Name));
    }

    [AvaloniaFact]
    public void Shift_on_a_pin_not_planted_shows_its_net_and_names_every_pin_on_it()
    {
        PlaceChip("f10");
        Workbench.DropPart(TestParts.Module.Id, new PaintPoint(150, 2600));
        Settle(() => Workbench.Layout.Parts.Count == 3);
        var module = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Module.Id);
        var count = Workbench.Layout.Wires.Count;
        Workbench.ConnectHoles(Hole("c10"), module.Pins[1]);
        Settle(() => Workbench.Layout.Wires.Count == count + 1);

        Assert.Single(Workbench.Layout.Wires);
        ShiftOn(module.Pins[1]);
        Assert.Equal(["P14", "P2"], Names(Trace));
        Assert.Single(Trace.Wires);
        Assert.Contains(module.Pins[1], Trace.Pins.Select(pin => pin.At));
    }

    [AvaloniaFact]
    public void Shift_on_a_part_body_shows_nothing()
    {
        ChipAndWire();
        var chip = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Chip.Id);

        ShiftOn(Hole("f10") + new PaintPoint(300, -150));

        Assert.True(chip.Bounds.Contains(Hole("f10") + new PaintPoint(300, -150)));
        Assert.True(Trace.IsEmpty);
    }

    [AvaloniaFact]
    public void Shift_on_a_hole_with_no_pin_on_its_net_shows_nothing()
    {
        ChipAndWire();

        ShiftOn(Hole("h20"));

        Assert.True(Trace.IsEmpty);
    }

    [AvaloniaFact]
    public void A_resistor_does_not_carry_the_trace_from_one_net_to_the_other()
    {
        PlaceLeads(Resistor.Data.Id, "c20", "c24");

        ShiftOn(Hole("a20"));

        // The resistor's pins are known by number alone: marked, but not named.
        Assert.Equal([""], Names(Trace));
        Assert.DoesNotContain(Hole("c24"), Trace.Holes);
        Assert.Contains(Hole("c20"), Trace.Holes);
    }

    [AvaloniaFact]
    public void A_push_button_joins_its_two_sides_only_while_pressed()
    {
        var body = PackageGeometry.Body(PushButton.Data, PackageGeometry.PinOffsets(PushButton.Data));
        Place(PushButton.Data.Id, "f6", body.Centre);
        var button = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == PushButton.Data.Id);

        ShiftOn(Hole("h6"));
        Assert.Equal(["", ""], Names(Trace));

        Assert.True(Workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        Settle(() => Workbench.Layout.Part(button.Part.Part.Id)!.Part.ControlValues[PushButton.Press] == 1);
        ShiftOn(Hole("h6"));
        Assert.Equal(["", "", "", ""], Names(Trace));

        Workbench.ReleaseControl();
        Settle(() => Workbench.Layout.Part(button.Part.Part.Id)!.Part.ControlValues[PushButton.Press] == 0);
        ShiftOn(Hole("h6"));
        Assert.Equal(["", ""], Names(Trace));
    }

    [AvaloniaFact]
    public void The_trace_is_the_same_switched_off_and_switched_on()
    {
        ChipAndWire();
        ShiftOn(Hole("h10"));
        var off = Trace;

        Click(_window, Find<ToggleSwitch>(_window, "PowerSwitch"));
        Until(() => _channels.Sent.Any(command => command is SetPower { On: true }));
        Frames(3);
        ShiftOn(Hole("i10"));

        Assert.False(Trace.IsEmpty);
        Assert.Equal(Sorted(off.Holes), Sorted(Trace.Holes));
        Assert.Equal(off.Pins.OrderBy(pin => pin.Name), Trace.Pins.OrderBy(pin => pin.Name));
        Assert.Equal(off.Wires.Single(), Trace.Wires.Single());
    }

    [AvaloniaFact]
    public void Letting_go_of_Shift_clears_the_trace_and_the_pointer_leaving_does_too()
    {
        ChipAndWire();
        ShiftOn(Hole("h10"));
        Assert.False(Trace.IsEmpty);

        ShiftOff(Hole("h10"));
        Assert.True(Trace.IsEmpty);

        ShiftOn(Hole("h10"));
        Assert.False(Trace.IsEmpty);
        _window.KeyRelease(Key.LeftShift, RawInputModifiers.None, PhysicalKey.ShiftLeft, null);
        Dispatcher.UIThread.RunJobs();
        Frames(1);
        Assert.True(Trace.IsEmpty);
    }

    [AvaloniaFact]
    public void Pressing_Shift_with_the_pointer_already_still_on_a_point_starts_the_trace()
    {
        ChipAndWire();
        ShiftOff(Hole("h10"));

        _window.KeyPress(Key.LeftShift, RawInputModifiers.Shift, PhysicalKey.ShiftLeft, null);
        Dispatcher.UIThread.RunJobs();
        Frames(1);

        Assert.False(Trace.IsEmpty);
    }

    [AvaloniaFact]
    public void The_trace_follows_the_pointer_from_one_net_to_another()
    {
        ChipAndWire();
        PlaceChip("f40");
        ShiftOn(Hole("h10"));
        Assert.Equal(10, Trace.Holes.Count);

        ShiftOn(Hole("h40"));

        Assert.Equal(5, Trace.Holes.Count);
        Assert.Empty(Trace.Wires);
    }

    [AvaloniaFact]
    public void A_part_in_hand_shows_no_trace()
    {
        ChipAndWire();
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Inverter.Id));

        ShiftOn(Hole("h10"));

        Assert.True(Trace.IsEmpty);
        Workbench.Inventory.EmptyHand();
        ShiftOn(Hole("h10"));
        Assert.False(Trace.IsEmpty);
    }

    [AvaloniaFact]
    public void Pulling_a_wire_shows_no_trace()
    {
        ChipAndWire();
        _window.MouseMove(OnScreen(Hole("h10")), RawInputModifiers.Shift);
        _window.MouseDown(OnScreen(Hole("h10")), MouseButton.Left, RawInputModifiers.Shift);
        _window.MouseMove(OnScreen(Hole("h14")), RawInputModifiers.Shift | RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        Frames(1);

        Assert.True(Trace.IsEmpty);

        _window.MouseUp(OnScreen(Hole("h14")), MouseButton.Left, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void The_trace_comes_back_at_the_end_of_a_gesture_while_Shift_is_still_held()
    {
        ChipAndWire();
        _window.MouseMove(OnScreen(Hole("h10")), RawInputModifiers.Shift);
        _window.MouseDown(OnScreen(Hole("h10")), MouseButton.Left, RawInputModifiers.Shift);
        _window.MouseMove(OnScreen(Hole("h14")), RawInputModifiers.Shift | RawInputModifiers.LeftMouseButton);
        Frames(1);
        _window.MouseUp(OnScreen(Hole("h14")), MouseButton.Left, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
        Frames(2);
        ShiftOn(Hole("j10"));

        Assert.False(Trace.IsEmpty);
    }

    [AvaloniaFact]
    public void Moving_a_part_shows_no_trace()
    {
        ChipAndWire();
        var grab = Hole("f10") + new PaintPoint(300, -150);
        _window.MouseDown(OnScreen(grab), MouseButton.Left, RawInputModifiers.Shift);
        _window.MouseMove(OnScreen(grab + new PaintPoint(600, 0)), RawInputModifiers.Shift | RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        Frames(1);

        Assert.True(Workbench.IsMoving);
        Assert.True(Trace.IsEmpty);

        Workbench.CancelMove();
        _window.MouseUp(OnScreen(grab), MouseButton.Left);
    }

    [AvaloniaFact]
    public void Bending_a_wire_shows_no_trace()
    {
        ChipAndWire();
        var wire = Workbench.Layout.Wires.Single();
        var middle = wire.Curve.Samples[wire.Curve.Samples.Count / 2].At;
        Workbench.Select(middle);
        _window.MouseDown(OnScreen(middle), MouseButton.Left, RawInputModifiers.Shift);
        _window.MouseMove(OnScreen(middle + new PaintPoint(0, 400)), RawInputModifiers.Shift | RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        Frames(1);

        Assert.True(Workbench.IsBending);
        Assert.True(Trace.IsEmpty);

        Workbench.CancelBend();
        _window.MouseUp(OnScreen(middle), MouseButton.Left);
    }

    [AvaloniaFact]
    public void The_trace_is_recomputed_when_the_build_changes()
    {
        ChipAndWire();
        ShiftOn(Hole("h10"));
        Assert.Equal(10, Trace.Holes.Count);

        // A second wire joins another strip to the net, under the pointer that does not move.
        Wire("g10", "a45");
        Frames(2);

        Assert.Equal(15, Trace.Holes.Count);
        Assert.Equal(2, Trace.Wires.Count);

        // And removing it takes the strip off again.
        Workbench.RemoveAt(Workbench.Layout.Wires.Single(each => each.Wire.Wire.Id != Workbench.Layout.Wires[0].Wire.Wire.Id).Curve.Samples[3].At);
        Settle(() => Workbench.Layout.Wires.Count == 1);
        Assert.Equal(10, Trace.Holes.Count);
    }

    [AvaloniaFact]
    public void The_trace_and_the_highlight_of_an_explanation_reference_show_together()
    {
        ChipAndWire();
        Workbench.Highlight(new ReferenceTarget(TestParts.Chip.Id, 3));

        ShiftOn(Hole("h10"));

        Assert.Single(Effects.Highlights.Pins);
        Assert.False(Trace.IsEmpty);
    }

    [AvaloniaFact]
    public void The_trace_sends_no_command_and_is_no_undo_step()
    {
        ChipAndWire();
        _channels.Sent.Clear();

        ShiftOn(Hole("h10"));
        ShiftOff(Hole("h10"));

        Assert.Empty(_channels.Sent);
    }

    [AvaloniaFact]
    public void Shift_and_Ctrl_Z_still_undo_with_the_trace_shown()
    {
        ChipAndWire();
        ShiftOn(Hole("h10"));
        _channels.Sent.Clear();

        _window.KeyPress(Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Z, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(_channels.Sent, command => command is Redo);
    }

    [AvaloniaFact]
    public void The_trace_stays_on_the_right_points_on_a_zoomed_and_moved_workbench()
    {
        ChipAndWire();
        Click(_window, Find<Button>(_window, "ZoomInButton"));
        var (x, y) = Workbench.ToViewport(Hole("h10"));
        Workbench.PanBy(300 - x, 300 - y);
        Render();
        Frames(2);

        ShiftOn(Hole("h10"));

        Assert.Equal(10, Trace.Holes.Count);
        Assert.Equal(["P1"], Names(Trace));
    }
}
