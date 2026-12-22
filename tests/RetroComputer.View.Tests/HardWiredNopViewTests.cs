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
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// <em>A hard-wired NOP</em>, the first tech of a career, played end to end with the mouse, in the real window, with the core mod as the
/// application loads it at startup and the real logic thread: scenarios, stage 1: the CPU on the breadboard, then its power.
/// </summary>
public sealed class HardWiredNopViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Module = "core.power-module", Wire = "core.wire";

    // The CPU, 600 mils wide, straddles the groove from column 10: pins 1–20 along row f, pins 21–40 back along
    // row b. A wire goes from the free end of a pin's strip (row j or a) to a rail.
    private const int Column = 10;

    private readonly LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;
    private readonly SnapshotRecorder _received = new();

    public HardWiredNopViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Show();
        _window.FrameLoop.Add(_received);
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private ShellViewModel Shell => (ShellViewModel)_window.DataContext!;

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(Shell.CurrentScreen);

    private WorkbenchViewModel Workbench => Career.Workbench;

    [AvaloniaFact]
    public void The_core_mod_is_loaded_from_beside_the_executable_at_startup_with_its_language_files()
    {
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "mods"), App.ModsFolder);
        Assert.Contains(CurrentApp.Mods.Mods, mod => mod.Id == "core");
        Assert.True(CurrentApp.Mods.Parts.TryGet(Cpu, out _));
        Assert.Equal("W65C02S microprocessor", CurrentApp.Localizer["core.part.w65c02s"]);
    }

    [AvaloniaFact]
    public void A_new_career_wires_the_CPU_on_the_workbench_and_powers_it_on()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any());

        // The Inventory starts empty and the announcement says the tech unlocked; the Shop sells what the explanation has the player place.
        Until(() => Career.Announcement.Text?.Text == "Tech unlocked: A hard-wired NOP");
        Assert.Empty(Workbench.Inventory.Items);
        Assert.Equal("$80.00", Find<TextBlock>(_window, "Money").Text);
        BuyMainBuild(Career);
        Assert.Equal(
            [(Board, "Breadboard", 1), (Module, "5 V power module", 1), (Cpu, "W65C02S microprocessor", 1), (Wire, "Jumper wire", 60)],
            Workbench.Inventory.Items.Select(item => (item.PartId, item.Name.Text, item.Count)));

        // The breadboard, its holes from the workbench's origin; the module below it.
        DragFromInventory(Board, new PaintPoint(3100, 850));
        var board = PlacedId(Board);
        DragFromInventory(Module, new PaintPoint(150, 2600));
        var module = PlacedId(Module);

        // The CPU; dropped once more, as a second drop before the Inventory catches up would, it is refused.
        var pin1 = Hole("f" + Column);
        DragFromInventory(Cpu, pin1 + new PaintPoint(950, -300));
        var cpu = PlacedId(Cpu);
        Workbench.DropPart(Cpu, pin1 + new PaintPoint(950, -300));
        Until(() => Career.Refusal.IsShown);
        Assert.Equal("No W65C02S microprocessor left in the inventory.", Career.Refusal.Text?.Text);
        Assert.True(Find<Border>(_window, "Refusal").IsVisible);
        var planted = Workbench.Layout.Part(cpu)!.Part.Part.PlantedPins;
        Assert.Equal(new Simulation.PlantedPin(1, board, "f10"), planted[0]);
        Assert.Equal(new Simulation.PlantedPin(40, board, "b10"), planted[39]);

        // Power: the module's +5 V and ground to the bottom rails, those joined to the top ones, then the CPU's supply and inputs.
        DrawWire(ModulePin(module, 1), Hole("bp1"));
        DrawWire(ModulePin(module, 2), Hole("bn1"));
        DrawWire(Hole("tp1"), Hole("bp50"));
        DrawWire(Hole("tn1"), Hole("bn50"));
        DrawWire(StripEnd("VDD"), Hole("bp2"));
        DrawWire(StripEnd("VSS"), Hole("tn2"));
        DrawWire(StripEnd("RDY"), Hole("bp3"));
        DrawWire(StripEnd("IRQB"), Hole("bp4"));
        DrawWire(StripEnd("NMIB"), Hole("bp5"));
        DrawWire(StripEnd("BE"), Hole("tp2"));
        DrawWire(StripEnd("SOB"), Hole("tp3"));
        Assert.Equal(11, Workbench.Layout.Wires.Count);

        Click(_window, Find<ToggleSwitch>(_window, "PowerSwitch"));
        Until(() => _received.LastCommandId == Workbench.LastCommandId && _received.SimulatedTime > 0);

        Assert.True(Career.IsPowered);
        Assert.True(Find<ToggleSwitch>(_window, "PowerSwitch").IsChecked);
        Assert.True(Find<Button>(_window, "ReplaySameSeedButton").IsEffectivelyEnabled);
        Assert.Equal(NetValue.Strong1, _received.ValueAt(Cpu, Pin("VDD")));
        Assert.Equal(NetValue.Strong1, _received.ValueAt(Cpu, Pin("RDY")));
        Assert.Equal(NetValue.Strong0, _received.ValueAt(Cpu, Pin("VSS")));

        // For the author's screenshot: the right drawer folded, the whole build in view.
        Click(_window, Find<ToggleButton>(_window, "RightDrawerToggle"));
        Render();
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Until(() => !Career.Refusal.IsShown && !Career.Announcement.IsShown, seconds: 10);
        Render();
        Screenshots.Save(_window, "hard-wired-nop.png");
    }

    [AvaloniaFact]
    public void A_new_career_explains_the_hard_wired_NOP_in_the_Instruction_panel()
    {
        // Tall enough for the author to read the whole explanation in the screenshot.
        _window.Height = 1500;
        Render();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<ExplanationView>().Any(view => view.Blocks.Count > 0)
            && _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var explanation = Find<ExplanationView>(_window, "Explanation");

        Assert.Equal("A hard-wired NOP", Assert.IsType<ExplanationTextBlock>(explanation.Blocks[0]).PlainText);
        Assert.Equal(4, explanation.GetVisualDescendants().OfType<FigureControl>().Count());
        Assert.Equal(2, explanation.GetVisualDescendants().Count(block => block.Classes.Contains("table")));

        Career.Drawers.Right.Resize(520);
        Until(() => !Career.Announcement.IsShown, seconds: 10);
        Render();
        Screenshots.Save(_window, "hard-wired-nop-tech-panel.png");
    }

    // ---- Gestures. ----

    /// <summary>Drags a part's line of the Inventory onto the workbench, the pointer at <paramref name="at"/>, then waits until it lies there.</summary>
    private void DragFromInventory(string partId, PaintPoint at)
    {
        var line = _window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("inventory-item") && border.DataContext is InventoryItemViewModel item && item.PartId == partId);
        var sent = Workbench.LastCommandId;
        Drag(_window, Centre(_window, line), OnScreen(at));
        // Letting go sends the placement at once; the frames drawn meanwhile may send what the Instruction panel marks too.
        Assert.True(Workbench.LastCommandId > sent);
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Parts.Any(part => part.Part.Part.PartId == partId));
    }

    /// <summary>Draws a wire with the mouse from one point of the workbench to another, then waits until it is drawn.</summary>
    private void DrawWire(PaintPoint from, PaintPoint to)
    {
        var wires = Workbench.Layout.Wires.Count;
        // Two steps, not ten: each pointer event renders a frame of the whole workbench, which is slow headless.
        var (start, end) = (OnScreen(from), OnScreen(to));
        _window.MouseDown(start, MouseButton.Left);
        _window.MouseMove(start + (end - start) / 2, RawInputModifiers.LeftMouseButton);
        _window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        _window.MouseUp(end, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Until(() => _received.LastCommandId == Workbench.LastCommandId && Workbench.Layout.Wires.Count == wires + 1);
    }

    private int PlacedId(string partId) => Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == partId).Part.Part.Id;

    private PaintPoint ModulePin(int module, int pin) => Workbench.Layout.Part(module)!.Pins[pin - 1];

    /// <summary>The free end of the strip a CPU pin is planted on.</summary>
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

    /// <summary>Where a point of the workbench is in the window, through the layers' zoom and pan.</summary>
    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), _window)!.Value;
    }

    /// <summary>What the drawn controls were handed, read during the frame: a snapshot is not kept past it.</summary>
    private sealed class SnapshotRecorder : IFrameTarget
    {
        private readonly Dictionary<(string PartId, int Pin), NetValue> _values = [];

        public long LastCommandId { get; private set; }

        public long SimulatedTime { get; private set; }

        public NetValue ValueAt(string partId, int pin) => _values.GetValueOrDefault((partId, pin), NetValue.Z);

        public void OnSnapshot(Snapshot snapshot)
        {
            LastCommandId = snapshot.LastCommandId;
            SimulatedTime = snapshot.SimulatedTime;
            _values.Clear();
            foreach (var part in snapshot.Topology.Parts)
            {
                for (var pin = 1; pin <= part.NetOfPin.Length; pin++)
                {
                    var net = part.NetOfPin[pin - 1];
                    _values[(part.Part.PartId, pin)] = net < 0 ? NetValue.Z : snapshot.NetValues[net];
                }
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
