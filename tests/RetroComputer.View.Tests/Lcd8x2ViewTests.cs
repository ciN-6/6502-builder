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
/// The 8×2 LCD in the real window, with the core mod and the real logic thread: the reference build of <em>A ROM full of
/// instructions</em>, its port B and three lines of port A wired to the LCD, its ROM holding a program that writes
/// <c>Hello,</c> on the first row and <c>world!</c> on the second, a potentiometer setting the ideal contrast, and the backlight
/// wired five ways: not at all, through 220 Ω, through 15 Ω, straight on 5 V, and burnt out in a career opened again. Each
/// state is captured at the zoom of a close look.
/// </summary>
public sealed class Lcd8x2ViewTests : IDisposable
{
    private const string CareerId = "rom-full-of-instructions";
    private const int Board = 93, ResetButton = 6, Lcd = 9001, Pot = 9002, BacklightResistor = 9003;

    /// <summary>The angle of the knob that makes the contrast 4.4 V.</summary>
    private const int IdealAngle = 42;

    private enum Backlight { Off, Ohms220, Ohms15, Overloaded, Burnt }

    private static string Program()
    {
        var lines = new List<string>
        {
            "  .org $8000", "reset:", "  lda #$ff", "  sta $6002", "  lda #$e0", "  sta $6003", "  lda #0", "  sta $6001",
        };
        void Send(int value, int register, int enable)
        {
            lines.AddRange([$"  lda #${value:X2}", "  sta $6000", $"  lda #${register:X2}", "  sta $6001", $"  lda #${register | enable:X2}", "  sta $6001", $"  lda #${register:X2}", "  sta $6001"]);
        }
        foreach (var instruction in new[] { 0x38, 0x0C, 0x06, 0x01 })
            Send(instruction, register: 0x00, enable: 0x80);
        foreach (var character in "Hello,")
            Send(character, register: 0x20, enable: 0x80);
        Send(0xC0, register: 0x00, enable: 0x80);
        foreach (var character in "world!")
            Send(character, register: 0x20, enable: 0x80);
        lines.AddRange(["done:", "  jmp done"]);
        return string.Join('\n', lines);
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly LcdRecorder _screen = new();

    public void Dispose()
    {
        _logic?.Dispose();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void Unwired_the_backlight_is_dull_olive_and_the_text_reads()
    {
        var (window, _) = Open(Backlight.Off);
        Assert.Equal(0, _screen.Brightness, 3);
        Capture(window, "issue-284-backlight-off.png");
        window.Close();
    }

    [AvaloniaFact]
    public void Through_220_ohms_the_backlight_is_barely_lighter()
    {
        var (window, _) = Open(Backlight.Ohms220);
        Until(() => _screen.Brightness > 0.05, seconds: 30);
        Assert.InRange(_screen.Brightness, 0.05, 0.12);
        Capture(window, "issue-284-backlight-220.png");
        window.Close();
    }

    [AvaloniaFact]
    public void Through_15_ohms_the_backlight_is_bright_yellow_green_with_a_slight_halo()
    {
        var (window, _) = Open(Backlight.Ohms15);
        Until(() => _screen.Brightness > 0.9, seconds: 30);
        Assert.Equal(0, _screen.Overload, 3);
        Capture(window, "issue-284-backlight-15.png");
        window.Close();
    }

    [AvaloniaFact]
    public void Past_its_limit_the_backlight_goes_almost_white_then_burns_out_with_its_announcement()
    {
        // Overloaded from the instant the power is on, it burns out some seconds later: stop at a frame that shows it well on its way.
        var (window, career) = Open(Backlight.Overloaded, run: false, stopAt: () => _screen.Overload is > 0.35 and < 0.6 && _screen.Brightness > 0.9);
        Assert.False(_screen.IsBurnt);
        Render();
        Screenshots.Save(window, "issue-284-backlight-overload.png");

        Until(() => career.Announcement.Text?.Text.EndsWith("burnt out: too much current", StringComparison.Ordinal) == true, seconds: 60);
        Assert.Equal("8×2 LCD backlight burnt out: too much current", career.Announcement.Text!.Text);
        Until(() => _screen is { IsBurnt: true, Brightness: 0 });

        // Still obeying: the program writes its two rows on the burnt module.
        Run(career.Workbench);
        Assert.True(_screen.IsBurnt);
        window.Close();
    }

    [AvaloniaFact]
    public void A_career_opened_with_a_burnt_backlight_shows_it_unlit_with_a_stain_and_the_text_still_there()
    {
        var (window, career) = Open(Backlight.Burnt);
        Until(() => _screen.IsBurnt);
        Assert.Equal(0, _screen.Brightness, 3);
        Assert.True(Find<ElectricalStateLayer>(window, "ElectricalState") is not null);
        Capture(window, "issue-284-backlight-burnt.png");

        Assert.True(career.Workbench.Layout.Part(Lcd)!.Part.IsBurnt);
        Assert.Equal(("Hello,", "world!"), (_screen.First, _screen.Second));
        window.Close();
    }

    /// <param name="backlight">How the backlight is wired.</param>
    /// <param name="run">Whether to reset the processor at once, so that the program writes its text.</param>
    /// <param name="stopAt">What to wait for after the power is switched on, when no program is run: the first snapshot by default.</param>
    private (MainWindow Window, CareerViewModel Career) Open(Backlight backlight, bool run = true, Func<bool>? stopAt = null)
    {
        var data = new DataFolder(_folder);
        Build(data, backlight);
        var logic = new SteppedLogic(data);
        _logic = logic;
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

        // The LCD up close, before anything runs.
        Click(window, Find<Button>(window, "ZoomToFitButton"));
        var lcd = workbench.Layout.Part(Lcd)!;
        var middle = lcd.Origin + new PaintPoint(Lcd8x2.Board.WidthMils / 2.0, Lcd8x2.Board.HeightMils / 2.0);
        var (x, y) = workbench.ToViewport(middle);
        workbench.ZoomAround(5, x, y);
        (x, y) = workbench.ToViewport(middle);
        var viewport = Find<Control>(window, "Viewport").Bounds;
        workbench.PanBy(viewport.Width / 2 - x, viewport.Height / 2 - y);

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        if (!run)
        {
            // Without a program yet, the processor stays in reset: left to itself from random contents it would drive the port at
            // random, against the module that drives its data lines back, and a chip in lasting conflict heats and burns out.
            Assert.True(workbench.PressControl(workbench.Layout.Part(ResetButton)!.Origin + PushButtonDrawing.ActuatorBounds.Centre));
            _holdingReset = true;
        }
        Until(stopAt ?? (() => _screen.SimulatedTime > 0), seconds: 60);
        if (run)
            Run(workbench);
        return (window, career);
    }

    /// <summary>Resets the processor: the program writes its two rows.</summary>
    private void Run(Presentation.Workbenches.WorkbenchViewModel workbench)
    {
        var button = workbench.Layout.Part(ResetButton)!;
        if (!_holdingReset)
            Assert.True(workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        _holdingReset = false;
        var pressedAt = _screen.SimulatedTime;
        Until(() => _screen.SimulatedTime > pressedAt + 300_000_000, seconds: 10);
        workbench.ReleaseControl();
        Until(() => _screen is { First: "Hello,", Second: "world!" }, seconds: 30);
    }

    private IDisposable? _logic;

    private bool _holdingReset;

    /// <summary>Lets every dot have the time to fade, then saves the frame for review.</summary>
    private static void Capture(MainWindow window, string name)
    {
        Settle(0.4);
        Screenshots.Save(window, name);
    }


    /// <summary>
    /// The reference build with an 8×2 LCD on port B and port A, a potentiometer on two wires at the ideal contrast, the hello
    /// program in its ROM and the backlight wired as the state says.
    /// </summary>
    private void Build(DataFolder data, Backlight backlight)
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
        workbench["controls"]!.AsArray().Add(new JsonObject { ["part"] = Pot, ["control"] = "angle", ["value"] = IdealAngle });
        var lcd = new JsonObject { ["id"] = Lcd, ["part"] = Lcd8x2.Data.Id, ["shape"] = ShapeFingerprint.Of(Lcd8x2.Data), ["x"] = 7000, ["y"] = -1500 };
        if (backlight == Backlight.Burnt)
            lcd["burnt"] = new JsonArray(Lcd8x2.Backlight);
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

        // The backlight: from the +5 V rail to A through a resistor, none, or two of 15 Ω in parallel, K to the ground.
        if (backlight != Backlight.Off)
        {
            var through = backlight switch { Backlight.Ohms220 => Resistor220.Data, Backlight.Burnt => null, _ => Resistor15.Data };
            if (backlight == Backlight.Burnt)
            {
                Wire(OnBoard("bp6"), OnLcd(Lcd8x2.Anode));
            }
            else
            {
                // Two 15 Ω in parallel make 7.5 Ω: with the 5 Ω inside, 96 mA, so that the overload lasts for seconds, not for
                // the few frames that 5 V straight on would give.
                var count = backlight == Backlight.Overloaded ? 2 : 1;
                for (var i = 0; i < count; i++)
                {
                    parts.Add(new JsonObject
                    {
                        ["id"] = BacklightResistor + i, ["part"] = through!.Id, ["shape"] = ShapeFingerprint.Of(through),
                        ["x"] = 0, ["y"] = 0, ["pins"] = new JsonArray(Pin(1, $"bp{6 + i}"), Pin(2, $"{"jhg"[i]}62")),
                    });
                }
                Wire(OnBoard("i62"), OnLcd(Lcd8x2.Anode));
            }
            Wire(OnBoard("bn6"), OnLcd(Lcd8x2.Cathode));
        }

        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());

        static JsonObject Pin(int pin, string hole) => new() { ["pin"] = pin, ["holder"] = Board, ["hole"] = hole };
    }

    /// <summary>What the LCD's reading and element say at the last frame.</summary>
    private sealed class LcdRecorder : IFrameTarget
    {
        public long SimulatedTime { get; private set; }

        public string First { get; private set; } = "";

        public string Second { get; private set; } = "";

        public double Brightness { get; private set; }

        public double Overload { get; private set; }

        public bool IsBurnt { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            SimulatedTime = snapshot.SimulatedTime;
            var part = snapshot.Topology.Parts.FirstOrDefault(each => each.Part.Id == Lcd);
            if (part is null)
                return;
            IsBurnt = part.IsBurnt;
            if (!snapshot.IsPowered || part.ReadingOffset + Lcd8x2.Reading.Size > snapshot.Readings.Length)
                return;
            var reading = snapshot.Readings.Slice(part.ReadingOffset, Lcd8x2.Reading.Size);
            var rows = new string[Lcd8x2.Rows];
            for (var row = 0; row < rows.Length; row++)
            {
                var text = new char[Lcd8x2.Columns];
                for (var cell = 0; cell < text.Length; cell++)
                    text[cell] = (char)reading[row * Lcd8x2.Columns + cell];
                rows[row] = new string(text).TrimEnd();
            }
            (First, Second) = (rows[0], rows[1]);
            Brightness = part.VisualOffset < snapshot.PartVisuals.Length ? snapshot.PartVisuals[part.VisualOffset] : 0;
            Overload = part.ElementOffset + Lcd8x2.Backlight < snapshot.Overloads.Length ? snapshot.Overloads[part.ElementOffset + Lcd8x2.Backlight] : 0;
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
