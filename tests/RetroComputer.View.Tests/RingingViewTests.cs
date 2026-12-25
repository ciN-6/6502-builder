using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Ringing in the real window, on the reference build of <em>Assembly</em> with the crystal oscillator wired to PHI2 through
/// 10 cm, then 30 cm, of wire: the oscilloscope, its probe on the processor's clock column, shows the signal falling back
/// after each rise, further with the longer wire.
/// </summary>
public sealed class RingingViewTests : IDisposable
{
    private const string CareerId = "assembly";
    private const int Board = 1, Clock = 4, ClockWire = 32, OscilloscopeId = 900, OscillatorId = 800;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaTheory]
    [InlineData(10, 4.95, 5.0)]
    [InlineData(30, 4.64, 4.67)]
    public void The_longer_the_clock_s_wire_the_further_the_signal_falls_back_on_the_oscilloscope(int centimetres, double atLeast, double atMost)
    {
        var data = new DataFolder(_folder);
        CopyReference(data, (int)Math.Round(centimetres * 1000 / 2.54));
        using var logic = new SteppedLogic(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Part(OscilloscopeId) is not null);
        career.Drawers.Left.IsOpen = false;
        career.Drawers.Right.IsOpen = false;

        var readings = new Readings();
        window.FrameLoop.Add(readings);
        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => readings.Captures >= 3);

        Assert.InRange(readings.Dip, atLeast, atMost);

        workbench.ZoomToFitCommand.Execute(null);
        // Fitting frames the parts only: further out, the longer wire's detour shows too.
        workbench.ZoomOutCommand.Execute(null);
        workbench.ZoomOutCommand.Execute(null);
        Render();
        Screenshots.Save(window, $"424-bench-{centimetres}cm.png");

        Click(window, Tab(Find<DrawerView>(window, "BottomDrawer"), CorePanels.OscilloscopeFace)!);
        Until(() => career.Drawers.Bottom.IsOpen && window.GetVisualDescendants().OfType<OscilloscopeView>().Any());
        career.Drawers.Bottom.Resize(700);
        Settle();
        Render();
        Screenshots.Save(window, $"424-ringing-{centimetres}cm.png");
    }

    private sealed class Readings : IFrameTarget
    {
        public double Captures { get; private set; }

        public double Dip { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            foreach (var part in snapshot.Topology.Parts)
            {
                if (part.Part.Id != OscilloscopeId) continue;
                Captures = snapshot.Readings[part.ReadingOffset + Oscilloscope.Reading.Offset("capture")];
                Dip = snapshot.Readings[part.ReadingOffset + Oscilloscope.Reading.Offset("ch1-dip")];
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }

    private static void CopyReference(DataFolder data, int mils)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!.AsObject();
        career["inventory"]!.AsArray().Add(new JsonObject { ["part"] = Oscilloscope.Data.Id, ["grade"] = "100-mhz", ["count"] = 1 });
        File.WriteAllText(data.CareerFile(CareerId), career.ToJsonString());

        var bench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        var parts = bench["parts"]!.AsArray();
        var wires = bench["wires"]!.AsArray();
        var controls = bench["controls"]!.AsArray();

        // The oscillator in the clock module's place.
        parts.Remove(parts.Single(part => (int)part!["id"]! == Clock));
        wires.Remove(wires.Single(wire => (int)wire!["id"]! == ClockWire));
        foreach (var control in controls.Where(control => (int)control!["part"]! == Clock).ToList())
            controls.Remove(control);
        parts.Add(new JsonObject
        {
            ["id"] = OscillatorId,
            ["part"] = CrystalOscillator.Data.Id,
            ["shape"] = ShapeFingerprint.Of(CrystalOscillator.Data),
            ["x"] = 3700,
            ["y"] = 800,
            ["pins"] = new JsonArray(Planted(14, "f38"), Planted(8, "f44"), Planted(1, "e38"), Planted(7, "e44")),
        });
        wires.Add(Wire(801, "g38", "bp40"));
        wires.Add(Wire(802, "a44", "bn40"));

        // OUT (column 44) to PHI2 (column 13), by a Bend far enough above the board to make the length asked for.
        var (fromX, fromY) = At("g44");
        var (toX, toY) = At("a13");
        var (middle, height) = (Math.Round((fromX + toX) / 2), (fromY + toY) / 2);
        double Through(double up) =>
            Math.Sqrt((middle - fromX) * (middle - fromX) + (height - up - fromY) * (height - up - fromY))
            + Math.Sqrt((middle - toX) * (middle - toX) + (height - up - toY) * (height - up - toY));
        var (low, high) = (0.0, (double)mils);
        for (var i = 0; i < 60; i++)
        {
            var half = (low + high) / 2;
            (low, high) = Through(half) < mils ? (half, high) : (low, half);
        }
        var clockWire = Wire(803, "g44", "a13");
        clockWire["bends"] = new JsonArray(new JsonObject { ["x"] = (int)middle, ["y"] = (int)Math.Round(height - low) });
        wires.Add(clockWire);

        // CH1 on PHI2's column; its ground 400 mils off, on a free column wired to ground, so that the probe adds nothing.
        wires.Add(Wire(804, "a9", "bn8"));
        parts.Add(new JsonObject
        {
            ["id"] = OscilloscopeId,
            ["part"] = Oscilloscope.Data.Id,
            ["grade"] = "100-mhz",
            ["shape"] = ShapeFingerprint.Of(Oscilloscope.Data, "100-mhz"),
            ["x"] = 7400,
            ["y"] = 0,
            ["pins"] = new JsonArray(Planted(1, "d13"), Planted(2, "d9")),
        });
        // 5 ns a division, 1 V a division with 0 V one division up, triggered at 2.5 V. A control the file leaves out is at 0.
        foreach (var (name, value) in new[]
        {
            ("timebase", 2), ("ch1-scale", 1), ("ch1-position", 10), ("ch1-shown", 1), ("ch2-shown", 0), ("trigger-level", 50), ("trigger-position", 20),
        })
            controls.Add(new JsonObject { ["part"] = OscilloscopeId, ["control"] = name, ["value"] = value });
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), bench.ToJsonString());

        static JsonObject Planted(int pin, string hole) => new() { ["pin"] = pin, ["holder"] = Board, ["hole"] = hole };

        static JsonObject Wire(int id, string from, string to) => new()
        {
            ["id"] = id,
            ["part"] = "core.wire",
            ["shape"] = "078fbfbd9be8ae49",
            ["from"] = End(from),
            ["to"] = End(to),
        };

        static JsonObject End(string hole) => new() { ["plugs"] = new JsonArray(new JsonObject { ["part"] = Board, ["hole"] = hole }) };

        static (double X, double Y) At(string name)
        {
            var hole = Breadboard.Data.HolesAt(null).Single(each => each.Name == name);
            return (hole.XMils, hole.YMils);
        }
    }
}
