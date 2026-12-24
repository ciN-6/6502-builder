using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// A chip burning out from a short circuit in the real window, with the core mod and the stepped logic, on the reference build of
/// <em>A ROM full of instructions</em> with the processor's address lines tied together and to the minus rail: the chip reddens as it
/// heats, burns out in a cloud of smoke with an announcement naming it and the cause, and keeps its mark. A career opened with a
/// burnt chip shows the mark and nothing else, and switching the power off takes the redness away.
/// </summary>
public sealed class ChipBurnOutViewTests : IDisposable
{
    private const string CareerId = "rom-full-of-instructions";
    private const string WireShape = "078fbfbd9be8ae49";
    private const int Cpu = 3, MainBoard = 1;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly Recorder _received = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void A_chip_in_conflict_reddens_burns_out_in_smoke_with_an_announcement_and_keeps_its_mark()
    {
        var (window, workbench, career, logic) = Open(burnt: false, ("j18", "j19"), ("j20", "bn40"));
        using var _ = logic;
        CloseUpOnCpu(window, workbench);

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));

        // Heating: red over its body, more as it goes, with no message.
        Until(() => _received.Heat is > 0.35f and < 0.9f, seconds: 120);
        Assert.Null(career.Announcement.Text);
        Render();
        Screenshots.Save(window, "issue-390-reddening.png");

        // Burnt out: smoke, and an announcement naming the part and the cause.
        Until(() => _received.Burnt, seconds: 120);
        Until(() => career.Announcement.Text is not null, seconds: 30);
        Assert.Contains("short circuit", career.Announcement.Text!.Text, StringComparison.Ordinal);
        Assert.StartsWith("Burnt out:", career.Announcement.Text.Text, StringComparison.Ordinal);
        Settle(0.9);
        Render();
        Screenshots.Save(window, "issue-390-smoke.png");

        // Smoke gone, no longer red, the mark stays.
        Settle(BurnOutEffects.SmokeSeconds);
        Render();
        Screenshots.Save(window, "issue-390-mark.png");
        Assert.True(workbench.Layout.Part(Cpu)!.Part.IsBurnt);
        window.Close();
    }

    [AvaloniaFact]
    public void The_redness_goes_with_the_power()
    {
        var (window, workbench, _, logic) = Open(burnt: false, ("j18", "j19"), ("j20", "bn40"));
        using var _ = logic;

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => _received.Heat > 0.1f, seconds: 120);
        Click(window, Find<ToggleButton>(window, "PowerSwitch"));

        Until(() => _received.Heat == 0 && !_received.Powered);
        window.Close();
    }

    [AvaloniaFact]
    public void A_career_opened_with_a_burnt_chip_shows_its_mark_with_no_smoke_and_no_announcement()
    {
        var (window, workbench, career, logic) = Open(burnt: true);
        using var _ = logic;
        CloseUpOnCpu(window, workbench);
        Settle(0.5);
        Render();
        Screenshots.Save(window, "issue-390-reloaded.png");

        Assert.Null(career.Announcement.Text);
        Assert.False(Find<ElectricalStateLayer>(window, "ElectricalState").IsAnimated);
        Assert.True(workbench.Layout.Part(Cpu)!.Part.IsWholeBurnt);
        window.Close();
    }

    private static void CloseUpOnCpu(MainWindow window, WorkbenchViewModel workbench)
    {
        Click(window, Find<Button>(window, "ZoomToFitButton"));
        var middle = workbench.Layout.Part(Cpu)!.Bounds.Centre;
        var (x, y) = workbench.ToViewport(middle);
        workbench.ZoomAround(3, x, y);
        (x, y) = workbench.ToViewport(middle);
        var viewport = Find<Control>(window, "Viewport").Bounds;
        workbench.PanBy(viewport.Width / 2 - x, viewport.Height / 2 - y);
    }

    private (MainWindow Window, WorkbenchViewModel Workbench, CareerViewModel Career, SteppedLogic Logic) Open(bool burnt, params (string From, string To)[] wires)
    {
        var data = new DataFolder(_folder);
        CopyReference(data, burnt, wires);
        // A seed of the test's own: how fast the processor heats depends on the noise it powers up with.
        var logic = new SteppedLogic(data, newSeed: () => 7);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        window.FrameLoop.Add(_received);

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Wires.Count > 100);
        Assert.Null(career.Announcement.Text);
        return (window, workbench, career, logic);
    }

    private static void CopyReference(DataFolder data, bool burnt, params (string From, string To)[] wires)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        var array = workbench["wires"]!.AsArray();
        var id = 600;
        foreach (var (from, to) in wires)
        {
            array.Add(new JsonObject
            {
                ["id"] = id++,
                ["part"] = "core.wire",
                ["shape"] = WireShape,
                ["from"] = new JsonObject { ["plugs"] = new JsonArray(new JsonObject { ["part"] = MainBoard, ["hole"] = from }) },
                ["to"] = new JsonObject { ["plugs"] = new JsonArray(new JsonObject { ["part"] = MainBoard, ["hole"] = to }) },
            });
        }

        // The reference build lays the EEPROM over the processor's body: take it off, so that the captures show the processor alone.
        var parts = workbench["parts"]!.AsArray();
        foreach (var eeprom in parts.Where(part => part!["id"]!.GetValue<int>() == 90).ToList())
            parts.Remove(eeprom);

        if (burnt)
        {
            foreach (var part in workbench["parts"]!.AsArray().Select(part => part!.AsObject()))
            {
                if (part["id"]!.GetValue<int>() == Cpu)
                    part["burnt"] = new JsonArray(RetroComputer.Game.Build.WholeBurnElement);
            }
        }

        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    /// <summary>What the last snapshot says of the processor: its Heat, whether it burnt out, whether the power is on.</summary>
    private sealed class Recorder : IFrameTarget
    {
        public float Heat { get; private set; }

        public bool Burnt { get; private set; }

        public bool Powered { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            Powered = snapshot.IsPowered;
            for (var p = 0; p < snapshot.Topology.Parts.Length; p++)
            {
                if (snapshot.Topology.Parts[p].Part.Id != Cpu)
                    continue;
                Heat = snapshot.Heats[p];
                Burnt = snapshot.Topology.Parts[p].IsWholeBurnt;
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
