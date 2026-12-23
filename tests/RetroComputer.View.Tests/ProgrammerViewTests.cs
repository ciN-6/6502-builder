using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.View.Look;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The programmer of <em>A ROM full of instructions</em> in the real window, with the core mod and the real logic thread:
/// a saved career with a breadboard, the 28C256 planted across its groove, the programmer beside it, two more 28C256 in the
/// Inventory and an Editor image full of <c>$EA</c>. Its socket is a section of the Control panel.
/// </summary>
public sealed class ProgrammerViewTests : IDisposable
{
    private const string CareerId = "programmer";
    private const int Rom = 2, Programmer = 3;
    private const string Rom28C256 = "core.at28c256";

    /// <summary>Where the programmer lies, to the right of the breadboard.</summary>
    private static readonly PaintPoint ProgrammerAt = new(6900, 200);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly SteppedLogic _logic;
    private readonly MainWindow _window;
    private readonly CareerViewModel _career;
    private readonly DataFolder _data;

    public ProgrammerViewTests()
    {
        _data = new DataFolder(_folder);
        SaveCareer(_data);
        _logic = new SteppedLogic(_data);
        _window = CurrentApp.CreateMainWindow(_logic, _data);
        _window.Width = 1600;
        _window.Height = 1000;
        _window.Show();
        Click(_window, Find<Button>(_window, "ContinueButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        _career = Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);
        Until(() => _career.Workbench.Layout.Parts.Count == 3);
        // The Control panel open above the workbench and the Inventory beside it, then the workbench fitted between them.
        Click(_window, Tab(Find<DrawerView>(_window, "TopDrawer"), CorePanels.ControlPanel)!);
        Until(() => _career.Drawers.Top.IsOpen);
        Render();
        Until(() => _window.GetVisualDescendants().OfType<ControlSocketView>().Any());
        _career.Drawers.Left.IsOpen = true;
        Render();
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private ControlSocketView SocketView => _window.GetVisualDescendants().OfType<ControlSocketView>().Single();

    private ControlSocketViewModel Socket => _career.ControlPanel.Sections.Single().Socket!;

    private Border SocketBox => Find<Border>(SocketView, "Socket");

    private Border ChipBox => Find<Border>(SocketView, "Chip");

    private Control InventoryLine(string partId) => _window.GetVisualDescendants().OfType<Border>()
        .Single(border => border.Classes.Contains("inventory-item") && border.DataContext is InventoryItemViewModel item && item.PartId == partId);

    /// <summary>Drags the chip of the workbench by its body onto the socket and waits for it to be in.</summary>
    private void DragRomToSocket()
    {
        Drag(_window, OnScreen(Workbench.Layout.Part(Rom)!.Bounds.Centre), Centre(_window, SocketBox));
        Until(() => Socket.HasChip);
        Render();
    }

    private void KeyEscape() => _window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

    /// <summary>Where the chip in the socket would be dropped for pin 1 to be on hole <paramref name="hole"/>, in window coordinates.</summary>
    private Point DropOn(string hole)
    {
        var chip = Workbench.Layout.Part(Rom)!;
        return OnScreen(Hole(hole) + (chip.Bounds.Centre - chip.Origin));
    }


    [AvaloniaFact]
    public void The_programmer_has_a_section_in_the_Control_panel_and_no_tab_of_its_own()
    {
        Assert.DoesNotContain(_career.Drawers.Top.Tabs, tab => tab.Id == "core.face.programmer");
        Assert.Equal(["Programmer"], _career.ControlPanel.Sections.Select(section => section.Title.Text));
        Assert.True(SocketBox.IsVisible);
        Assert.False(ChipBox.IsVisible);
        Assert.Equal("Empty socket", Find<TextBlock>(SocketView, "StatusText").Text);
    }

    [AvaloniaFact]
    public void The_chip_dragged_from_the_breadboard_to_the_socket_is_written_from_the_Editor_and_dragged_back_with_its_bytes()
    {
        Screenshots.Save(_window, "programmer-before.png");
        DragRomToSocket();
        Assert.Equal(Programmer, Workbench.Layout.Part(Rom)!.Part.Part.Socket);
        Assert.True(ChipBox.IsVisible);
        Assert.Equal("28C256 EEPROM, 32 KiB", Find<TextBlock>(SocketView, "StatusText").Text);

        Click(_window, Find<Button>(SocketView, "WriteButton"));
        Render();
        Until(() => !_career.Announcement.IsShown && !_career.Refusal.IsShown, seconds: 10);
        Screenshots.Save(_window, "programmer.png");

        // Dragged from the socket of the panel back to its holes, pin 1 on f10, it goes back into the circuit with its bytes.
        Drag(_window, Centre(_window, ChipBox), DropOn("f10"));
        Until(() => Workbench.Layout.Part(Rom) is { Part.Part.Socket: null } part && part.Pins[0] == Hole("f10"));
        Until(() => !Socket.HasChip);
        Assert.False(ChipBox.IsVisible);
        _window.Close();
        _logic.Dispose();

        // Quitting saved the career: the EEPROM back on the breadboard, holding the Editor's image.
        var saved = _data.LoadCareer(CareerId, CurrentApp.Mods.Parts).MainWorkbench.Build;
        Assert.True(saved.TryGetPart(Rom, out var chip));
        Assert.Null(chip.Socket);
        Assert.All(saved.Content(Rom).ToArray(), value => Assert.Equal(0xEA, value));
    }

    [AvaloniaFact]
    public void The_chip_dragged_onto_the_programmer_on_the_workbench_still_goes_in_its_socket()
    {
        var programmer = Workbench.Layout.Part(Programmer)!;
        Drag(_window, OnScreen(Workbench.Layout.Part(Rom)!.Bounds.Centre), OnScreen(programmer.Bounds.Centre));
        Until(() => Socket.HasChip);

        Assert.Equal(ProgrammerAt + new PaintPoint(Mods.Core.Programmer.Socket.XMils, Mods.Core.Programmer.Socket.YMils), Workbench.Layout.Part(Rom)!.Origin);
    }

    [AvaloniaFact]
    public void Dropped_elsewhere_in_the_panel_or_cancelled_by_Escape_the_chip_stays_where_it_was()
    {
        // From the breadboard, let go on the panel's power frame: nothing happens.
        var power = _window.GetVisualDescendants().OfType<TitledFrame>().First(frame => frame.Title == "Power");
        Drag(_window, OnScreen(Workbench.Layout.Part(Rom)!.Bounds.Centre), Centre(_window, power));
        Settle();
        Assert.False(Socket.HasChip);
        Assert.Null(Workbench.Layout.Part(Rom)!.Part.Part.Socket);
        Assert.False(Workbench.IsMoving);

        // Escape while it is held over the socket: it stays in its holes.
        _window.MouseDown(OnScreen(Workbench.Layout.Part(Rom)!.Bounds.Centre), MouseButton.Left);
        _window.MouseMove(Centre(_window, SocketBox), RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        KeyEscape();
        _window.MouseUp(Centre(_window, SocketBox), MouseButton.Left);
        Settle();
        Assert.False(Socket.HasChip);
        Assert.Null(Workbench.Layout.Part(Rom)!.Part.Part.Socket);

        // In the socket, the same: dropped on the power frame, or cancelled by Escape, it stays in.
        DragRomToSocket();
        Drag(_window, Centre(_window, ChipBox), Centre(_window, power));
        Settle();
        Assert.True(Socket.HasChip);
        _window.MouseDown(Centre(_window, ChipBox), MouseButton.Left);
        _window.MouseMove(DropOn("f10"), RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(Workbench.Preview);
        KeyEscape();
        _window.MouseUp(DropOn("f10"), MouseButton.Left);
        Settle();
        Assert.True(Socket.HasChip);
        Assert.Null(Workbench.Preview);
        Assert.Equal(Programmer, Workbench.Layout.Part(Rom)!.Part.Part.Socket);
    }

    [AvaloniaFact]
    public void A_chip_in_hand_clicked_on_the_socket_or_dragged_from_the_Inventory_to_it_goes_in_and_one_Undo_gives_it_back()
    {
        var copies = _career.Workbench.Inventory.Items.Single(item => item.PartId == Rom28C256).Count;
        Assert.Equal(2, copies);

        // Taken by a click on its line, then a click on the socket.
        Click(_window, InventoryLine(Rom28C256));
        Assert.NotNull(Workbench.Inventory.InHand);
        Click(_window, SocketBox);
        Until(() => Socket.HasChip);
        Assert.Null(Workbench.Inventory.InHand);
        Until(() => Workbench.Inventory.Items.Single(item => item.PartId == Rom28C256).Count == copies - 1);

        Workbench.Undo();
        Until(() => !Socket.HasChip);
        Until(() => Workbench.Inventory.Items.Single(item => item.PartId == Rom28C256).Count == copies);

        // Dragged from its line and let go over the socket.
        Drag(_window, Centre(_window, InventoryLine(Rom28C256)), Centre(_window, SocketBox));
        Until(() => Socket.HasChip);
        Assert.Null(Workbench.Inventory.InHand);
        Until(() => Workbench.Inventory.Items.Single(item => item.PartId == Rom28C256).Count == copies - 1);
    }

    [AvaloniaFact]
    public void A_chip_that_cannot_go_in_the_socket_is_refused_with_the_existing_message_and_nothing_changes()
    {
        DragRomToSocket();
        Click(_window, InventoryLine(Rom28C256));
        Click(_window, SocketBox);

        Until(() => _career.Refusal.IsShown);
        Assert.Equal("The programmer's socket already holds a 28C256 EEPROM, 32 KiB.", _career.Refusal.Text!.Text);
        Assert.Equal(Rom, Socket.ChipId);
        Assert.Equal(2, Workbench.Inventory.Items.Single(item => item.PartId == Rom28C256).Count);
    }

    /// <summary>Runs two frames: what a command changed is on screen.</summary>
    private static void Settle()
    {
        Frame();
        Frame();
    }

    /// <summary>
    /// A career with <em>A ROM full of instructions</em> unlocked: a breadboard, the EEPROM erased with pin 1 on f10, the
    /// programmer beside them, and the Editor's image full of <c>$EA</c>.
    /// </summary>
    private static void SaveCareer(DataFolder data)
    {
        var image = new byte[32768];
        Array.Fill(image, (byte)0xEA);
        var careerFile = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 13000,
            ["inventory"] = new JsonObject { ["core.wire"] = 80, ["core.at28c256"] = 2 },
            ["unlockedTechs"] = new JsonArray("core.hard-wired-nop", "core.rom-full-of-instructions"),
            ["equipmentGrades"] = new JsonObject { ["core.clock-module"] = "slow" },
            ["workbenches"] = new JsonArray("main"),
            ["editor"] = Convert.ToBase64String(image),
        };
        var pins = new JsonArray();
        for (var pin = 1; pin <= 28; pin++)
            pins.Add(new JsonObject { ["pin"] = pin, ["holder"] = 1, ["hole"] = pin <= 14 ? $"f{9 + pin}" : $"b{38 - pin}" });
        var origin = Hole("f10");
        var workbench = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["parts"] = new JsonArray(
                new JsonObject { ["id"] = 1, ["part"] = "core.breadboard", ["shape"] = ShapeFingerprint.Of(Breadboard.Data), ["x"] = 0, ["y"] = 0 },
                new JsonObject
                {
                    ["id"] = Rom, ["part"] = "core.at28c256", ["shape"] = ShapeFingerprint.Of(At28C256.Data),
                    ["x"] = (int)origin.X, ["y"] = (int)origin.Y, ["pins"] = pins,
                },
                new JsonObject
                {
                    ["id"] = Programmer, ["part"] = "core.programmer", ["shape"] = ShapeFingerprint.Of(Mods.Core.Programmer.Data),
                    ["x"] = (int)ProgrammerAt.X, ["y"] = (int)ProgrammerAt.Y,
                }),
            ["wires"] = new JsonArray(),
            ["controls"] = new JsonArray(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.WriteAllText(data.CareerFile(CareerId), careerFile.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var (x, y) = (point.X * WorkbenchViewModel.PixelsPerMil, point.Y * WorkbenchViewModel.PixelsPerMil);
        return layers.TranslatePoint(new Point(x, y), _window)!.Value;
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }
}
