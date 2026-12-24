using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Short circuits in the real window, with the core mod and the stepped logic, on the reference build of <em>A ROM full of
/// instructions</em> with two wires added: two address lines of the processor tied together, and a third tied to the minus rail. The
/// pins in conflict flash red and nothing is written; once the power is off and the flash has run out nothing is left.
/// </summary>
public sealed class ShortCircuitViewTests : IDisposable
{
    private const string CareerId = "rom-full-of-instructions";
    private const string WireShape = "078fbfbd9be8ae49";
    private const int Cpu = 3, MainBoard = 1, PowerModule = 2;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly Recorder _received = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void The_pins_on_both_sides_of_a_conflict_are_flagged_and_the_flash_is_gone_once_the_power_is_off()
    {
        var (window, workbench, layer, logic) = Open(("j18", "j19"), ("j20", "bn40"));
        using var _ = logic;

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => layer.IsFlashing, seconds: 30);

        // Both sides: the two tied address lines, and the line tied to the minus rail with the power module's pin the other way.
        Until(() => _received.EverInConflict.IsSupersetOf([(Cpu, 9), (Cpu, 10), (Cpu, 11)]), seconds: 60);
        Assert.DoesNotContain((Cpu, 12), _received.EverInConflict);

        // Switched off: the flashes go with the power, nothing is left.
        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => !layer.IsFlashing);
        Assert.False(layer.IsFlashing);
        window.Close();
    }

    [AvaloniaFact]
    public void A_conflict_that_lasts_flashes_the_pins_of_both_rails_and_leaves_nothing_once_it_is_over()
    {
        // The power module's two outputs, tied: a conflict that goes on, so the flash is on at any time the screenshot is taken.
        var (window, workbench, layer, logic) = Open(("bp40", "bn40"));
        using var _ = logic;

        var module = workbench.Layout.Part(PowerModule)!;
        var (x, y) = workbench.ToViewport(module.Pins[0]);
        workbench.ZoomAround(5, x, y);
        (x, y) = workbench.ToViewport(module.Pins[0]);
        var viewport = Find<Control>(window, "Viewport").Bounds;
        workbench.PanBy(viewport.Width / 2 - x, viewport.Height / 2 - y);

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => _received.InConflict.Contains((PowerModule, 1)) && _received.InConflict.Contains((PowerModule, 2)), seconds: 30);
        Until(() => layer.IsFlashing);
        // The capture takes seconds of the view's clock without a snapshot: hold the flash for longer than that, for this shot only.
        layer.FlashSeconds = 60;
        Render();
        Screenshots.Save(window, "issue-273-flash.png");
        Assert.True(layer.IsFlashing);
        layer.FlashSeconds = ShortCircuitFlashes.FlashSeconds;

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => !layer.IsFlashing);
        Settle(ShortCircuitFlashes.FlashSeconds + 0.2);
        Render();
        Screenshots.Save(window, "issue-273-after.png");
        Assert.False(layer.IsFlashing);
        window.Close();
    }

    private (MainWindow Window, WorkbenchViewModel Workbench, ElectricalStateLayer Layer, SteppedLogic Logic) Open(params (string From, string To)[] wires)
    {
        var data = new DataFolder(_folder);
        CopyReference(data, wires);
        var logic = new SteppedLogic(data);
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
        var layer = Find<ElectricalStateLayer>(window, "ElectricalState");
        Assert.False(layer.IsFlashing);
        Click(window, Find<Button>(window, "ZoomToFitButton"));
        return (window, workbench, layer, logic);
    }

    /// <summary>The reference build with wires added between pairs of holes of the main board.</summary>
    private static void CopyReferenceWires(JsonObject workbench, params (string From, string To)[] wires)
    {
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
    }

    private static void CopyReference(DataFolder data, params (string From, string To)[] wires)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        CopyReferenceWires(workbench, wires);
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    /// <summary>The pins in conflict the last snapshot tells, and every pin it ever told.</summary>
    private sealed class Recorder : IFrameTarget
    {
        public HashSet<(int PlacedId, int Pin)> InConflict { get; } = [];

        public HashSet<(int PlacedId, int Pin)> EverInConflict { get; } = [];

        public void OnSnapshot(Snapshot snapshot)
        {
            InConflict.Clear();
            foreach (var part in snapshot.Topology.Parts)
            {
                for (var pin = 1; pin <= part.NetOfPin.Length; pin++)
                {
                    if (part.PinOffset + pin - 1 < snapshot.PinConflicts.Length && snapshot.PinConflicts[part.PinOffset + pin - 1])
                        EverInConflict.Add((part.Part.Id, pin));
                    if (part.PinOffset + pin - 1 < snapshot.PinConflicts.Length && snapshot.PinConflicts[part.PinOffset + pin - 1])
                        InConflict.Add((part.Part.Id, pin));
                }
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
