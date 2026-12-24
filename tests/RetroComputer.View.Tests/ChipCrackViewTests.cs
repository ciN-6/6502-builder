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
/// A damaged chip in the real window, with the core mod and the stepped logic, on the reference build of <em>A ROM full of
/// instructions</em>: a career opened with the processor damaged at each step shows a crack that grows with it, no announcement
/// and no text; a processor heated by a short circuit goes up a step with nothing said, and keeps its crack when the power is cut.
/// </summary>
public sealed class ChipCrackViewTests : IDisposable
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

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_career_opened_with_a_damaged_chip_shows_a_crack_that_grows_with_its_step_and_says_nothing(int step)
    {
        var (window, workbench, career, logic) = Open(damage: step);
        using var _ = logic;
        CloseUpOnCpu(window, workbench);
        Settle(0.5);
        Render();
        Screenshots.Save(window, $"issue-391-crack-{step}.png");

        Assert.Equal(step, workbench.Layout.Part(Cpu)!.Part.DamageStep);
        Assert.False(workbench.Layout.Part(Cpu)!.Part.IsBurnt);
        Assert.Null(career.Announcement.Text);
        Assert.False(Find<ElectricalStateLayer>(window, "ElectricalState").IsAnimated);
        window.Close();
    }

    [AvaloniaFact]
    public void A_chip_heated_by_a_short_circuit_goes_up_a_step_with_nothing_said_and_keeps_its_crack_with_the_power_off()
    {
        var (window, workbench, career, logic) = Open(damage: 0, ("j18", "j19"), ("j20", "bn40"));
        using var _ = logic;
        CloseUpOnCpu(window, workbench);

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => _received.Damage >= 1, seconds: 120);
        Assert.True(_received.Damage >= 1, $"heat {_received.Heat} damage {_received.Damage}");

        Assert.Null(career.Announcement.Text);
        Assert.Equal(_received.Damage, workbench.Layout.Part(Cpu)!.Part.DamageStep);
        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => _received.Heat == 0 && !_received.Powered);
        Assert.True(workbench.Layout.Part(Cpu)!.Part.DamageStep >= 1);
        Assert.Null(career.Announcement.Text);
        window.Close();
    }

    private static void CloseUpOnCpu(MainWindow window, WorkbenchViewModel workbench)
    {
        Click(window, Find<Button>(window, "ZoomToFitButton"));
        var middle = workbench.Layout.Part(Cpu)!.Bounds.Centre;
        var (x, y) = workbench.ToViewport(middle);
        workbench.ZoomAround(6, x, y);
        (x, y) = workbench.ToViewport(middle);
        var viewport = Find<Control>(window, "Viewport").Bounds;
        workbench.PanBy(viewport.Width / 2 - x, viewport.Height / 2 - y);
    }

    private (MainWindow Window, WorkbenchViewModel Workbench, CareerViewModel Career, SteppedLogic Logic) Open(int damage, params (string From, string To)[] wires)
    {
        var data = new DataFolder(_folder);
        CopyReference(data, damage, wires);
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

    private static void CopyReference(DataFolder data, int damage, params (string From, string To)[] wires)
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

        if (damage > 0)
        {
            foreach (var part in workbench["parts"]!.AsArray().Select(part => part!.AsObject()))
            {
                if (part["id"]!.GetValue<int>() == Cpu)
                    part["damage"] = damage;
            }
        }

        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    /// <summary>What the last snapshot says of the processor: its Heat, its step of damage, whether the power is on.</summary>
    private sealed class Recorder : IFrameTarget
    {
        public float Heat { get; private set; }

        public int Damage { get; private set; }

        public bool Powered { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            Powered = snapshot.IsPowered;
            for (var p = 0; p < snapshot.Topology.Parts.Length; p++)
            {
                if (snapshot.Topology.Parts[p].Part.Id != Cpu)
                    continue;
                Heat = snapshot.Heats[p];
                Damage = snapshot.Topology.Parts[p].DamageStep;
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
