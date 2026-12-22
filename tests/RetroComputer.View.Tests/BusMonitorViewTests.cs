using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The Arduino bus monitor of <em>A hard-wired NOP</em> played in the real window, with the core mod and the real logic thread:
/// scenarios, stage 1. The Arduino Mega is dragged from the Inventory onto the workbench above the breadboard, where it lies
/// loose, and wired from the processor's strips to its header pins by the workbench's gestures.
/// </summary>
public sealed class BusMonitorViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Power = "core.power-module", Clock = "core.clock-module";
    private const string Button = "core.push-button", Arduino = "core.arduino-mega";

    // As in ClockViewTests: the CPU straddles the groove from column 10, pins 1–20 along row f, 21–40 along row b.
    private const int Column = 10;

    private readonly LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;
    private readonly ArduinoRecorder _received = new();

    public BusMonitorViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1600;
        _window.Height = 1000;
        _window.Show();
        _window.FrameLoop.Add(_received);
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private WorkbenchViewModel Workbench => Career.Workbench;

    [AvaloniaFact]
    public void The_Arduino_lies_loose_beside_the_breadboard_its_header_pins_take_wires_and_it_logs_the_bus_once_powered()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        BuyMainBuild(Career);

        Drop(Board, new PaintPoint(3100, 850));
        Drop(Power, new PaintPoint(150, 2600));
        Drop(Cpu, Hole("f" + Column) + new PaintPoint(950, -300));
        Buy(Career, Clock);
        Drop(Clock, Hole("j40") + PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data)).Centre);
        Buy(Career, Button);
        Drop(Button, Hole("f6") + PackageGeometry.Body(PushButton.Data, PackageGeometry.PinOffsets(PushButton.Data)).Centre);

        Buy(Career, Arduino);
        // The tech opens the Console in the bottom drawer from the start; the Arduino's face waits for the Arduino.
        Until(() => Career.Drawers.Bottom.Tabs.Any(tab => tab.Id == CorePanels.Console));
        Render();
        Assert.Single(Find<DrawerView>(_window, "BottomDrawer").GetVisualDescendants().OfType<ConsoleView>());
        Assert.DoesNotContain(Career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ArduinoMegaFace);
        Drop(Arduino, new PaintPoint(3100, -1700));
        Until(() => Career.Drawers.Top.Tabs.Any(tab => tab.Id == CorePanels.ArduinoMegaFace));
        var arduino = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Arduino);
        Assert.Empty(arduino.Part.Part.PlantedPins);
        Assert.All(Enumerable.Range(1, ArduinoMega.PinCount), pin => Assert.False(arduino.IsPlanted(pin)));

        WireTheBuild();
        WireTheArduino(arduino);
        Click(_window, Find<ToggleSwitch>(_window, "PowerSwitch"));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.Cycles >= 2, seconds: 10);
        Assert.False(Career.Refusal.IsShown);

        // For the author's screenshot: the Arduino above the breadboard, wired to the processor's strips.
        Career.Drawers.Right.Resize(420);
        var (x, y) = Workbench.ToViewport(new PaintPoint(3200, -300));
        Workbench.ZoomAround(-1, x, y);
        (x, y) = Workbench.ToViewport(new PaintPoint(3200, -300));
        Workbench.PanBy(400 - x, 470 - y);
        Until(() => !Career.Announcement.IsShown && !Career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(_window, "bus-monitor.png");

        // The Console prints the cycles as the sketch does.
        Until(() => Career.Console.Lines.Count >= 2);
        Assert.All(Career.Console.Lines.Where(line => !line.IsNote),
            line => Assert.Matches("^[01]{16}   [01]{8}   [0-9a-f]{4}  [rW] [0-9a-f]{2}$", line.Text));
        Render();
        Assert.Contains(Find<DrawerView>(_window, "BottomDrawer").GetVisualDescendants().OfType<TextBlock>(),
            block => block.Classes.Contains("line"));

        // A click on the Arduino's board only selects it: the drawer stays folded.
        Assert.False(Career.Drawers.Top.IsOpen);
        var board = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Arduino).Bounds;
        var viewport = Find<Panel>(_window, "Viewport");
        (x, y) = Workbench.ToViewport(board.Centre);
        Workbench.PanBy(viewport.Bounds.Width / 2 - x, viewport.Bounds.Height * 0.3 - y);
        Render();
        (x, y) = Workbench.ToViewport(new PaintPoint(board.Centre.X, board.Centre.Y + 400));
        Click(_window, viewport.TranslatePoint(new Point(x, y), _window)!.Value);
        Until(() => Workbench.Selected is { IsWire: false });
        Render();
        Assert.False(Career.Drawers.Top.IsOpen);

        // The player opens the face by its tab in the top drawer.
        Click(_window, Tab(Find<DrawerView>(_window, "TopDrawer"), CorePanels.ArduinoMegaFace)!);
        Until(() => Career.Drawers.Top.IsOpen && Career.Drawers.Top.ActiveTab?.Id == CorePanels.ArduinoMegaFace);
        Render();
        var face = Assert.Single(Find<DrawerView>(_window, "TopDrawer").GetVisualDescendants().OfType<ArduinoFaceView>());
        Assert.Contains("attachInterrupt(digitalPinToInterrupt(CLOCK), onClock, RISING);", Find<SelectableTextBlock>(face, "SketchText").Text);
        Assert.Equal(ArduinoMega.PinCount, Career.ArduinoFace.Pins.Count);
        Assert.Contains(Career.ArduinoFace.Pins, pin => pin.Level != PinLevel.NotRead);

        // For the author's screenshot: the Console in the bottom drawer, the face in the top one.
        Career.Drawers.Top.Resize(300);
        Career.Drawers.Bottom.Resize(240);
        Until(() => !Career.Announcement.IsShown && !Career.Refusal.IsShown, seconds: 10);
        Render();
        Render();
        Screenshots.Save(_window, "bus-monitor-console-and-face.png");

        // Removing the Arduino from the workbench takes its face's tab away; the Console stays.
        // A part is removed once nothing is wired to it: its wires go first.
        while (Workbench.Layout.Wires.Count > 0)
        {
            var count = Workbench.Layout.Wires.Count;
            var path = Workbench.Layout.Wires[0].Path;
            Workbench.RemoveAt(path[path.Count / 2]);
            Until(() => Workbench.Layout.Wires.Count < count);
        }
        Workbench.Select(board.Centre);
        Assert.False(Workbench.Selected!.IsWire);
        Workbench.RemoveSelected();
        Until(() => Workbench.Layout.Parts.All(part => part.Part.Part.PartId != Arduino));
        Until(() => Career.Drawers.Top.Tabs.All(tab => tab.Id != CorePanels.ArduinoMegaFace));
        Render();
        Assert.Empty(Find<DrawerView>(_window, "TopDrawer").GetVisualDescendants().OfType<ArduinoFaceView>());
        Assert.Contains(Career.Drawers.Bottom.Tabs, tab => tab.Id == CorePanels.Console);
    }

    /// <summary>The power module to the rails, the processor's supply and inputs, and the clock to PHI2.</summary>
    private void WireTheBuild()
    {
        var module = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Power);
        Wire(module.Pins[0], Hole("bp1"));
        Wire(module.Pins[1], Hole("bn1"));
        Wire(Hole("tp1"), Hole("bp50"));
        Wire(Hole("tn1"), Hole("bn50"));
        Wire(StripEnd(Pin("VDD")), Hole("bp2"));
        Wire(StripEnd(Pin("VSS")), Hole("tn2"));
        Wire(StripEnd(Pin("RDY")), Hole("bp3"));
        Wire(StripEnd(Pin("IRQB")), Hole("bp4"));
        Wire(StripEnd(Pin("NMIB")), Hole("bp5"));
        Wire(StripEnd(Pin("BE")), Hole("tp2"));
        Wire(StripEnd(Pin("SOB")), Hole("tp3"));
        Wire(Hole("i40"), Hole("bn10"));
        Wire(Hole("i41"), Hole("bp10"));
        Wire(Hole("i42"), StripEnd(Pin("PHI2")));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Wires.Count == 14);
    }

    /// <summary>The address lines, A15 on pin 22 down to A0 on pin 52; the clock on pin 2; GND to the − rail; data and R/W.</summary>
    private void WireTheArduino(LaidPart arduino)
    {
        for (var bit = 15; bit >= 0; bit--)
            Wire(Strip(Pin($"A{bit}"), top: "c", bottom: "h"), arduino.Pins[22 + 2 * (15 - bit) - 1]);
        Wire(Strip(Pin("PHI2"), top: "d", bottom: "h"), arduino.Pins[ArduinoMega.Clock - 1]);
        Wire(Hole("tn20"), arduino.Pins[ArduinoMega.GroundPins[0] - 1]);
        for (var bit = 7; bit >= 0; bit--)
            Wire(Strip(Pin($"D{bit}"), top: "c", bottom: "h"), arduino.Pins[39 + 2 * (7 - bit) - 1]);
        Wire(Strip(Pin("RWB"), top: "c", bottom: "h"), arduino.Pins[ArduinoMega.ReadWrite - 1]);
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Wires.Count == 14 + 27);

        var wired = Workbench.Layout.Wires.Where(wire => wire.Wire.Wire.To.First.PartId == arduino.Part.Part.Id).ToList();
        Assert.Equal(27, wired.Count);
        Assert.Contains(wired, wire => wire.Wire.Wire.To.First == CircuitPoint.AtPin(arduino.Part.Part.Id, 22) && wire.Path[^1] == arduino.Pins[21]);
        Assert.False(Career.Refusal.IsShown);
    }

    private void Drop(string partId, PaintPoint at)
    {
        Workbench.DropPart(partId, at);
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Parts.Any(part => part.Part.Part.PartId == partId));
    }

    private void Wire(PaintPoint from, PaintPoint to) => Workbench.ConnectHoles(from, to);

    private static PaintPoint StripEnd(int pin) => Strip(pin, top: "a", bottom: "j");

    private static PaintPoint Strip(int pin, string top, string bottom) =>
        Hole(pin <= 20 ? $"{bottom}{Column + pin - 1}" : $"{top}{Column + 40 - pin}");

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private static int Pin(string name)
    {
        Assert.True(CurrentApp.Mods.Parts.TryGet(Cpu, out var cpu));
        return cpu.Data.Pins.Single(pin => pin.Name == name).Number;
    }

    /// <summary>What the drawn controls were handed, read during the frame: how many cycles the Arduino logged.</summary>
    private sealed class ArduinoRecorder : IFrameTarget
    {
        public long LastCommandId { get; private set; }

        public double Cycles { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            LastCommandId = snapshot.LastCommandId;
            foreach (var part in snapshot.Topology.Parts)
            {
                if (part.Part.PartId == Arduino)
                    Cycles = snapshot.Readings[part.ReadingOffset + ArduinoMega.CountOffset];
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
