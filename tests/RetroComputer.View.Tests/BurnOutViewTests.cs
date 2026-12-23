using Avalonia.Controls.Primitives;
using System.Diagnostics;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// A part burning out in the real window, with the core mod and the real logic thread, on the reference build of <em>A ROM full of
/// instructions</em>: two of its LEDs go through 15 Ω instead of 220 Ω, so each takes 40 mA, past the 30 mA it stands. The LED shines too
/// bright, burns out in a cloud of smoke, and keeps its mark; a career opened with a burnt LED shows the mark and nothing else.
/// </summary>
public sealed class BurnOutViewTests : IDisposable
{
    private const string CareerId = "rom-full-of-instructions";
    private const int Button = 6, SecondBoard = 93, FirstLed = 400, SecondLed = 401, FirstResistor = 450, SecondResistor = 451;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly Recorder _received = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void An_LED_past_its_limit_shines_too_bright_burns_out_in_smoke_and_keeps_its_mark()
    {
        var data = new DataFolder(_folder);
        CopyReference(data, swapped: [FirstResistor, SecondResistor]);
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
        Assert.Null(career.Announcement.Text);

        // The LEDs up close.
        Click(window, Find<Button>(window, "ZoomToFitButton"));
        var middle = Hole(workbench, "g37");
        var (x, y) = workbench.ToViewport(middle);
        workbench.ZoomAround(4, x, y);
        (x, y) = workbench.ToViewport(middle);
        var viewport = Find<Control>(window, "Viewport").Bounds;
        workbench.PanBy(viewport.Width / 2 - x, viewport.Height / 2 - y);

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => _received.SimulatedTime > 0, seconds: 30);
        var button = workbench.Layout.Part(Button)!;
        Assert.True(workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        var pressedAt = _received.SimulatedTime;
        Until(() => _received.SimulatedTime > pressedAt + 300_000_000);
        workbench.ReleaseControl();

        // Overloaded, lit and not burnt yet: it shines too bright, a little more at each frame.
        Until(() => _received.Overload(FirstLed) is > 0.35 and < 0.9 && _received.Brightness(FirstLed) > 0.9, seconds: 60);
        Assert.False(_received.IsBurnt(FirstLed));
        Render();
        Screenshots.Save(window, "issue-281-overload.png");

        // Burnt out: announced at the top centre, in a cloud of smoke.
        Until(() => career.Announcement.Text?.Text.StartsWith("Burnt out:", StringComparison.Ordinal) == true, seconds: 60);
        Assert.Contains("too much current", career.Announcement.Text!.Text, StringComparison.Ordinal);
        Until(() => _received.IsBurnt(FirstLed) || _received.IsBurnt(SecondLed));
        Settle(0.9);
        Render();
        Screenshots.Save(window, "issue-281-smoke.png");

        // Smoke gone, the mark stays.
        Settle(BurnOutEffects.SmokeSeconds);
        Until(() => !career.Announcement.IsShown, seconds: 10);
        Render();
        Screenshots.Save(window, "issue-281-mark.png");
        Assert.True(_received.IsBurnt(FirstLed) || _received.IsBurnt(SecondLed));
        window.Close();
    }

    [AvaloniaFact]
    public void A_career_opened_with_a_burnt_LED_shows_its_mark_with_no_smoke_and_no_announcement()
    {
        var data = new DataFolder(_folder);
        CopyReference(data, burnt: [FirstLed]);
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
        Until(() => _received.IsBurnt(FirstLed));

        Click(window, Find<Button>(window, "ZoomToFitButton"));
        var middle = Hole(workbench, "g37");
        var (x, y) = workbench.ToViewport(middle);
        workbench.ZoomAround(4, x, y);
        (x, y) = workbench.ToViewport(middle);
        var viewport = Find<Control>(window, "Viewport").Bounds;
        workbench.PanBy(viewport.Width / 2 - x, viewport.Height / 2 - y);
        Settle(0.5);
        Render();
        Screenshots.Save(window, "issue-281-reloaded.png");

        Assert.Null(career.Announcement.Text);
        Assert.False(Find<ElectricalStateLayer>(window, "ElectricalState").IsAnimated);
        Assert.True(workbench.Layout.Part(FirstLed)!.Part.IsBurnt);
        Assert.False(workbench.Layout.Part(SecondLed)!.Part.IsBurnt);
        window.Close();
    }

    private static void Settle(double seconds)
    {
        var clock = Stopwatch.StartNew();
        Until(() => clock.Elapsed.TotalSeconds > seconds, seconds: seconds + 5);
    }

    private static PaintPoint Hole(Presentation.Workbenches.WorkbenchViewModel workbench, string name) =>
        workbench.Layout.Holes.Single(hole => hole.HolderId == SecondBoard && hole.Name == name).At;

    /// <summary>The reference build with some resistors of 220 Ω swapped for 15 Ω ones, and some LEDs burnt out.</summary>
    private static void CopyReference(DataFolder data, int[]? swapped = null, int[]? burnt = null)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        foreach (var part in workbench["parts"]!.AsArray().Select(part => part!.AsObject()))
        {
            var id = part["id"]!.GetValue<int>();
            if (swapped?.Contains(id) == true)
                part["part"] = Resistor15.Data.Id;
            if (burnt?.Contains(id) == true)
                part["burnt"] = new JsonArray(0);
        }

        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    /// <summary>What the last snapshot says of the LEDs: their brightness, their overload, whether they burnt out.</summary>
    private sealed class Recorder : IFrameTarget
    {
        private readonly Dictionary<int, (double Brightness, double Overload, bool Burnt)> _leds = [];

        public long SimulatedTime { get; private set; }

        public double Brightness(int id) => _leds.TryGetValue(id, out var led) ? led.Brightness : 0;

        public double Overload(int id) => _leds.TryGetValue(id, out var led) ? led.Overload : 0;

        public bool IsBurnt(int id) => _leds.TryGetValue(id, out var led) && led.Burnt;

        public void OnSnapshot(Snapshot snapshot)
        {
            SimulatedTime = snapshot.SimulatedTime;
            foreach (var part in snapshot.Topology.Parts)
            {
                if (part.Part.PartId != Led.Data.Id)
                    continue;
                var brightness = snapshot.IsPowered && part.VisualOffset < snapshot.PartVisuals.Length ? snapshot.PartVisuals[part.VisualOffset] : 0;
                var overload = snapshot.IsPowered && part.ElementOffset < snapshot.Overloads.Length ? snapshot.Overloads[part.ElementOffset] : 0;
                _leds[part.Part.Id] = (brightness, overload, part.IsBurnt);
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
