using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The workbench driven with the mouse and the keyboard, with no display, against a fake client of the channels.</summary>
public sealed class WorkbenchViewTests
{
    private const int BoardId = 1;
    private readonly FakeChannels _channels = new(TestParts.Registry(), CareerWithACable);
    private readonly Window _window;
    private readonly CareerViewModel _career;

    private static Career CareerWithACable()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Cable.Id);
        return career;
    }

    public WorkbenchViewTests()
    {
        CurrentApp.Localizer.AddTable("en", TestParts.Names);
        var shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _channels, TestParts.Registry());
        _window = new MainWindow { DataContext = shell };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        _career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any());
        Frames(3);
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private BuildLayer BuildLayer => Find<BuildLayer>(_window, "Build");

    /// <summary>Runs frames of the frame loop: each takes the snapshot asked for at the one before.</summary>
    private static void Frames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>Runs frames until every command sent has made it into the layout.</summary>
    private void Settle()
    {
        Until(() =>
        {
            Frames(1);
            return _channels.Sent.Count == 0 || Workbench.Layout.Version > 0 && LastAppliedIsShown();
        });
        Frames(2);
    }

    private bool LastAppliedIsShown() => _channels.Sent[^1] switch
    {
        PlacePart place => Workbench.Layout.Part(place.PlacedId) is not null,
        AddWire wire => Workbench.Layout.Wires.Any(each => each.Wire.Wire.Id == wire.PlacedId),
        BendWire bend => Workbench.Layout.Wires.Any(each => each.Wire.Wire.Id == bend.PlacedId && each.Wire.Wire.Bends.SequenceEqual(bend.Bends)),
        MovePart move => Workbench.Layout.Part(move.PlacedId)?.Part.Part.Position == move.Position,
        MoveWireEnd moved => Workbench.Layout.Wires.Any(each => each.Wire.Wire.Id == moved.PlacedId
            && (moved.Side == WireEndSide.From ? each.Wire.Wire.From : each.Wire.Wire.To) == moved.End),
        _ => true,
    };

    private void PlaceBoard()
    {
        Workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Settle();
        Assert.NotNull(Workbench.Layout.Part(BoardId));
    }

    private void PlaceChip(string partId, string pin1)
    {
        Workbench.DropPart(partId, Hole(pin1) + new PaintPoint(300, -150));
        Settle();
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    /// <summary>Where a point of the workbench is in the window, through the layers' zoom and pan.</summary>
    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), _window)!.Value;
    }

    private Control InventoryLine(string partId) =>
        _window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("inventory-item") && border.DataContext is InventoryItemViewModel item && item.PartId == partId);

    [AvaloniaFact]
    public void A_part_dragged_from_the_inventory_through_a_zoom_is_placed_at_the_hole_under_the_pointer()
    {
        PlaceBoard();
        Click(_window, Find<Button>(_window, "ZoomInButton"));
        _window.MouseWheel(OnScreen(Hole("j40")), new Vector(0, 1));
        Render();
        Assert.True(Workbench.Zoom > 1.5);

        Drag(_window, Centre(_window, InventoryLine(TestParts.Chip.Id)), OnScreen(Hole("f30") + new PaintPoint(300 + 25, -150 - 20)));

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(TestParts.Chip.Id, place.PartId);
        Assert.Equal(new WorkbenchPoint(2900, 1000), place.Position);
        Assert.Equal(new PlantedPin(1, BoardId, "f30"), place.PlantedPins![0]);
        Assert.Equal(new PlantedPin(14, BoardId, "e30"), place.PlantedPins[13]);
    }

    // ---- Pin labels. ----

    private EffectsLayer Effects => Find<EffectsLayer>(_window, "Effects");

    private PaintPoint ChipPin(int pin) =>
        Workbench.Layout.Parts.Single(part => part.Part.Data.Id == TestParts.Chip.Id).Pins[pin - 1];

    [AvaloniaFact]
    public void Hovering_a_pin_names_it_even_below_the_zoom_where_labels_are_legible()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");

        MoveTo(OnScreen(Hole("e10")));
        Frames(2);

        Assert.Equal(new PinTag(ChipPin(14), "14 \u00B7 P14"), Effects.HoveredPin);

        MoveTo(OnScreen(Hole("a5")));
        Assert.Null(Effects.HoveredPin);
    }

    [AvaloniaFact]
    public void The_pin_name_goes_when_the_part_is_removed_under_a_still_pointer()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        MoveTo(OnScreen(Hole("e10")));
        Frames(2);
        Assert.NotNull(Effects.HoveredPin);

        Workbench.RemoveAt(Hole("f10") + ChipMiddle);
        Settle();

        Assert.Null(Effects.HoveredPin);
    }

    [AvaloniaFact]
    public void A_pin_is_named_with_a_part_in_hand()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        Click(_window, InventoryLine(TestParts.Resistor.Id));

        MoveTo(OnScreen(Hole("e10")));

        Assert.NotNull(Effects.HoveredPin);
    }

    [AvaloniaFact]
    public void A_pin_is_named_while_a_wire_is_drawn()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");

        _window.MouseDown(OnScreen(Hole("a5")), MouseButton.Left);
        _window.MouseMove(OnScreen(Hole("e10")), RawInputModifiers.LeftMouseButton);
        var named = Effects.HoveredPin;
        _window.MouseUp(OnScreen(Hole("e10")), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(named);
    }

    [AvaloniaFact]
    public void The_build_is_drawn_again_by_a_zoom_only_when_labels_appear()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        Render();
        var legible = PinLabels.LegibleZoom(TestParts.Chip);
        var point = OnScreen(Hole("f10"));

        _window.MouseWheel(point, new Vector(0, 1));
        Render();
        var drawn = BuildLayer.RenderCount;
        Assert.True(Workbench.Zoom < legible);
        Assert.Equal(Workbench.Zoom, BuildLayer.Zoom);

        for (var i = 0; i < 60 && Workbench.Zoom < legible; i++)
        {
            _window.MouseWheel(OnScreen(Hole("f10")), new Vector(0, 1));
            Render();
            if (Workbench.Zoom < legible)
                Assert.Equal(drawn, BuildLayer.RenderCount);
        }

        Assert.True(Workbench.Zoom >= legible);
        Assert.Equal(Workbench.Zoom, BuildLayer.Zoom);
        Assert.True(BuildLayer.RenderCount > drawn);
        Screenshots.Save(_window, "pin-labels.png");

        Click(_window, InventoryLine(TestParts.Chip.Id));
        MoveTo(OnScreen(Hole("f30") + ChipMiddle));
        Frames(3);
        Screenshots.Save(_window, "pin-labels-preview.png");
    }

    [AvaloniaFact]
    public void A_reference_hovered_names_its_pin()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");

        Workbench.Highlight(new ReferenceTarget(TestParts.Chip.Id, 14));
        Frames(2);

        Assert.Equal(new PinTag(ChipPin(14), "P14"), Assert.Single(Effects.Highlights.Labels));
    }

    // ---- The hand. ----

    private static readonly PaintPoint ChipMiddle = new(300, -150);

    private InventoryItemViewModel? InHand => Workbench.Inventory.InHand;

    private PreviewLayer PreviewLayer => Find<PreviewLayer>(_window, "Preview");

    private void MoveTo(Point at)
    {
        _window.MouseMove(at);
        Dispatcher.UIThread.RunJobs();
    }

    private void Press(Key key, PhysicalKey physical)
    {
        _window.KeyPress(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    private void RightClick(Point at)
    {
        _window.MouseDown(at, MouseButton.Right);
        _window.MouseUp(at, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
    }

    private void ShiftRightClick(Point at)
    {
        _window.MouseDown(at, MouseButton.Right, RawInputModifiers.Shift);
        _window.MouseUp(at, MouseButton.Right, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void A_click_in_the_inventory_takes_a_part_whose_preview_shows_only_over_the_workbench_then_a_click_places_it()
    {
        PlaceBoard();
        var line = Centre(_window, InventoryLine(TestParts.Chip.Id));

        Click(_window, line);
        MoveTo(line + new Point(3, 3));
        Assert.Equal(TestParts.Chip.Id, InHand?.PartId);
        Assert.Null(PreviewLayer.Preview);

        MoveTo(OnScreen(Hole("f30") + ChipMiddle));
        Assert.Equal(Hole("f30"), PreviewLayer.Preview?.Origin);

        MoveTo(line);
        Assert.Null(PreviewLayer.Preview);

        Click(_window, OnScreen(Hole("f30") + ChipMiddle));
        Assert.Equal(new PlantedPin(1, BoardId, "f30"), Assert.IsType<PlacePart>(_channels.Sent[^1]).PlantedPins![0]);
        Assert.Null(InHand);
        Assert.Null(PreviewLayer.Preview);
    }

    [AvaloniaFact]
    public void A_part_dragged_from_the_inventory_is_previewed_over_the_workbench_and_dropped_on_a_drawer_goes_back()
    {
        PlaceBoard();
        var line = Centre(_window, InventoryLine(TestParts.Chip.Id));
        var sent = _channels.Sent.Count;

        _window.MouseDown(line, MouseButton.Left);
        _window.MouseMove(line + new Point(0, 60), RawInputModifiers.LeftMouseButton);
        Assert.Null(PreviewLayer.Preview);
        Assert.False(Find<Border>(_window, "DragGhost").IsVisible);
        _window.MouseMove(OnScreen(Hole("f30") + ChipMiddle), RawInputModifiers.LeftMouseButton);
        Assert.Equal(Hole("f30"), PreviewLayer.Preview?.Origin);
        var outside = line + new Point(0, 250);
        _window.MouseMove(outside, RawInputModifiers.LeftMouseButton);
        Assert.Null(PreviewLayer.Preview);
        _window.MouseUp(outside, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(InHand);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [AvaloniaFact]
    public void Escape_or_a_right_click_empties_the_hand_and_removes_nothing()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        var sent = _channels.Sent.Count;
        var line = InventoryLine(TestParts.Inverter.Id);

        Click(_window, line);
        Press(Key.Escape, PhysicalKey.Escape);
        Assert.Null(InHand);

        Click(_window, line);
        MoveTo(OnScreen(Hole("f10") + ChipMiddle));
        RightClick(OnScreen(Hole("f10") + ChipMiddle));
        Assert.Null(InHand);
        Assert.Null(PreviewLayer.Preview);

        Click(_window, line);
        RightClick(Centre(_window, line));
        Assert.Null(InHand);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [AvaloniaFact]
    public void A_right_click_during_a_drag_from_the_inventory_cancels_it()
    {
        PlaceBoard();
        var sent = _channels.Sent.Count;
        var at = OnScreen(Hole("f30") + ChipMiddle);

        _window.MouseDown(Centre(_window, InventoryLine(TestParts.Chip.Id)), MouseButton.Left);
        _window.MouseMove(at, RawInputModifiers.LeftMouseButton);
        _window.MouseDown(at, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        _window.MouseUp(at, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        _window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(InHand);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    private WorkbenchView WorkbenchControl => Find<WorkbenchView>(_window, "Workbench");

    [AvaloniaFact]
    public void A_right_click_alone_on_a_part_opens_its_menu_and_removes_nothing()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        var sent = _channels.Sent.Count;

        RightClick(OnScreen(Hole("f10") + ChipMiddle));

        Assert.True(WorkbenchControl.PartMenu?.IsOpen);
        Assert.Equal(2, Workbench.Layout.Parts.Count);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [AvaloniaFact]
    public void Shift_and_a_right_click_on_a_part_remove_it_and_open_no_menu()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        var chip = Workbench.Layout.Parts[1].Part.Part.Id;

        ShiftRightClick(OnScreen(Hole("f10") + ChipMiddle));

        Assert.Equal(new RemovePart(Workbench.LastCommandId, chip), _channels.Sent[^1]);
        Assert.NotEqual(true, WorkbenchControl.PartMenu?.IsOpen);
    }

    [AvaloniaFact]
    public void A_right_click_alone_on_a_wire_removes_nothing_and_Shift_and_a_right_click_on_a_wire_remove_it()
    {
        PlaceBoard();
        Workbench.ConnectHoles(Hole("a40"), Hole("a50"));
        Settle();
        var onWire = OnScreen(Workbench.Layout.Wires[0].Curve.Samples[8].At);
        var sent = _channels.Sent.Count;

        RightClick(onWire);
        Settle();
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Single(Workbench.Layout.Wires);

        ShiftRightClick(onWire);
        Settle();
        Assert.IsType<RemoveWire>(_channels.Sent[^1]);
        Assert.Empty(Workbench.Layout.Wires);
    }

    [AvaloniaFact]
    public void A_right_click_alone_on_a_cable_removes_nothing_and_Shift_and_a_right_click_on_a_cable_remove_it()
    {
        PlaceBoard();
        Click(_window, InventoryLine(TestParts.Cable.Id));
        Click(_window, OnScreen(Hole("a5")));
        Click(_window, OnScreen(Hole("a23")));
        Settle();
        var cable = Assert.Single(Workbench.Layout.Wires);
        Assert.Equal(TestParts.Cable.Id, cable.Wire.Wire.PartId);
        var onCable = OnScreen(cable.Curve.Samples[cable.Curve.Samples.Count / 2].At);
        var sent = _channels.Sent.Count;

        RightClick(onCable);
        Settle();
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Single(Workbench.Layout.Wires);

        ShiftRightClick(onCable);
        Settle();
        Assert.IsType<RemoveWire>(_channels.Sent[^1]);
        Assert.Empty(Workbench.Layout.Wires);
    }

    [AvaloniaTheory]
    [InlineData(RawInputModifiers.None)]
    [InlineData(RawInputModifiers.Shift)]
    public void A_right_click_during_a_bend_cancels_it_and_opens_no_menu(RawInputModifiers shift)
    {
        PlaceBoard();
        Drag(_window, OnScreen(Hole("a5")), OnScreen(Hole("a20")));
        Settle();
        var onCurve = OnScreen(Workbench.Layout.Wires.Single().Curve.Samples[8].At);
        Click(_window, onCurve);
        var sent = _channels.Sent.Count;
        var to = OnScreen(new PaintPoint(1250, 1250));

        _window.MouseDown(onCurve, MouseButton.Left);
        _window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        Assert.True(Workbench.IsBending);
        _window.MouseDown(to, MouseButton.Right, RawInputModifiers.LeftMouseButton | shift);
        _window.MouseUp(to, MouseButton.Right, RawInputModifiers.LeftMouseButton | shift);
        _window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.False(Workbench.IsBending);
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Empty(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends);
        Assert.NotEqual(true, WorkbenchControl.PartMenu?.IsOpen);
    }

    [AvaloniaFact]
    public void With_a_part_in_hand_Shift_and_a_right_click_remove_nothing_open_no_menu_and_empty_the_hand()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        var sent = _channels.Sent.Count;
        Click(_window, InventoryLine(TestParts.Inverter.Id));
        Assert.NotNull(InHand);
        MoveTo(OnScreen(Hole("f10") + ChipMiddle));

        ShiftRightClick(OnScreen(Hole("f10") + ChipMiddle));

        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Equal(2, Workbench.Layout.Parts.Count);
        Assert.NotEqual(true, WorkbenchControl.PartMenu?.IsOpen);
        Assert.Null(InHand);
    }

    [AvaloniaTheory]
    [InlineData(RawInputModifiers.None)]
    [InlineData(RawInputModifiers.Shift)]
    public void A_right_click_during_a_move_cancels_it_and_opens_no_menu(RawInputModifiers shift)
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        var sent = _channels.Sent.Count;
        var from = OnScreen(Hole("f10") + ChipMiddle);
        var to = OnScreen(Hole("f30") + ChipMiddle);

        _window.MouseDown(from, MouseButton.Left);
        _window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        Assert.True(Workbench.IsMoving);
        _window.MouseDown(to, MouseButton.Right, RawInputModifiers.LeftMouseButton | shift);
        _window.MouseUp(to, MouseButton.Right, RawInputModifiers.LeftMouseButton | shift);
        _window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.False(Workbench.IsMoving);
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Equal(2, Workbench.Layout.Parts.Count);
        Assert.NotEqual(true, WorkbenchControl.PartMenu?.IsOpen);
    }

    [AvaloniaFact]
    public void A_second_click_on_the_same_line_puts_the_part_back()
    {
        var line = InventoryLine(TestParts.Chip.Id);

        Click(_window, line);
        Click(_window, line);

        Assert.Null(InHand);
    }

    [AvaloniaFact]
    public void Shift_keeps_another_copy_in_hand_and_a_click_on_a_taken_place_keeps_the_part_there()
    {
        PlaceBoard();
        Click(_window, InventoryLine(TestParts.Chip.Id));
        var at = OnScreen(Hole("f30") + ChipMiddle);

        _window.MouseDown(at, MouseButton.Left, RawInputModifiers.Shift);
        _window.MouseUp(at, MouseButton.Left, RawInputModifiers.Shift);
        Settle();
        Assert.Equal(TestParts.Chip.Id, InHand?.PartId);
        Assert.True(PreviewLayer.Preview!.IsBlocked);

        Click(_window, at);
        Frames(3);
        Assert.Equal(TestParts.Chip.Id, InHand?.PartId);
        Assert.Equal("Hole f30 is already taken.", _career.Refusal.Text?.Text);
    }

    [AvaloniaFact]
    public void A_resistor_in_hand_goes_in_with_two_clicks_or_one_drag_from_hole_to_hole()
    {
        PlaceBoard();

        Click(_window, InventoryLine(TestParts.Resistor.Id));
        // A click whose pointer slips a little, still on the same hole, is a click.
        Drag(_window, OnScreen(Hole("c30") + new PaintPoint(-30, 0)), OnScreen(Hole("c30") + new PaintPoint(30, 0)));
        Frames(3);
        Assert.True(Workbench.IsFirstEndPlanted);
        Assert.Null(_career.Refusal.Text);
        Click(_window, OnScreen(Hole("c34")));
        Assert.Equal(
            [new PlantedPin(1, BoardId, "c30"), new PlantedPin(2, BoardId, "c34")],
            Assert.IsType<PlacePart>(_channels.Sent[^1]).PlantedPins);

        Click(_window, InventoryLine(TestParts.Resistor.Id));
        Drag(_window, OnScreen(Hole("c40")), OnScreen(Hole("c44")));
        Assert.Equal(
            [new PlantedPin(1, BoardId, "c40"), new PlantedPin(2, BoardId, "c44")],
            Assert.IsType<PlacePart>(_channels.Sent[^1]).PlantedPins);
        Assert.Null(InHand);
    }

    [AvaloniaFact]
    public void The_placement_preview_free_and_blocked_for_the_author_to_review()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f8");
        _career.Drawers.Right.IsOpen = false;
        Render();
        Click(_window, InventoryLine(TestParts.Inverter.Id));
        MoveTo(OnScreen(Hole("f20") + ChipMiddle));
        Frames(2);
        Screenshots.Save(_window, "placement-preview-free.png");

        MoveTo(OnScreen(Hole("f11") + ChipMiddle));
        Frames(2);
        Assert.True(PreviewLayer.Preview!.IsBlocked);
        Screenshots.Save(_window, "placement-preview-blocked.png");

        Click(_window, InventoryLine(TestParts.Resistor.Id));
        Click(_window, OnScreen(Hole("c30")));
        MoveTo(OnScreen(Hole("c36")));
        Frames(2);
        Screenshots.Save(_window, "placement-preview-resistor.png");
    }

    [AvaloniaFact]
    public void A_drag_from_one_hole_to_another_sends_AddWire()
    {
        PlaceBoard();

        Drag(_window, OnScreen(Hole("a5")), OnScreen(Hole("tp3") + new PaintPoint(15, 10)));

        var wire = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(CircuitPoint.AtHole(BoardId, "a5"), wire.From);
        Assert.Equal(CircuitPoint.AtHole(BoardId, "tp3"), wire.To);
        Assert.Equal(TestParts.Wire.Id, wire.PartId);
    }

    [AvaloniaFact]
    public void A_part_placed_and_wired_dragged_by_its_body_moves_and_its_wire_follows()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        Workbench.DropPart(TestParts.Module.Id, new PaintPoint(1000, 4000));
        Settle();
        var module = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Module.Id);
        Drag(_window, OnScreen(module.Pins[0]), OnScreen(Hole("a5")));
        Settle();
        Assert.Single(Workbench.Layout.Wires);

        Drag(_window, OnScreen(module.Bounds.Centre), OnScreen(module.Bounds.Centre + new PaintPoint(1000, 500)));
        Until(() => PreviewLayer.Preview is null);
        Settle();

        var move = Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Equal(module.Part.Part.Id, move.PlacedId);
        var moved = Workbench.Layout.Part(module.Part.Part.Id)!;
        Assert.Equal(module.Pins[0] + new PaintPoint(1000, 500), moved.Pins[0]);
        Assert.Equal(moved.Pins[0], Workbench.Layout.Wires[0].Path[0]);
        Assert.Equal(Hole("a5"), Workbench.Layout.Wires[0].Path[^1]);

        // A chip on the breadboard, grabbed by its body, goes to other holes.
        Drag(_window, OnScreen(Hole("f10") + ChipMiddle), OnScreen(Hole("f20") + ChipMiddle + new PaintPoint(20, 10)));
        Settle();

        var chip = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Chip.Id);
        Assert.Equal(Hole("f20"), chip.Pins[0]);
    }

    [AvaloniaFact]
    public void R_turns_the_part_taken_from_the_inventory_and_the_part_placed_once_selected()
    {
        PlaceBoard();
        var at = OnScreen(Hole("f30") + ChipMiddle);
        Click(_window, InventoryLine(TestParts.Chip.Id));
        MoveTo(at);

        Press(Key.R, PhysicalKey.R);
        Press(Key.R, PhysicalKey.R);
        Assert.Equal(Orientation.Half, PreviewLayer.Preview?.Orientation);
        Click(_window, at);
        Settle();

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(Orientation.Half, place.Orientation);
        var chip = Workbench.Layout.Part(place.PlacedId)!;
        Assert.Equal(Orientation.Half, chip.Orientation);
        Assert.Equal(Hole("e36"), chip.Pins[0]);

        // Selected, it turns to the next orientation it fits in: across the groove, back to none in the same holes.
        Click(_window, OnScreen(chip.Bounds.Centre));
        Assert.Equal(chip.Part.Part.Id, Workbench.Selected?.PlacedId);
        Press(Key.R, PhysicalKey.R);
        Settle();

        var move = Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Equal(Orientation.None, move.Orientation);
        Assert.Equal(Hole("f30"), Workbench.Layout.Part(place.PlacedId)!.Pins[0]);
    }

    [AvaloniaFact]
    public void A_DIP_and_a_module_at_their_four_orientations_for_the_author_to_review()
    {
        PlaceBoard();
        Workbench.DropPart(TestParts.Chip.Id, Hole("f8") + ChipMiddle);
        Workbench.DropPart(TestParts.Counter.Id, Hole("f30") + new PaintPoint(350, -150), Orientation.Half);
        Workbench.DropPart(TestParts.Inverter.Id, new PaintPoint(1200, 3100), Orientation.Quarter);
        Workbench.DropPart(TestParts.Inverter.Id, new PaintPoint(2200, 3100), Orientation.ThreeQuarters);
        for (var turn = 0; turn < 4; turn++)
            Workbench.DropPart(TestParts.Module.Id, new PaintPoint(3200 + 900 * turn, 3100), Orientations.All[turn]);
        Settle();
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Frames(3);

        Assert.Equal(9, Workbench.Layout.Parts.Count);
        Assert.Equal(4, Workbench.Layout.Parts.Count(part => part.Part.Part.PartId == TestParts.Module.Id));
        Screenshots.Save(_window, "turned-parts.png");
    }

    [AvaloniaFact]
    public void A_wire_drawn_selected_bent_and_its_bend_taken_off_with_the_mouse()
    {
        PlaceBoard();
        Drag(_window, OnScreen(Hole("a5")), OnScreen(Hole("a20")));
        Settle();
        var wire = Assert.Single(Workbench.Layout.Wires);
        var onCurve = wire.Curve.Samples[8].At;

        // Not selected, a drag from under it draws another wire, as before.
        Click(_window, OnScreen(onCurve));
        Assert.Equal(new WorkbenchItem(wire.Wire.Wire.Id, IsWire: true), Workbench.Selected);

        // Bent over the breadboard's holes: the wire selected comes first.
        Drag(_window, OnScreen(onCurve), OnScreen(new PaintPoint(1250, 1250)));
        Settle();

        var bend = Assert.IsType<BendWire>(_channels.Sent[^1]);
        Assert.Equal(wire.Wire.Wire.Id, bend.PlacedId);
        var bent = Assert.Single(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends);
        Assert.InRange(bent.XMils, 1240, 1260);
        Assert.InRange(bent.YMils, 1240, 1260);
        Assert.Single(Workbench.SelectedBends);
        Frames(2);
        Screenshots.Save(_window, "bent-wire-selected.png");

        // A right click alone leaves the Bend where it is; with Shift it takes it off and keeps the wire.
        var sentBeforeRightClick = _channels.Sent.Count;
        RightClick(OnScreen(new PaintPoint(bent.XMils, bent.YMils)));
        Settle();
        Assert.Equal(sentBeforeRightClick, _channels.Sent.Count);
        Assert.Single(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends);

        ShiftRightClick(OnScreen(new PaintPoint(bent.XMils, bent.YMils)));
        Settle();

        Assert.Empty(Assert.IsType<BendWire>(_channels.Sent[^1]).Bends);
        Assert.Empty(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends);
    }

    private void DoubleClick(Point at)
    {
        // Headless frames are slower than the platform's double-click time.
        Find<WorkbenchView>(_window, "Workbench").DoubleClickTime = TimeSpan.FromSeconds(30);
        for (var i = 0; i < 2; i++)
        {
            _window.MouseDown(at, MouseButton.Left);
            _window.MouseUp(at, MouseButton.Left);
        }

        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void A_double_click_on_the_wire_selected_adds_a_Corner_that_is_dragged_toggled_to_a_Bend_and_taken_off()
    {
        PlaceBoard();
        Drag(_window, OnScreen(Hole("a5")), OnScreen(Hole("a20")));
        Settle();
        var wire = Assert.Single(Workbench.Layout.Wires);
        var onCurve = wire.Curve.Samples[8].At;

        // A double click on the wire: the first press selects it, the second adds a Corner; one BendWire only.
        var sentBefore = _channels.Sent.Count;
        DoubleClick(OnScreen(onCurve));
        Settle();
        var corner = Assert.Single(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends);
        Assert.True(corner.Corner);
        Assert.Equal(new BendHandle(new PaintPoint(corner.XMils, corner.YMils), true), Assert.Single(Workbench.SelectedBends));
        Assert.Single(_channels.Sent.Skip(sentBefore).OfType<BendWire>());

        // Dragged, the Corner moves and stays a Corner.
        Drag(_window, OnScreen(new PaintPoint(corner.XMils, corner.YMils)), OnScreen(new PaintPoint(1250, 1250)));
        Settle();
        var moved = Assert.Single(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends);
        Assert.True(moved.Corner);
        Assert.InRange(moved.XMils, 1240, 1260);
        Assert.InRange(moved.YMils, 1240, 1260);
        Frames(2);
        Screenshots.Save(_window, "corner-wire-selected.png");

        // A double click on it turns it into a soft Bend, and back.
        var at = OnScreen(new PaintPoint(moved.XMils, moved.YMils));
        DoubleClick(at);
        Settle();
        Assert.False(Assert.Single(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends).Corner);
        Assert.False(Assert.Single(Workbench.SelectedBends).Corner);
        DoubleClick(at);
        Settle();
        Assert.True(Assert.Single(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends).Corner);

        // Shift and a right click take it off.
        ShiftRightClick(at);
        Settle();
        Assert.Empty(Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends);
        Assert.Single(Workbench.Layout.Wires);
    }

    /// <summary>Adds a Corner on the middle of the selected wire by a double click, then drags it to <paramref name="to"/>.</summary>
    private void CornerAt(PaintPoint to)
    {
        var wire = Workbench.Layout.Wires.Single();
        // The point of the wire farthest from the Corners it has, for the double click not to land on one, and off its
        // plugs, where a press takes that end.
        PaintPoint[] plugs = [.. wire.FromPlugs!, .. wire.ToPlugs!];
        var middle = wire.Curve.Samples.Select(sample => sample.At)
            .Where(at => plugs.All(plug => Math.Abs(plug.X - at.X) + Math.Abs(plug.Y - at.Y) > 2 * WorkbenchLayout.ReachMils))
            .MaxBy(at => Workbench.SelectedBends.Select(bend => Math.Abs(bend.At.X - at.X) + Math.Abs(bend.At.Y - at.Y)).DefaultIfEmpty(1e9).Min())!;
        DoubleClick(OnScreen(middle));
        Settle();
        Drag(_window, OnScreen(middle), OnScreen(to));
        Settle();
    }

    [AvaloniaFact]
    public void A_wire_with_Corners_is_drawn_straight_between_sharp_angles_with_square_handles_for_the_author_to_review()
    {
        PlaceBoard();
        Drag(_window, OnScreen(Hole("a5")), OnScreen(Hole("a30")));
        Settle();
        Click(_window, OnScreen(Workbench.Layout.Wires.Single().Curve.Samples[8].At));
        CornerAt(new PaintPoint(1200, 1300));
        CornerAt(new PaintPoint(2400, 1300));

        Assert.Equal(2, Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends.Count);
        Assert.All(Workbench.SelectedBends, bend => Assert.True(bend.Corner));
        Frames(2);
        Screenshots.Save(_window, "issue-268-corner-wire.png");
    }

    [AvaloniaFact]
    public void A_cable_with_Corners_is_drawn_straight_between_sharp_angles_with_square_handles_for_the_author_to_review()
    {
        PlaceBoard();
        Click(_window, InventoryLine(TestParts.Cable.Id));
        Click(_window, OnScreen(Hole("a5")));
        Click(_window, OnScreen(Hole("a30")));
        Settle();
        Click(_window, OnScreen(Workbench.Layout.Wires.Single().Curve.Samples[Workbench.Layout.Wires.Single().Curve.Samples.Count / 2].At));
        Assert.True(Workbench.Selected?.IsWire);
        CornerAt(new PaintPoint(1200, 1300));
        CornerAt(new PaintPoint(2400, 1300));

        Assert.Equal(2, Assert.Single(Workbench.Layout.Wires).Wire.Wire.Bends.Count);
        Assert.All(Workbench.SelectedBends, bend => Assert.True(bend.Corner));
        Frames(2);
        Screenshots.Save(_window, "issue-268-corner-cable.png");
    }

    [AvaloniaFact]
    public void A_placed_cables_end_dragged_by_a_plug_and_turned_with_R_is_moved_and_a_click_on_a_plug_selects_it()
    {
        PlaceBoard();
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Cable.Id));
        Workbench.PlaceInHand(Hole("a5"));
        Workbench.PlaceInHand(Hole("a20"));
        Settle();
        var id = Assert.Single(Workbench.Layout.Wires).Wire.Wire.Id;

        // A plug off the curve, which starts at plug 1.
        Click(_window, OnScreen(Hole("a7")));
        Assert.Equal(new WorkbenchItem(id, IsWire: true), Workbench.Selected);
        Assert.IsType<AddWire>(_channels.Sent[^1]);

        _window.MouseDown(OnScreen(Hole("a6")), MouseButton.Left);
        _window.MouseMove(OnScreen(Hole("b30")), RawInputModifiers.LeftMouseButton);
        Press(Key.R, PhysicalKey.R);
        Frames(2);
        Assert.Equal(id, Workbench.Preview!.PlacedId);
        Screenshots.Save(_window, "cable-end-moved.png");
        _window.MouseUp(OnScreen(Hole("b30")), MouseButton.Left);
        Settle();

        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal((id, WireEndSide.From, Orientation.Quarter), (move.PlacedId, move.Side, move.End.Orientation));
        Assert.Equal(Hole("a30"), Assert.Single(Workbench.Layout.Wires).FromPlugs![0]);
        Assert.Null(Workbench.Preview);

        // Escape during the drag: the cable stays, and nothing is sent.
        var sent = _channels.Sent.Count;
        _window.MouseDown(OnScreen(Hole("a22")), MouseButton.Left);
        _window.MouseMove(OnScreen(Hole("a42")), RawInputModifiers.LeftMouseButton);
        Press(Key.Escape, PhysicalKey.Escape);
        _window.MouseUp(OnScreen(Hole("a42")), MouseButton.Left);
        Frames(2);
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Null(Workbench.Preview);
    }

    [AvaloniaFact]
    public void A_placed_wires_end_dragged_in_a_hole_or_from_a_pin_of_the_wire_selected_is_moved()
    {
        PlaceBoard();
        Workbench.DropPart(TestParts.Module.Id, new PaintPoint(300, 3000));
        Settle();
        var pin = Workbench.Layout.Parts[^1].Pins[0];
        Drag(_window, OnScreen(Hole("a5")), OnScreen(Hole("a20")));
        Settle();
        var id = Assert.Single(Workbench.Layout.Wires).Wire.Wire.Id;

        // In a hole, the wire not selected; Escape and a right click leave it.
        var sent = _channels.Sent.Count;
        foreach (var escape in new[] { true, false })
        {
            _window.MouseDown(OnScreen(Hole("a5")), MouseButton.Left);
            _window.MouseMove(OnScreen(Hole("c10")), RawInputModifiers.LeftMouseButton);
            Frames(2);
            Assert.Equal(id, Workbench.Preview!.PlacedId);
            if (escape)
                Press(Key.Escape, PhysicalKey.Escape);
            else
                _window.MouseDown(OnScreen(Hole("c10")), MouseButton.Right);
            _window.MouseUp(OnScreen(Hole("c10")), MouseButton.Left);
            _window.MouseUp(OnScreen(Hole("c10")), MouseButton.Right);
            Frames(2);
            Assert.Null(Workbench.Preview);
        }
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Single(Workbench.Layout.Wires);

        // A click selects; a double click on the end adds no Corner.
        DoubleClick(OnScreen(Hole("a5")));
        Assert.Equal(new WorkbenchItem(id, IsWire: true), Workbench.Selected);
        Assert.Equal(sent, _channels.Sent.Count);

        // A Bend next to the end of the wire selected: the end wins, and the Bend stays. Onto a pin.
        Drag(_window, OnScreen(Workbench.Layout.Wires[0].Curve.Samples[8].At), OnScreen(Hole("a20") + new PaintPoint(-20, 30)));
        Settle();
        var bend = Assert.Single(Workbench.Layout.Wires[0].Wire.Wire.Bends);
        Drag(_window, OnScreen(Hole("a20")), OnScreen(pin));
        Settle();
        var move = Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Equal((id, WireEndSide.To), (move.PlacedId, move.Side));
        Assert.Equal(bend, Assert.Single(Workbench.Layout.Wires[0].Wire.Wire.Bends));

        // From the pin of the wire selected, it moves.
        Drag(_window, OnScreen(pin), OnScreen(Hole("a30")));
        Settle();
        Assert.IsType<MoveWireEnd>(_channels.Sent[^1]);
        Assert.Single(Workbench.Layout.Wires);

        // Back on the pin, the wire not selected: a drag from it draws another wire.
        Drag(_window, OnScreen(Hole("a30")), OnScreen(pin));
        Settle();
        Press(Key.Escape, PhysicalKey.Escape);
        Assert.Null(Workbench.Selected);
        Drag(_window, OnScreen(pin), OnScreen(Hole("a40")));
        Settle();
        Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(2, Workbench.Layout.Wires.Count);
    }

    [AvaloniaFact]
    public void A_breadboard_with_a_DIP_a_bus_of_parallel_wires_and_a_bent_wire_for_the_author_to_review()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        // A bus: five wires of the same length, one per row, parallel.
        foreach (var row in "abcde")
            Workbench.ConnectHoles(Hole($"{row}{20 + "abcde".IndexOf(row)}"), Hole($"{row}{40 + "abcde".IndexOf(row)}"));
        Settle();
        Workbench.ConnectHoles(Hole("j12"), Hole("j40"));
        Settle();
        var last = Workbench.Layout.Wires[^1];
        Workbench.Select(last.Curve.Samples[8].At);
        Assert.True(Workbench.GrabWire(last.Curve.Samples[8].At));
        Workbench.DragBendTo(Hole("j25") + new PaintPoint(0, 600));
        Workbench.DropBend();
        Settle();
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Frames(3);

        Assert.Single(Workbench.Layout.Wires[^1].Wire.Wire.Bends);
        Screenshots.Save(_window, "wires.png");
    }

    [AvaloniaFact]
    public void A_click_on_a_part_then_Delete_sends_RemovePart_and_Shift_and_a_right_click_on_a_wire_RemoveWire()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        Workbench.ConnectHoles(Hole("a40"), Hole("a50"));
        Settle();
        var chip = Workbench.Layout.Parts[1].Part.Part.Id;
        var wire = Workbench.Layout.Wires[0].Wire.Wire.Id;

        Click(_window, OnScreen(Hole("f10") + new PaintPoint(300, -150)));
        _window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new RemovePart(Workbench.LastCommandId, chip), _channels.Sent[^1]);

        // On the wire as it is drawn, sagging a little below the straight line from a40 to a50.
        var onWire = OnScreen(Workbench.Layout.Wires[0].Curve.Samples[8].At);
        var sentBefore = _channels.Sent.Count;
        RightClick(onWire);
        Assert.Equal(sentBefore, _channels.Sent.Count);

        ShiftRightClick(onWire);

        Assert.Equal(new RemoveWire(Workbench.LastCommandId, wire), _channels.Sent[^1]);
    }

    [AvaloniaFact]
    public void The_build_layer_is_not_drawn_again_while_the_topology_s_version_does_not_change()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f10");
        var drawn = BuildLayer.RenderCount;
        var effects = Find<EffectsLayer>(_window, "Effects").RenderCount;
        var state = Find<ElectricalStateLayer>(_window, "ElectricalState").RenderCount;

        Frames(20);
        Click(_window, Find<Button>(_window, "ZoomInButton"));
        _window.MouseWheel(OnScreen(Hole("a1")), new Vector(0, -1));
        Frames(5);

        Assert.Equal(drawn, BuildLayer.RenderCount);
        Assert.True(Find<EffectsLayer>(_window, "Effects").RenderCount >= effects + 20, "The effects layer is drawn at each frame.");
        Assert.True(Find<ElectricalStateLayer>(_window, "ElectricalState").RenderCount >= state + 20, "The electrical state is drawn at each snapshot.");

        Workbench.ConnectHoles(Hole("a40"), Hole("a50"));
        Settle();

        Assert.Equal(drawn + 1, BuildLayer.RenderCount);
    }

    [AvaloniaFact]
    public void The_middle_button_or_space_and_drag_pans_the_view_without_drawing_the_build_again()
    {
        PlaceBoard();
        var drawn = BuildLayer.RenderCount;
        var hole = OnScreen(Hole("a10"));

        _window.MouseDown(hole, MouseButton.Middle);
        _window.MouseMove(hole + new Point(40, 30), RawInputModifiers.MiddleMouseButton);
        _window.MouseUp(hole + new Point(40, 30), MouseButton.Middle);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(hole + new Point(40, 30), OnScreen(Hole("a10")));

        Click(_window, OnScreen(Hole("a10")) + new Point(0, 20));
        _window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        Drag(_window, hole + new Point(40, 30), hole);
        _window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        Frames(3);

        Assert.Equal(hole, OnScreen(Hole("a10")));
        Assert.Empty(_channels.Sent.OfType<AddWire>());
        Assert.Equal(drawn, BuildLayer.RenderCount);
    }

    [AvaloniaFact]
    public void A_part_s_drawing_that_throws_leaves_its_package_drawn_and_goes_to_the_view_s_log()
    {
        PlaceBoard();
        PlaceChip(TestParts.Throwing.Id, "f20");
        Frames(3);

        var failure = Assert.IsType<PartDrawingFailed>(Assert.Single(Workbench.Log.Entries));
        Assert.Equal(TestParts.Throwing.Id, failure.PartId);

        var body = OnScreen(Hole("f20") + new PaintPoint(150, -150));
        var pixel = Pixel(_window.CaptureRenderedFrame()!, body);
        Assert.True(pixel is { R: < 0x60, G: < 0x60, B: < 0x60 }, $"The chip's body is drawn dark, not covered in red: {pixel}.");
    }

    [AvaloniaFact]
    public void A_refused_command_is_shown_briefly_in_the_middle()
    {
        PlaceBoard();
        Workbench.ConnectHoles(Hole("a5"), Hole("a9"));
        Workbench.ConnectHoles(Hole("a5"), Hole("a12"));
        Frames(5);

        var refusal = Find<Border>(_window, "Refusal");
        Assert.True(refusal.IsVisible);
        Assert.Equal("Hole a5 is already taken.", _career.Refusal.Text?.Text);
        var workbench = Find<WorkbenchView>(_window, "Workbench");
        Assert.InRange(Centre(_window, refusal).Y - Centre(_window, workbench).Y, -1, 1);
    }

    [AvaloniaFact]
    public void A_breadboard_with_chips_a_resistor_and_wires_for_the_author_to_review()
    {
        PlaceBoard();
        PlaceChip(TestParts.Chip.Id, "f8");
        PlaceChip(TestParts.Inverter.Id, "f20");
        Workbench.DropPart(TestParts.Counter.Id, Hole("f32") + new PaintPoint(350, -150));
        Settle();
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Resistor.Id));
        Workbench.PlaceInHand(Hole("c48"));
        Workbench.PlaceInHand(Hole("c53"));
        foreach (var (from, to) in (ReadOnlySpan<(string, string)>)
            [("tp2", "a14"), ("tn2", "a8"), ("j14", "bn13"), ("j20", "bp20"), ("b9", "b21"), ("c10", "j24"), ("a26", "a48"),
             ("d53", "e60"), ("i8", "g34"), ("h39", "bp35")])
        {
            Workbench.ConnectHoles(Hole(from), Hole(to));
        }
        Settle();
        Assert.Null(_career.Refusal.Text);

        _career.Drawers.Right.IsOpen = false;
        Render();
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Workbench.Select(Hole("f20") + new PaintPoint(300, -150));
        _window.MouseMove(OnScreen(Hole("g45")));
        Render();
        Frames(2);
        Screenshots.Save(_window, "workbench-breadboard.png");
    }

    private static (byte R, byte G, byte B) Pixel(WriteableBitmap frame, Point at)
    {
        using var buffer = frame.Lock();
        var offset = (int)at.Y * buffer.RowBytes + (int)at.X * 4;
        var (first, second, third) = (Marshal.ReadByte(buffer.Address, offset), Marshal.ReadByte(buffer.Address, offset + 1), Marshal.ReadByte(buffer.Address, offset + 2));
        return buffer.Format == Avalonia.Platform.PixelFormat.Bgra8888 ? (third, second, first) : (first, second, third);
    }

    // ---- Cables. ----

    [AvaloniaFact]
    public void A_cable_traced_with_the_mouse_and_R_sends_each_end_with_its_own_orientation_and_is_drawn_as_a_ribbon()
    {
        PlaceBoard();
        Click(_window, InventoryLine(TestParts.Cable.Id));

        // The first end goes down from a5 after a turn; the second goes left from a23 after two.
        MoveTo(OnScreen(Hole("a5")));
        Press(Key.R, PhysicalKey.R);
        Assert.Equal([Hole("a5"), Hole("b5"), Hole("c5"), Hole("d5")], PreviewLayer.Preview?.FirstPlugs);
        Click(_window, OnScreen(Hole("a5")));
        MoveTo(OnScreen(Hole("a23")));
        Press(Key.R, PhysicalKey.R);
        Assert.Equal([Hole("a23"), Hole("a22"), Hole("a21"), Hole("a20")], PreviewLayer.Preview?.LastPlugs);
        Click(_window, OnScreen(Hole("a23")));
        Settle();

        var add = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(TestParts.Cable.Id, add.PartId);
        Assert.Equal(Orientation.Quarter, add.From.Orientation);
        Assert.Equal(Orientation.Half, add.To.Orientation);
        Assert.Equal(["a5", "b5", "c5", "d5"], add.From.Plugs.Select(plug => plug.Hole));
        Assert.Equal(["a23", "a22", "a21", "a20"], add.To.Plugs.Select(plug => plug.Hole));
        Assert.Null(_career.Refusal.Text);

        // A ribbon, wider than a wire's sheath and grey, with plug housings at its ends.
        Frames(2);
        var middle = Workbench.Layout.Wires.Single().Curve.Samples[Workbench.Layout.Wires.Single().Curve.Samples.Count / 2].At;
        var frame = _window.CaptureRenderedFrame()!;
        var centre = Pixel(frame, OnScreen(middle));
        Assert.True(Math.Abs(centre.R - PackagePainter.RibbonBody.R) < 0x18 && Math.Abs(centre.B - PackagePainter.RibbonBody.B) < 0x18, $"The ribbon is grey: {centre}.");
        var housing = Pixel(frame, OnScreen(Hole("c5") + new PaintPoint(0, 30)));
        Assert.True(housing is { R: < 0x50, G: < 0x50, B: < 0x50 }, $"The plugs' housing is dark: {housing}.");
    }

    [AvaloniaFact]
    public void The_pointer_on_a_cable_plug_names_nothing_and_a_pin_under_a_plug_is_named()
    {
        PlaceBoard();
        Workbench.DropPart(TestParts.Module.Id, new PaintPoint(500, 3500));
        Settle();
        var module = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Module.Id);
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Cable.Id));
        Workbench.PlaceInHand(Hole("a5"));
        Workbench.PlaceInHand(module.Pins[0]);
        Settle();
        Assert.Null(_career.Refusal.Text);

        MoveTo(OnScreen(Hole("a6")));
        Frames(2);
        Assert.Null(Effects.HoveredPin);

        MoveTo(OnScreen(module.Pins[1]));
        Frames(2);
        Assert.NotNull(Effects.HoveredPin);
    }

    [AvaloniaFact]
    public void R_leaves_a_wire_of_one_conductor_as_it_was()
    {
        PlaceBoard();
        Click(_window, InventoryLine(TestParts.Wire.Id));
        MoveTo(OnScreen(Hole("a5")));

        Press(Key.R, PhysicalKey.R);

        Assert.Equal(Orientation.None, Workbench.HandOrientation);
        Assert.Null(PreviewLayer.Preview?.FirstPlugs);
    }

    // ---- Undo and redo. ----

    private void Shortcut(Key key, RawInputModifiers modifiers, PhysicalKey physical)
    {
        _window.KeyPress(key, modifiers, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void The_undo_and_redo_buttons_sit_by_the_workbench_name_greyed_while_their_stack_is_empty()
    {
        var undo = Find<Button>(_window, "UndoButton");
        var redo = Find<Button>(_window, "RedoButton");
        Assert.False(undo.IsEffectivelyEnabled);
        Assert.False(redo.IsEffectivelyEnabled);
        Assert.Equal(Find<TextBlock>(_window, "WorkbenchName").Parent, undo.Parent?.Parent);

        PlaceBoard();
        Assert.True(undo.IsEffectivelyEnabled);
        Assert.Equal(_career.UndoTip.Text, ToolTip.GetTip(undo));

        Click(_window, undo);
        Settle();
        Assert.Null(Workbench.Layout.Part(BoardId));
        Until(() => { Frames(1); return redo.IsEffectivelyEnabled; });
        Click(_window, redo);
        Settle();
        Assert.NotNull(Workbench.Layout.Part(BoardId));
    }

    [AvaloniaFact]
    public void Ctrl_Z_undoes_and_Ctrl_Shift_Z_or_Ctrl_Y_redoes_but_not_while_the_player_types()
    {
        PlaceBoard();
        _channels.Sent.Clear();

        Shortcut(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Shortcut(Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Z);
        Shortcut(Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
        Shortcut(Key.Z, RawInputModifiers.Meta, PhysicalKey.Z);
        Assert.Equal([typeof(Undo), typeof(Redo), typeof(Redo), typeof(Undo)], _channels.Sent.Select(command => command.GetType()));

        _career.Drawers.ShowPanel(CorePanels.Editor);
        _career.Drawers.OpenPanel(CorePanels.Editor);
        Render();
        var box = Find<TextBox>(_window, "FillBox");
        box.Focus();
        Render();
        _channels.Sent.Clear();
        Shortcut(Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Shortcut(Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
        Assert.DoesNotContain(_channels.Sent, command => command is Undo or Redo);
    }
}
