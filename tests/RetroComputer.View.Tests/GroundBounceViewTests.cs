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
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Ground bounce in the real window, on the reference build of <em>Hello, world! on one line</em>: port B goes from
/// <c>$00</c> to <c>$FF</c> once, the oscilloscope catches it with CH2 on PB7 and shows the spike on E with CH1, without and
/// with a Capaciteur beside the 65C22.
/// </summary>
public sealed class GroundBounceViewTests : IDisposable
{
    private const string CareerId = "hello-one-line";
    private const int Board = 93, Via = 94, Clock = 4, ResetButton = 6, Rom = 90, Lcd = 600, OscilloscopeId = 900, CapacitorId = 901;

    private const string Program = """
        PORTB = $6000
        PORTA = $6001
        DDRB  = $6002
        DDRA  = $6003

          .org $8000

        reset:
          lda #%11111111
          sta DDRB
          lda #%11100000
          sta DDRA
          lda #0
          sta PORTB
          lda #$FF
          sta PORTB
        loop:
          jmp loop

          .org $fffc
          .word reset
          .word $0000
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_spike_on_E_shows_on_the_oscilloscope_smaller_with_a_capacitor(bool capacitor)
    {
        var data = new DataFolder(_folder);
        CopyReference(data, capacitor);
        using var logic = new SteppedLogic(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Part(Clock) is not null);
        career.Drawers.Left.IsOpen = false;
        career.Drawers.Right.IsOpen = false;

        var readings = new Readings();
        window.FrameLoop.Add(readings);
        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        var button = workbench.Layout.Part(ResetButton)!;
        Assert.True(workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        var started = readings.Frames;
        Until(() => readings.Frames > started + 20);
        workbench.ReleaseControl();
        Until(() => readings.Captures >= 1);
        Render();

        // At 100 MHz the 10 ns pulse of 1.9 V shows a little short of it.
        if (capacitor)
            Assert.InRange(readings.Highest, 0.2, 0.5);
        else
            Assert.InRange(readings.Highest, 1.6, 1.8);

        var name = capacitor ? "with" : "without";
        workbench.ZoomToFitCommand.Execute(null);
        Render();
        Screenshots.Save(window, $"423-bench-{name}-capacitor.png");

        var oscilloscope = workbench.Layout.Part(OscilloscopeId)!;
        var (x, y) = workbench.ToViewport(oscilloscope.Bounds.Centre);
        workbench.ZoomAround(5, x, y);
        workbench.PanBy(0, -140);
        Render();
        Screenshots.Save(window, $"423-spike-{name}-capacitor.png");

        if (!capacitor) return;
        workbench.ZoomToFitCommand.Execute(null);
        Render();
        (x, y) = workbench.ToViewport(workbench.Layout.Part(CapacitorId)!.Bounds.Centre);
        workbench.ZoomAround(7, x, y);
        Render();
        Screenshots.Save(window, "423-capacitor-beside-the-65c22.png");
    }

    private sealed class Readings : IFrameTarget
    {
        public int Frames { get; private set; }

        public double Captures { get; private set; }

        public double Highest { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            Frames++;
            foreach (var part in snapshot.Topology.Parts)
            {
                if (part.Part.Id != OscilloscopeId) continue;
                Captures = snapshot.Readings[part.ReadingOffset + Oscilloscope.Reading.Offset("capture")];
                Highest = snapshot.Readings[part.ReadingOffset + Oscilloscope.Reading.Offset("ch1-highest")];
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }

    private static void CopyReference(DataFolder data, bool capacitor)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!.AsObject();
        career["inventory"]!.AsArray().Add(new JsonObject { ["part"] = Oscilloscope.Data.Id, ["grade"] = "100-mhz", ["count"] = 1 });
        File.WriteAllText(data.CareerFile(CareerId), career.ToJsonString());

        var bench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        var parts = bench["parts"]!.AsArray();
        var controls = bench["controls"]!.AsArray();
        JsonNode Part(int id) => parts.Single(part => (int)part!["id"]! == id)!;
        Part(Rom)["content"] = Convert.ToBase64String(W65C02SBytes());
        Part(Rom)["source"] = Program;
        Part(Clock)["grade"] = ClockModule.Fast;
        controls.Single(control => (int)control!["part"]! == Clock && (string)control["control"]! == "frequency")!["value"] = 8;

        // CH1 on E, which PA7 holds at 0 (column 18); CH2 on PB7 (column 26); each ground on the rail just below.
        parts.Add(new JsonObject
        {
            ["id"] = OscilloscopeId,
            ["part"] = Oscilloscope.Data.Id,
            ["grade"] = "100-mhz",
            ["shape"] = ShapeFingerprint.Of(Oscilloscope.Data, "100-mhz"),
            ["x"] = 7400,
            ["y"] = 2600,
            ["pins"] = new JsonArray(Planted(1, "h18"), Planted(2, "bn16"), Planted(3, "h26"), Planted(4, "bn22")),
        });
        foreach (var (name, value) in new[]
        {
            ("timebase", 3), ("ch1-scale", 1), ("ch2-scale", 2), ("trigger-source", 1), ("trigger-mode", Oscilloscope.Single),
            ("ch1-position", 50), ("ch2-position", 5), ("trigger-level", 70),
        })
            controls.Add(new JsonObject { ["part"] = OscilloscopeId, ["control"] = name, ["value"] = value });

        if (capacitor)
        {
            parts.Add(new JsonObject
            {
                ["id"] = CapacitorId,
                ["part"] = Capacitor.Data.Id,
                ["shape"] = ShapeFingerprint.Of(Capacitor.Data),
                ["x"] = 0,
                ["y"] = 0,
                ["pins"] = new JsonArray(Planted(1, "h31"), Planted(2, "h33")),
            });
            bench["wires"]!.AsArray().Add(Wire(902, "j31", "bp31"));
            bench["wires"]!.AsArray().Add(Wire(903, "j33", "bn33"));
        }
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
    }

    private static byte[] W65C02SBytes()
    {
        var result = Mods.Core.Cpu.W65C02S.Assembler.Assemble(Program);
        Assert.Empty(result.Errors);
        var image = new byte[At28C256.Data.Content!.Size];
        Array.Fill(image, (byte)0xEA);
        result.Bytes.ToArray().CopyTo(image, result.Origin & (image.Length - 1));
        return image;
    }
}
