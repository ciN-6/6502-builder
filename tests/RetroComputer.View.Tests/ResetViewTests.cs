using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// <em>Reset</em> played in the real window, with the core mod and the real logic thread: scenarios, stage 1, step 5.
/// The build is sent through the workbench's gestures; the push-button is held down with the mouse, then let go.
/// </summary>
public sealed class ResetViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Power = "core.power-module", Clock = "core.clock-module";
    private const string Resistor = "core.resistor-1k", Button = "core.push-button";

    // As in ClockViewTests: the CPU straddles the groove from column 10, pins 1–20 along row f, 21–40 along row b.
    private const int Column = 10;

    private readonly LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;
    private readonly ResbRecorder _received = new();

    public ResetViewTests()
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
    public void Holding_the_push_button_down_presses_it_and_letting_go_releases_it_taking_RESB_low_then_back_high()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1) && Workbench.Inventory.Items.Count == 4);

        Drop(Board, new PaintPoint(3100, 850));
        Drop(Power, new PaintPoint(150, 2600));
        Drop(Cpu, Hole("f" + Column) + new PaintPoint(950, -300));
        Until(() => Workbench.Inventory.Items.Any(item => item.PartId == Clock));
        Drop(Clock, Hole("j40") + PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data)).Centre);

        // Placing the clock module unlocks Reset: ten resistors and a push-button.
        Until(() => Career.Announcement.Text?.Text == "Tech unlocked: Reset");
        Until(() => Workbench.Inventory.Items.Any(item => item.PartId == Button));

        // The pull-up, taken in hand in the Inventory and planted from RESB's strip to column 5; the button across the groove at column 6.
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == Resistor));
        Workbench.PlaceInHand(Hole("c10"));
        Workbench.PlaceInHand(Hole("c5"));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Parts.Any(part => part.Part.Part.PartId == Resistor));
        var buttonBody = PackageGeometry.Body(PushButton.Data, PackageGeometry.PinOffsets(PushButton.Data));
        Drop(Button, Hole("f6") + buttonBody.Centre);
        var button = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Button);
        Assert.Equal([Hole("f6"), Hole("f7"), Hole("e7"), Hole("e6")], button.Pins);

        WireTheBuild();
        Click(_window, Find<ToggleSwitch>(_window, "PowerSwitch"));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.SimulatedTime > 0 && _received.Resb == NetValue.Weak1);

        // Held down: pressed, RESB at 0. Let go: released, RESB back to the pull-up's 1.
        var actuator = OnScreen(button.Origin + PushButtonDrawing.ActuatorBounds.Centre);
        _window.MouseDown(actuator, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.Pressed == 1 && _received.Resb == NetValue.Strong0);

        // For the author's screenshot: the reset circuit up close, the button held, the Instruction panel explaining Reset.
        Career.Drawers.Right.Resize(560);
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        var (x, y) = Workbench.ToViewport(Hole("e9"));
        Workbench.ZoomAround(4, x, y);
        (x, y) = Workbench.ToViewport(Hole("e9"));
        Workbench.PanBy(300 - x, 330 - y);
        Until(() => !Career.Announcement.IsShown && !Career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(_window, "reset.png");

        var held = OnScreen(Workbench.Layout.Part(button.Part.Part.Id)!.Origin + PushButtonDrawing.ActuatorBounds.Centre);
        _window.MouseUp(held, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.Pressed == 0 && _received.Resb == NetValue.Weak1);
        Assert.False(Career.Refusal.IsShown);
    }

    /// <summary>The power module to the rails, the processor's supply and inputs, the clock, and the reset circuit's +5 V and ground.</summary>
    private void WireTheBuild()
    {
        var module = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Power);
        Wire(module.Pins[0], Hole("bp1"));
        Wire(module.Pins[1], Hole("bn1"));
        Wire(module.Pins[2], Hole("tp1"));
        Wire(module.Pins[3], Hole("tn1"));
        Wire(StripEnd("VDD"), Hole("bp2"));
        Wire(StripEnd("VSS"), Hole("tn2"));
        Wire(StripEnd("RDY"), Hole("bp3"));
        Wire(StripEnd("IRQB"), Hole("bp4"));
        Wire(StripEnd("NMIB"), Hole("bp5"));
        Wire(StripEnd("BE"), Hole("tp2"));
        Wire(StripEnd("SOB"), Hole("tp3"));
        Wire(Hole("i40"), Hole("bn10"));
        Wire(Hole("i41"), Hole("bp10"));
        Wire(Hole("i42"), StripEnd("PHI2"));
        Wire(Hole("a5"), Hole("tp5"));
        Wire(Hole("d10"), Hole("c6"));
        Wire(Hole("a7"), Hole("tn7"));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Wires.Count == 17);
        Assert.False(Career.Refusal.IsShown);
    }

    private void Drop(string partId, PaintPoint at)
    {
        Workbench.DropPart(partId, at);
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Parts.Any(part => part.Part.Part.PartId == partId));
    }

    private void Wire(PaintPoint from, PaintPoint to) => Workbench.ConnectHoles(from, to);

    private static PaintPoint StripEnd(string name)
    {
        var pin = Pin(name);
        return Hole(pin <= 20 ? $"j{Column + pin - 1}" : $"a{Column + 40 - pin}");
    }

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

    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), _window)!.Value;
    }

    /// <summary>What the drawn controls were handed, read during the frame: the push-button's control and RESB.</summary>
    private sealed class ResbRecorder : IFrameTarget
    {
        public long LastCommandId { get; private set; }

        public long SimulatedTime { get; private set; }

        public int Pressed { get; private set; } = -1;

        public NetValue Resb { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            LastCommandId = snapshot.LastCommandId;
            SimulatedTime = snapshot.SimulatedTime;
            foreach (var part in snapshot.Topology.Parts)
            {
                if (part.Part.PartId == Button)
                    Pressed = part.ControlValues[0];
                if (part.Part.PartId != Cpu)
                    continue;
                var net = part.NetOfPin[Pin("RESB") - 1];
                Resb = net < 0 ? NetValue.Z : snapshot.NetValues[net];
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
