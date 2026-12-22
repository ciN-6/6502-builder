using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Blink in the real window, with the core mod and the real logic thread, on the reference build of <em>A ROM full of
/// instructions</em>: its three hints, then the eight LEDs of port B lighting and going dark in turn on the workbench.
/// </summary>
public sealed class BlinkViewTests : IDisposable
{
    private const string CareerId = "rom-full-of-instructions", TechId = "core.rom-full-of-instructions";
    private const int Button = 6, SecondBoard = 93;

    /// <summary>The LEDs' ids in the reference build, PB0's first.</summary>
    private static readonly int[] Leds = [400, 401, 402, 403, 404, 405, 406, 407];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly LedRecorder _received = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void Five_hints_show_then_the_LEDs_light_and_go_dark_in_turn_on_the_workbench()
    {
        var data = new DataFolder(_folder);
        CopyReference(data);
        using var logic = CurrentApp.StartLogicThread(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        window.FrameLoop.Add(_received);

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Parts.Count(part => part.Part.Part.PartId == Led.Data.Id) == 8);

        // Switched off, the judge watches nothing; then the five written pointers.
        career.Instruction.Choose(TechId);
        career.Drawers.Right.Resize(560);
        Render();
        var right = Find<DrawerView>(window, "RightDrawer");
        var panel = Assert.Single(right.GetVisualDescendants().OfType<InstructionPanelView>());
        var hint = Find<Button>(panel, "HintButton");
        for (var asked = 1; asked <= 6; asked++)
        {
            hint.BringIntoView();
            Render();
            Click(window, hint);
            var expected = asked;
            Until(() => career.Instruction.Hints?.Blocks.Count == expected);
            Render();
        }
        var texts = Find<ExplanationView>(panel, "Hints").Blocks.Select(block => Assert.IsType<ExplanationTextBlock>(block).PlainText).ToList();
        Assert.Equal(6, texts.Count);
        Assert.StartsWith("The judge of Blink", texts[0], StringComparison.Ordinal);
        Assert.StartsWith("Look at A15, A14 and A13", texts[1], StringComparison.Ordinal);
        Assert.StartsWith("The 65C22 answers only while CS1 is high and CS2B is low.", texts[2], StringComparison.Ordinal);
        Assert.StartsWith("A15 inverted, which you already have", texts[3], StringComparison.Ordinal);
        Assert.StartsWith("The LEDs only change when the processor writes to port B", texts[4], StringComparison.Ordinal);
        Assert.StartsWith("The program must start at $8000", texts[5], StringComparison.Ordinal);
        Assert.Equal("5 / 5", Find<TextBlock>(panel, "PointerCount").Text);

        // Switched on and reset, the program runs: the LEDs alternate, every other one lit.
        Click(window, Find<ToggleSwitch>(window, "PowerSwitch"));
        Until(() => _received.SimulatedTime > 0);
        var button = workbench.Layout.Part(Button)!;
        Assert.True(workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        var pressedAt = _received.SimulatedTime;
        Until(() => _received.SimulatedTime > pressedAt + 300_000_000);
        workbench.ReleaseControl();
        Until(() => _received.Patterns.Contains(0x55) && _received.Patterns.Contains(0xAA), seconds: 20);
        var state = Find<ElectricalStateLayer>(window, "ElectricalState").RenderCount;

        // For the author's screenshot: the LEDs up close while a pattern is lit, the hints beside them.
        Click(window, Find<Button>(window, "ZoomToFitButton"));
        var middle = Hole(workbench, "g46");
        var (x, y) = workbench.ToViewport(middle);
        workbench.ZoomAround(2.5, x, y);
        (x, y) = workbench.ToViewport(middle);
        workbench.PanBy(343 - x, 360 - y);
        Find<ScrollViewer>(panel, "Scroller").ScrollToEnd();
        Until(() => !career.Announcement.IsShown && !career.Refusal.IsShown, seconds: 10);
        Until(() => _received.Current is 0x55 or 0xAA, seconds: 5);
        Render();
        Assert.True(Find<ElectricalStateLayer>(window, "ElectricalState").RenderCount > state);
        Screenshots.Save(window, "blink.png");
        window.Close();
    }

    private static void CopyReference(DataFolder data)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(CareerId, "main"));
    }

    private static PaintPoint Hole(Presentation.Workbenches.WorkbenchViewModel workbench, string name) =>
        workbench.Layout.Holes.Single(hole => hole.HolderId == SecondBoard && hole.Name == name).At;

    /// <summary>What the drawn controls were handed, read during the frame: the LEDs' pattern, PB0's as bit 0.</summary>
    private sealed class LedRecorder : IFrameTarget
    {
        public long SimulatedTime { get; private set; }

        public HashSet<int> Patterns { get; } = [];

        public int Current { get; private set; } = -1;

        public void OnSnapshot(Snapshot snapshot)
        {
            SimulatedTime = snapshot.SimulatedTime;
            if (!snapshot.IsPowered) return;
            var pattern = 0;
            for (var bit = 0; bit < Leds.Length; bit++)
            {
                var part = snapshot.Topology.Parts.FirstOrDefault(each => each.Part.Id == Leds[bit]);
                if (part is null || part.VisualOffset >= snapshot.PartVisuals.Length) return;
                var brightness = snapshot.PartVisuals[part.VisualOffset];
                if (brightness == 1) pattern |= 1 << bit;
                else if (brightness != 0) { Current = -1; return; }
            }
            Current = pattern;
            Patterns.Add(pattern);
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
