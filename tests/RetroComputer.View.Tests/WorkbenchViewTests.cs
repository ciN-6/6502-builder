using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation;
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
    private readonly FakeChannels _channels = new(TestParts.Registry(), TestParts.Career);
    private readonly Window _window;
    private readonly CareerViewModel _career;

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
    public void A_click_on_a_part_then_Delete_sends_RemovePart_and_a_right_click_on_a_wire_RemoveWire()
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

        var onWire = OnScreen(Hole("a45"));
        _window.MouseDown(onWire, MouseButton.Right);
        _window.MouseUp(onWire, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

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
        Workbench.Inventory.PickCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Resistor.Id));
        Workbench.ConnectHoles(Hole("c48"), Hole("c53"));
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
}
