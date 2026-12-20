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
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// <em>Clock</em> played in the real window, with the core mod and the real logic thread: scenarios, stage 1, step 4.
/// The build is sent through the workbench's gestures; the clock module's controls are operated with the mouse.
/// </summary>
public sealed class ClockViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Power = "core.power-module", Clock = "core.clock-module";

    // As in TheBareProcessorViewTests: the CPU straddles the groove from column 10, pins 1–20 along row f, 21–40 along row b.
    private const int Column = 10;

    private readonly LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;
    private readonly ControlRecorder _received = new();

    public ClockViewTests()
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
    public void Placing_the_processor_announces_Clock_and_a_click_on_the_step_button_steps_the_processor()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1) && Workbench.Inventory.Items.Count == 4);

        Drop(Board, new PaintPoint(3100, 850));
        Drop(Power, new PaintPoint(150, 2600));
        Drop(Cpu, Hole("f" + Column) + new PaintPoint(950, -300));

        // Placing the processor unlocks Clock, announced at the top of the workbench; a click on the announcement explains it in the Instruction panel.
        Until(() => Career.Announcement.Text?.Text == "Tech unlocked: Clock");
        Assert.True(Find<Border>(_window, "Announcement").IsVisible);
        Until(() => Workbench.Inventory.Items.Any(item => item.PartId == Clock));
        Click(_window, Find<Button>(_window, "AnnouncementButton"));
        Until(() => Find<ExplanationView>(_window, "Explanation").Blocks.FirstOrDefault() is ExplanationTextBlock { PlainText: "Clock" });

        // The clock module plugs into row j from column 40.
        var body = PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data));
        Drop(Clock, Hole("j40") + body.Centre);
        var clock = Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Clock);
        Assert.Equal(Hole("j40"), clock.Pins[0]);

        WireTheBuild(clock);
        Click(_window, Find<ToggleSwitch>(_window, "PowerSwitch"));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.SimulatedTime > 0);

        // Step mode, by a click on the switch; then the step button, held down and let go.
        var mode = OnScreen(clock.Origin + Bounds("step-mode").Centre);
        Click(_window, mode);
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.Controls.SequenceEqual([0, 1, 0]));
        Until(() => _received.ClockLow);
        _received.PulseSeen = false;

        var step = OnScreen(clock.Origin + Bounds("step").Centre);
        _window.MouseDown(step, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.Controls.SequenceEqual([0, 1, 1]));
        _window.MouseUp(step, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.Controls.SequenceEqual([0, 1, 0]));

        // One clean pulse reached the processor's PHI2, and the clock is low again.
        Until(() => _received.PulseSeen && _received.ClockLow);

        // For the author's screenshot: the whole build in view, the Instruction panel explaining Clock.
        Career.Drawers.Right.Resize(560);
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Until(() => !Career.Announcement.IsShown && !Career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(_window, "clock.png");
        Assert.False(Career.Refusal.IsShown);
    }

    /// <summary>The power module to the rails, the processor's supply and inputs, RESB high, and the clock module's three strips.</summary>
    private void WireTheBuild(LaidPart clock)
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
        Wire(StripEnd("RESB"), Hole("tp4"));
        Wire(Hole("i40"), Hole("bn10"));
        Wire(Hole("i41"), Hole("bp10"));
        Wire(Hole("i42"), StripEnd("PHI2"));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Wires.Count == 15);
        Assert.False(Career.Refusal.IsShown);
        Assert.NotNull(Workbench.Layout.Part(clock.Part.Part.Id));
    }

    private void Drop(string partId, PaintPoint at)
    {
        Workbench.DropPart(partId, at);
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Parts.Any(part => part.Part.Part.PartId == partId));
    }

    private void Wire(PaintPoint from, PaintPoint to) => Workbench.ConnectHoles(from, to);

    private static PaintRectangle Bounds(string control) => ClockModule.Data.Controls.Single(each => each.Id == control).Bounds!.Value;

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

    /// <summary>What the drawn controls were handed, read during the frame: the clock module's controls and CLK, at PHI2.</summary>
    private sealed class ControlRecorder : IFrameTarget
    {
        public long LastCommandId { get; private set; }

        public long SimulatedTime { get; private set; }

        public int[] Controls { get; private set; } = [];

        public bool ClockLow { get; private set; }

        /// <summary>Whether PHI2 was at 1 for some time since this was last cleared, between snapshots included.</summary>
        public bool PulseSeen { get; set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            LastCommandId = snapshot.LastCommandId;
            SimulatedTime = snapshot.SimulatedTime;
            foreach (var part in snapshot.Topology.Parts)
            {
                if (part.Part.PartId == Clock)
                    Controls = [.. part.ControlValues];
                if (part.Part.PartId != Cpu)
                    continue;
                var phi2 = part.NetOfPin[Pin("PHI2") - 1];
                ClockLow = Value(snapshot, phi2).IsLow();
                PulseSeen |= phi2 >= 0 && snapshot.NetFractionsAtOne[phi2] > 0;
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }

        private static NetValue Value(Snapshot snapshot, int net) => net < 0 ? NetValue.Z : snapshot.NetValues[net];
    }
}
