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
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The 8×1 LCD in the real window, with the core mod and the real logic thread: the reference build of <em>A ROM full of
/// instructions</em>, its port B and three lines of port A wired to the LCD, its ROM holding a program that writes
/// <c>Hello</c>, and a potentiometer on two wires setting the contrast. Turning the knob changes the screen at once.
/// </summary>
public sealed class LcdViewTests : IDisposable
{
    private const string CareerId = "rom-full-of-instructions";
    private const int Board = 93, Via = 94, ResetButton = 6, Lcd = 9001, Pot = 9002;

    /// <summary>
    /// The program, with no subroutine and no stack: the build has no RAM. The LCD is never busy for longer than the
    /// processor takes to reach the next write at 500 Hz, so it waits for nothing.
    /// </summary>
    private static string Program()
    {
        var lines = new List<string>
        {
            "  .org $8000", "reset:", "  lda #$ff", "  sta $6002", "  lda #$e0", "  sta $6003", "  lda #0", "  sta $6001",
        };
        void Send(int value, int register, int enable)
        {
            // The byte on port B, the register select on PA5, then E raised and lowered on PA7.
            lines.AddRange([$"  lda #${value:X2}", "  sta $6000", $"  lda #${register:X2}", "  sta $6001", $"  lda #${register | enable:X2}", "  sta $6001", $"  lda #${register:X2}", "  sta $6001"]);
        }
        foreach (var instruction in new[] { 0x30, 0x0E, 0x06, 0x01 })
            Send(instruction, register: 0x00, enable: 0x80);
        foreach (var character in "Hello")
            Send(character, register: 0x20, enable: 0x80);
        lines.AddRange(["done:", "  jmp done"]);
        return string.Join('\n', lines);
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly LcdRecorder _screen = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void Turning_the_knob_changes_the_screen_at_once_from_blank_to_dark_rectangles_with_text_in_between()
    {
        var data = new DataFolder(_folder);
        Build(data);
        using var logic = CurrentApp.StartLogicThread(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        window.FrameLoop.Add(_screen);

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1), seconds: 30);
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Part(ResetButton) is not null && workbench.Layout.Part(Lcd) is not null && workbench.Layout.Part(Pot) is not null);

        // Switched on and reset, the program runs at 500 Hz and writes the text.
        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Until(() => _screen.SimulatedTime > 0, seconds: 30);
        var button = workbench.Layout.Part(ResetButton)!;
        Assert.True(workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));

        var pressedAt = _screen.SimulatedTime;
        Until(() => _screen.SimulatedTime > pressedAt + 300_000_000, seconds: 10);
        workbench.ReleaseControl();
        Until(() => _screen.Text == "Hello", seconds: 30);
        Assert.True(_screen.DisplayOn);

        // The knob starts halfway, 140°: the contrast is far too low for the screen to show anything.
        Settle();
        Assert.True(_screen.Contrast < LcdContrast.BlankVolts + 0.5);

        var knob = workbench.Layout.Part(Pot)!.Origin + Potentiometer.KnobBounds.Centre;
        var angle = Potentiometer.InitialAngle;
        foreach (var (name, volts, target) in new[] { ("3_8", 3.8, 97), ("4_2", 4.2, 59), ("4_4", 4.4, 42), ("4_6", 4.6, 27), ("5_0", 5.0, 0) })
        {
            // A drag turns the knob one degree for every pixel, up or to the right being clockwise.
            Assert.True(workbench.PressControl(knob));
            workbench.DragControl(knob with { X = knob.X + (target - angle) / (workbench.Zoom * WorkbenchViewModelPixelsPerMil) });
            workbench.ReleaseControl();
            angle = target;
            Until(() => workbench.Layout.Part(Pot)!.Part.ControlValues[Potentiometer.Angle] == target);
            Until(() => Math.Abs(_screen.Contrast - volts) < 0.05, seconds: 10);
            Settle();

            // The whole build on screen, then the LCD up close.
            Click(window, Find<Button>(window, "ZoomToFitButton"));
            Settle(0.2);
            Screenshots.Save(window, $"issue-283-lcd-{name}v-fit.png");
            var lcd = workbench.Layout.Part(Lcd)!;
            var middle = lcd.Origin + new PaintPoint(Lcd8x1.Board.WidthMils / 2.0, Lcd8x1.Board.HeightMils / 2.0);
            var (x, y) = workbench.ToViewport(middle);
            workbench.ZoomAround(6, x, y);
            (x, y) = workbench.ToViewport(middle);
            var viewport = Find<Control>(window, "Viewport").Bounds;
            workbench.PanBy(viewport.Width / 2 - x, viewport.Height / 2 - y);
            Settle(0.2);
            Screenshots.Save(window, $"issue-283-lcd-{name}v-close.png");
        }

        // At the end of the knob's range the screen shows the rectangles of its one scanned line, text or no text.
        Assert.True(_screen.Contrast > 4.9);
        window.Close();
    }

    private const double WorkbenchViewModelPixelsPerMil = Presentation.Workbenches.WorkbenchViewModel.PixelsPerMil;

    /// <summary>Lets the frame loop run for a while, so that every dot has had the time to fade.</summary>
    private static void Settle(double seconds = 0.4)
    {
        var clock = Stopwatch.StartNew();
        Until(() => clock.Elapsed.TotalSeconds > seconds, seconds: seconds + 5);
    }

    /// <summary>The reference build with an LCD on port B and port A, a potentiometer on two wires, and the hello program in its ROM.</summary>
    private void Build(DataFolder data)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        var parts = workbench["parts"]!.AsArray();
        var wires = workbench["wires"]!.AsArray();

        // The program, at the start of the ROM, with the reset vector at its end.
        var result = W65C02S.Assembler.Assemble(Program());
        Assert.Empty(result.Errors);
        var rom = new byte[32768];
        Array.Fill(rom, (byte)0xEA);
        result.Bytes.ToArray().CopyTo(rom, result.Origin - 0x8000);
        rom[0x7FFC] = 0x00;
        rom[0x7FFD] = 0x80;
        parts.Single(part => part!["part"]!.GetValue<string>() == "core.at28c256")!["content"] = Convert.ToBase64String(rom);

        // The LEDs and their resistors come off port B: the LCD reads its lines, and eight LEDs would hold them low.
        foreach (var part in parts.Where(part => part!["part"]!.GetValue<string>() is "core.led" or "core.resistor-220").ToList())
            parts.Remove(part);

        // A clock fast enough that the program is done in a second or two.
        var clock = parts.Single(part => part!["part"]!.GetValue<string>() == "core.clock-module")!;
        clock["grade"] = "fast";
        workbench["controls"]!.AsArray().Single(control => control!["part"]!.GetValue<int>() == clock["id"]!.GetValue<int>())!["value"] = 8;

        var used = new HashSet<string>();
        foreach (var part in parts)
        {
            foreach (var pin in part!["pins"]?.AsArray() ?? [])
            {
                if (pin!["holder"]!.GetValue<int>() == Board)
                    used.Add(pin["hole"]!.GetValue<string>());
            }
        }
        foreach (var wire in wires)
        {
            foreach (var end in new[] { "from", "to" })
            {
                foreach (var plug in wire![end]!["plugs"]!.AsArray())
                {
                    if (plug!["part"]!.GetValue<int>() == Board)
                        used.Add(plug["hole"]!.GetValue<string>());
                }
            }
        }

        // The pot, on the board's last free columns: its end 1, its wiper one row up, its end 3.
        var potOrigin = Breadboard.Data.Holes.Single(hole => hole.Name == "h59");
        var pot = new JsonObject
        {
            ["id"] = Pot, ["part"] = Potentiometer.Data.Id, ["shape"] = ShapeFingerprint.Of(Potentiometer.Data), ["x"] = potOrigin.XMils, ["y"] = potOrigin.YMils + 2500,
            ["pins"] = new JsonArray(
                Pin(1, "h59"), Pin(2, "g60"), Pin(3, "h61")),
        };
        parts.Add(pot);
        foreach (var hole in new[] { "h59", "g60", "h61" })
            used.Add(hole);
        workbench["controls"]!.AsArray().Add(new JsonObject { ["part"] = Pot, ["control"] = "angle", ["value"] = Potentiometer.InitialAngle });
        var lcd = new JsonObject { ["id"] = Lcd, ["part"] = Lcd8x1.Data.Id, ["shape"] = ShapeFingerprint.Of(Lcd8x1.Data), ["x"] = 7000, ["y"] = -1500 };
        parts.Add(lcd);

        var wireShape = wires[0]!["shape"]!.GetValue<string>();
        var nextWire = 9100;
        void Wire(JsonObject from, JsonObject to) =>
            wires.Add(new JsonObject
            {
                ["id"] = nextWire++, ["part"] = "core.wire", ["shape"] = wireShape,
                ["from"] = new JsonObject { ["plugs"] = new JsonArray(from) },
                ["to"] = new JsonObject { ["plugs"] = new JsonArray(to) },
            });
        JsonObject OnBoard(string hole) => new() { ["part"] = Board, ["hole"] = hole };
        JsonObject OnLcd(int pin) => new() { ["part"] = Lcd, ["pin"] = pin };

        // A free hole in the strip of a hole: its column, on its side of the groove.
        string Free(string hole)
        {
            var rows = hole[0] <= 'e' ? "abcde" : "fghij";
            var column = hole[1..];
            foreach (var row in rows)
            {
                var candidate = $"{row}{column}";
                if (used.Add(candidate))
                    return candidate;
            }
            throw new InvalidOperationException($"No free hole in the strip of {hole}.");
        }

        // The 65C22's pins: PB0 to PB7 are 10 to 17, PA5 to PA7 are 7 to 9.
        var via = parts.Single(part => part!["part"]!.GetValue<string>() == "core.w65c22")!["pins"]!.AsArray();
        string ViaHole(int pin) => via.Single(each => each!["pin"]!.GetValue<int>() == pin)!["hole"]!.GetValue<string>();
        for (var bit = 0; bit < 8; bit++)
            Wire(OnBoard(Free(ViaHole(W65C22.PortBPins[bit]))), OnLcd(St7066U.Db0 + bit));
        Wire(OnBoard(Free(ViaHole(W65C22.PortAPins[5]))), OnLcd(St7066U.Rs));
        Wire(OnBoard(Free(ViaHole(W65C22.PortAPins[6]))), OnLcd(St7066U.ReadWrite));
        Wire(OnBoard(Free(ViaHole(W65C22.PortAPins[7]))), OnLcd(St7066U.Enable));

        // Supply: the rails of the LED board, which the reference build powers. The pot on two wires: its end 1 to the ground,
        // its wiper to V0, its end 3 alone.
        Wire(OnBoard("bn3"), OnLcd(St7066U.Vss));
        Wire(OnBoard("bp3"), OnLcd(St7066U.Vdd));
        Wire(OnBoard(Free("h59")), OnBoard("bn5"));
        Wire(OnBoard(Free("g60")), OnLcd(St7066U.V0));

        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());

        static JsonObject Pin(int pin, string hole) => new() { ["pin"] = pin, ["holder"] = Board, ["hole"] = hole };
    }

    /// <summary>What the LCD's reading holds at the last frame.</summary>
    private sealed class LcdRecorder : IFrameTarget
    {
        public long SimulatedTime { get; private set; }

        public string Text { get; private set; } = "";

        public bool DisplayOn { get; private set; }

        public double Contrast { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            SimulatedTime = snapshot.SimulatedTime;
            var part = snapshot.Topology.Parts.FirstOrDefault(each => each.Part.Id == Lcd);
            if (part is null || !snapshot.IsPowered || part.ReadingOffset + Lcd8x1.Reading.Size > snapshot.Readings.Length)
                return;
            var reading = snapshot.Readings.Slice(part.ReadingOffset, Lcd8x1.Reading.Size);
            var text = new char[Lcd8x1.Columns];
            for (var cell = 0; cell < text.Length; cell++)
                text[cell] = (char)reading[cell];
            Text = new string(text).TrimEnd();
            DisplayOn = reading[Lcd8x1.Reading.Offset("on")] != 0;
            Contrast = reading[Lcd8x1.Reading.Offset("contrast")];
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
