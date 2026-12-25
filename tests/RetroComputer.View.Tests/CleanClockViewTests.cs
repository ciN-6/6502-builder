using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The explanation of <em>A clean 1 MHz clock</em>, followed step by step in the real window with the pointer, in each
/// language: from the reference build of <em>Quiet power</em>, the Arduino's wire and the probe moved, the clock module's edge
/// read, the oscillator put in and wired, its edge and frequency read, the Console and the blank LCD, the clock wire dragged a
/// board away and made straight again.
/// </summary>
public sealed class CleanClockViewTests : IDisposable
{
    private const int FirstBoard = 1, OtherBoard = 93, Clock = 4, ResetButton = 6, ArduinoClockWire = 66, Lcd = 700, OscilloscopeId = 900_100;

    /// <summary>The clock module's three wires, and how far a breadboard's length is.</summary>
    private static readonly int[] ModuleWires = [30, 31, 32];

    private const int BoardMils = 6300;

    /// <summary>One frame: at 1 MHz each is some sixty thousand cycles for the test to run, and one is all a change on screen needs.</summary>
    private const double OneFrame = 0.05;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    private MainWindow _window = null!;
    private CareerViewModel _career = null!;

    private WorkbenchViewModel Workbench => _career.Workbench;

    public void Dispose()
    {
        CurrentApp.Localizer.Language = "en";
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaTheory]
    [InlineData("en", "1.00 MHz", "100.0 ns", "rise", "dip after the edge", "cycles missed")]
    [InlineData("fr", "1,00 MHz", "100,0 ns", "montée", "creux après le front", "cycles manqués")]
    public void The_steps_of_the_explanation_give_what_it_announces(string language, string megahertz, string moduleRise, string rise, string dip, string missed)
    {
        // The career as it unlocks the tech, on the build as Quiet power leaves it.
        var data = new DataFolder(_folder);
        var builds = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds");
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile("clean-clock", "main"))!);
        File.Copy(Path.Combine(builds, "clean-clock", "career.json"), data.CareerFile("clean-clock"));
        File.Copy(Path.Combine(builds, "quiet-power", "workbenches", "main.json"), data.WorkbenchFile("clean-clock", "main"));
        CurrentApp.Localizer.Language = language;
        using var logic = new SteppedLogic(data);
        _window = CurrentApp.CreateMainWindow(logic, data);
        _window.Width = 1600;
        _window.Height = 1000;
        _window.Show();
        Click(_window, Find<Button>(_window, "ContinueButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        _career = Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);
        Until(() => Workbench.Layout.Part(Clock) is not null);
        CloseDrawers();

        Assert.DoesNotContain(_career.Shop.Items, item => item.PartId == Oscilloscope.Data.Id && item.IsEquipmentGrade);

        // Steps 1 and 2: the Arduino's wire to the 65C22's PHI2, the tip to the hole freed, the ground just above.
        Fit();
        Drag(_window, OnScreen(Hole(FirstBoard, "b13")), OnScreen(Hole(OtherBoard, "b25")));
        Until(() => Workbench.Layout.Wires.Single(wire => wire.Wire.Wire.Id == ArduinoClockWire).Wire.Wire.From.Plugs[0].Hole == "b25");
        DragProbe(Oscilloscope.Tip1, "b13");
        DragProbe(Oscilloscope.Ground1, "tn10");

        // Step 3, set on the tab, and the module's edge.
        OpenPanel(CorePanels.OscilloscopeFace);
        Press("SourceButton", "trigger-source", 0);
        Press("TimeBaseUp", "timebase", 4);
        Press("TimeBaseUp", "timebase", 5);
        Press("Scale1Up", "ch1-scale", 2);
        Press("ModeNormal", "trigger-mode", Oscilloscope.Normal);
        Power();
        Until(() => PanelTexts().Any(text => text.StartsWith("CH1", StringComparison.Ordinal) && text.Contains(moduleRise, StringComparison.Ordinal)), seconds: 3);
        Settle(0.2);
        Assert.Contains($"CH1  10{moduleRise[3]}00 Hz  {rise} {moduleRise}", Measures(), StringComparison.Ordinal);
        Screenshots.Save(_window, $"427-module-{language}.png");

        // Steps 4 to 6: switched off, the module and its wires out, the oscillator bought, planted and wired.
        Power();
        CloseDrawers();
        Fit();
        foreach (var wire in ModuleWires)
            Remove(wire);
        var module = Workbench.Layout.Part(Clock)!.Bounds;
        ShiftRightClick(OnScreen(Enumerable.Range(0, 100)
            .Select(n => new PaintPoint(module.X + module.Width * (n % 10 + 0.5) / 10, module.Y + module.Height * (n / 10 + 0.5) / 10))
            .First(point => Workbench.Layout.ItemAt(point) == new WorkbenchItem(Clock, IsWire: false) && Workbench.Layout.ControlAt(point) is null)));
        Until(() => Workbench.Layout.Part(Clock) is null);
        Buy(_career, CrystalOscillator.Data.Id);
        var holes = new[] { "f38", "f44", "e38", "e44" }.Select(name => Hole(FirstBoard, name)).ToArray();
        Workbench.DropPart(CrystalOscillator.Data.Id, new PaintPoint(holes.Average(hole => hole.X), holes.Average(hole => hole.Y)));
        Until(() => Oscillator() is not null);
        // As it comes in hand: pin 1 at the bottom left.
        Assert.Equal(
            [(1, "f38"), (7, "f44"), (8, "e44"), (14, "e38")],
            Oscillator()!.Part.Part.PlantedPins.Select(pin => (pin.Pin, pin.Hole)).OrderBy(pin => pin.Pin));
        Draw("a38", "tp32");
        Draw("j44", "bn37");
        Draw("a44", "a13");

        // Steps 7, 8 and 10 set the time base to 200, 5 and 10 ns a division. They are pressed here with the power off, and
        // what the steps have the player read, which no time base changes, is read after: each tenth of a second at 1 MHz is a
        // hundred thousand cycles for the test to run.
        OpenPanel(CorePanels.OscilloscopeFace);
        Press("TimeBaseUp", "timebase", 6);
        Press("TimeBaseUp", "timebase", 7);
        foreach (var position in new[] { 6, 5, 4, 3, 2 })
            Press("TimeBaseDown", "timebase", position);
        Press("TimeBaseUp", "timebase", 3);
        Power();
        Reset();
        Assert.Matches($"CH1  {megahertz}  {rise} 4[.,][0-9] ns  max 5[.,]00 V  min 0[.,]00 V  {dip} 5[.,]00 V", Measures());
        Screenshots.Save(_window, $"427-edge-{language}.png");

        // The Arduino's Console: lines of the last loop only, and how many cycles were missed between them.
        OpenPanel(CorePanels.Console);
        Settle(OneFrame);
        var lines = ConsoleLines();
        Assert.Contains(lines, line => line.Contains(missed, StringComparison.Ordinal) && line.Contains("99", StringComparison.Ordinal));
        Assert.Equal(3, Addresses(lines.TakeLast(12)).Count);
        Assert.Contains(lines.TakeLast(12), line => line.EndsWith("r 4c", StringComparison.Ordinal));
        var loop = Addresses(lines.TakeLast(12));
        Screenshots.Save(_window, $"427-console-{language}.png");

        // The LCD stays blank.
        CloseDrawers();
        Fit();
        Screenshots.Save(_window, $"427-blank-{language}.png");

        // Step 9: the clock wire clicked, then its middle dragged a board away.
        var clockWire = Workbench.Layout.Wires.Single(wire => Ends(wire.Wire.Wire, "a44", "a13"));
        var middle = clockWire.Curve.Samples[clockWire.Curve.Samples.Count / 2].At;
        Click(_window, OnScreen(middle));
        Drag(_window, OnScreen(middle), OnScreen(new PaintPoint(middle.X, middle.Y - BoardMils)));
        Until(() => Workbench.Layout.Wires.Single(wire => wire.Wire.Wire.Id == clockWire.Wire.Wire.Id).Wire.Wire.Bends.Count == 1);
        Settle(OneFrame);
        Screenshots.Save(_window, $"427-pulled-{language}.png");

        // Step 10: the dip under 4.75 V.
        OpenPanel(CorePanels.OscilloscopeFace);
        var ringing = Measures();
        var match = System.Text.RegularExpressions.Regex.Match(ringing, $"max ([0-9][.,][0-9]+) V  min .*{dip} ([0-9][.,][0-9]+) V");
        Assert.True(match.Success, ringing);
        Assert.InRange(Number(match.Groups[1].Value), 5.5, 6.5);
        Assert.InRange(Number(match.Groups[2].Value), 4.4, 4.749);
        Screenshots.Save(_window, $"427-ringing-{language}.png");

        // Step 11: the addresses leave the loop.
        Reset();
        OpenPanel(CorePanels.Console);
        Settle(OneFrame);
        Assert.Contains(Addresses(ConsoleLines().TakeLast(12)), address => !loop.Contains(address));
        Screenshots.Save(_window, $"427-derailed-{language}.png");

        // Step 12: Shift and a right click on the round handle, then a reset.
        CloseDrawers();
        Fit();
        var bend = Workbench.Layout.Wires.Single(wire => wire.Wire.Wire.Id == clockWire.Wire.Wire.Id).Wire.Wire.Bends[0];
        Assert.False(bend.Corner);
        ShiftRightClick(OnScreen(new PaintPoint(bend.XMils, bend.YMils)));
        Until(() => Workbench.Layout.Wires.Single(wire => wire.Wire.Wire.Id == clockWire.Wire.Wire.Id).Wire.Wire.Bends.Count == 0);
        Reset();
        OpenPanel(CorePanels.Console);
        Settle(OneFrame);
        Assert.Equal(loop.Order(), Addresses(ConsoleLines().TakeLast(12)).Order());
        _window.Close();
    }

    private static double Number(string text) => double.Parse(text.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);

    private static bool Ends(RetroComputer.Game.PlacedWire wire, string from, string to) => wire.From.Plugs[0].Hole == from && wire.To.Plugs[0].Hole == to;

    private LaidPart? Oscillator() => Workbench.Layout.Parts.SingleOrDefault(part => part.Part.Part.PartId == CrystalOscillator.Data.Id);

    private PaintPoint Hole(int board, string name) => Workbench.Layout.PointOf(CircuitPoint.AtHole(board, name))!.Value;

    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), _window)!.Value;
    }

    private void CloseDrawers()
    {
        _career.Drawers.Left.IsOpen = false;
        _career.Drawers.Right.IsOpen = false;
        _career.Drawers.Top.IsOpen = false;
        _career.Drawers.Bottom.IsOpen = false;
        Settle(OneFrame);
    }

    /// <summary>The parts in view, and room above them for a wire pulled a board away.</summary>
    private void Fit()
    {
        Workbench.ZoomToFitCommand.Execute(null);
        Workbench.ZoomOutCommand.Execute(null);
        Workbench.ZoomOutCommand.Execute(null);
        Render();
    }

    private void DragProbe(int pin, string hole)
    {
        var oscilloscope = Workbench.Layout.Part(OscilloscopeId)!;
        Drag(_window, OnScreen(oscilloscope.Pins[pin - 1]), OnScreen(Hole(FirstBoard, hole)));
        Until(() => Workbench.Layout.Part(OscilloscopeId)!.Part.Part.PlantedPins.Any(planted => planted.Pin == pin && planted.Hole == hole));
    }

    /// <summary>Shift and a right click on a wire, where it is the one the pointer takes.</summary>
    private void Remove(int id)
    {
        var samples = Workbench.Layout.Wires.Single(each => each.Wire.Wire.Id == id).Curve.Samples;
        var points = samples.Zip(samples.Skip(1))
            .SelectMany(pair => Enumerable.Range(0, 10).Select(step => new PaintPoint(
                pair.First.At.X + (pair.Second.At.X - pair.First.At.X) * step / 10, pair.First.At.Y + (pair.Second.At.Y - pair.First.At.Y) * step / 10)))
            .ToList();
        var at = points.FirstOrDefault(point => Workbench.Layout.ItemAt(point) is { IsWire: true } item && item.PlacedId == id);
        Assert.True(at != default, $"wire {id}: {samples.Count} samples from {samples[0].At} to {samples[^1].At}, there lies {Workbench.Layout.ItemAt(samples[samples.Count / 2].At)}");
        ShiftRightClick(OnScreen(at));
        Until(() => !Workbench.Layout.Wires.Any(each => each.Wire.Wire.Id == id));
    }

    private void Draw(string from, string to)
    {
        var before = Workbench.Layout.Wires.Count;
        Drag(_window, OnScreen(Hole(FirstBoard, from)), OnScreen(Hole(FirstBoard, to)));
        Until(() => Workbench.Layout.Wires.Count == before + 1);
    }

    private void ShiftRightClick(Point at)
    {
        _window.MouseDown(at, MouseButton.Right, RawInputModifiers.Shift);
        _window.MouseUp(at, MouseButton.Right, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
        Settle(OneFrame);
    }

    private void Power()
    {
        Click(_window, Find<ToggleButton>(_window, "PowerSwitch"));
        Settle(OneFrame);
    }

    private void Reset()
    {
        var button = Workbench.Layout.Part(ResetButton)!;
        Assert.True(Workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        // Short: at 1 MHz each tenth of a second is a hundred thousand cycles to run.
        Settle(OneFrame);
        Workbench.ReleaseControl();
        Settle(OneFrame);
    }

    private void OpenPanel(string id)
    {
        var (drawer, tab) = _window.GetVisualDescendants().OfType<DrawerView>()
            .Select(drawer => (drawer, Tab(drawer, id))).First(pair => pair.Item2 is not null);
        var model = (DrawerViewModel)drawer.DataContext!;
        if (!model.IsOpen || model.ActiveTab?.Id != id)
            Click(_window, tab!);
        Until(() => model.IsOpen);
        model.Resize(700);
        Settle(OneFrame);
    }

    private void Press(string button, string control, int value)
    {
        var face = _window.GetVisualDescendants().OfType<OscilloscopeView>().Single();
        Click(_window, Find<Button>(face, button));
        Until(() => Workbench.Layout.Part(OscilloscopeId)!.Part.ControlValues[Oscilloscope.Data.ControlIndex(control)] == value);
    }

    private IEnumerable<string> PanelTexts() =>
        _window.GetVisualDescendants().OfType<OscilloscopeView>().SelectMany(view => view.GetVisualDescendants().OfType<TextBlock>())
            .Where(text => text.IsEffectivelyVisible && text.Text is not null).Select(text => text.Text!);

    private string Measures() => PanelTexts().FirstOrDefault(text => text.StartsWith("CH1  ", StringComparison.Ordinal)) ?? "";

    private List<string> ConsoleLines() =>
        _window.GetVisualDescendants().OfType<ConsoleView>().Single().GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.Classes.Contains("line")).Select(text => text.Text!).ToList();

    /// <summary>The addresses, in hexadecimal, of the lines the sketch printed.</summary>
    private static HashSet<string> Addresses(IEnumerable<string> lines) =>
        lines.Where(line => !line.StartsWith('…')).Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[2]).ToHashSet();
}
