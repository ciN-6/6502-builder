using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The front of the <see cref="Oscilloscope"/> on the workbench: its screen with the two traces and what it measures, its
/// buttons with what each is set to, and the two sockets its probes' leads come out of, their ends resting under them until
/// they are planted. A click on it selects it.
/// </summary>
public sealed class OscilloscopeDrawing : IPartDrawing
{
    private const int Width = 4400, Height = 2600;

    /// <summary>The screen, and the size of one of its divisions.</summary>
    public static readonly PaintRectangle Screen = new(150, 150, 2500, 1600);

    private const double Across = 250, Up = 200;

    private static readonly PaintColor Cabinet = new(0x5A, 0x60, 0x66);
    private static readonly PaintColor CabinetEdge = new(0x33, 0x37, 0x3C);
    private static readonly PaintColor Glass = new(0x0C, 0x14, 0x10);
    private static readonly PaintColor Grid = new(0x2C, 0x46, 0x3A);
    private static readonly PaintColor Axis = new(0x45, 0x6A, 0x58);
    private static readonly PaintColor Ink = new(0xEC, 0xEC, 0xE4);
    private static readonly PaintColor Button = new(0x26, 0x28, 0x2C);
    private static readonly PaintColor Metal = new(0xB8, 0xBC, 0xC2);
    private static readonly PaintColor Marker = new(0xF0, 0xA0, 0x40);

    /// <summary>The colour of each channel, its probe's: of its trace and its socket.</summary>
    public static readonly PaintColor Channel1 = ProbeData.ColourOf(0), Channel2 = ProbeData.ColourOf(1);

    /// <summary>The case and where each probe's end rests while planted nowhere: under its socket.</summary>
    public static HeaderPackage Case { get; } = new(Width, Height,
    [
        new PinHeader(300, 2400, HeaderDirection.Across, [Oscilloscope.Tip1]),
        new PinHeader(700, 2400, HeaderDirection.Across, [Oscilloscope.Ground1]),
        new PinHeader(1400, 2400, HeaderDirection.Across, [Oscilloscope.Tip2]),
        new PinHeader(1800, 2400, HeaderDirection.Across, [Oscilloscope.Ground2]),
    ]);

    /// <summary>The middle of each channel's socket.</summary>
    public static readonly PaintPoint Socket1 = new(500, 2120), Socket2 = new(1600, 2120);

    /// <summary>Where each control is on the front; those with none are set elsewhere.</summary>
    private static readonly PaintRectangle
        TimeBaseAt = Cell(0, 0), ArmAt = Cell(1, 0), Scale1At = Cell(0, 1), Scale2At = Cell(1, 1),
        SourceAt = Cell(0, 2), EdgeAt = Cell(1, 2), ModeAt = Cell(0, 3), LevelAt = Cell(1, 3);

    private static PaintRectangle Cell(int column, int row) => new(2850 + column * 750, 260 + row * 560, 650, 320);

    /// <summary>The controls, in the order <see cref="Oscilloscope"/> numbers them.</summary>
    public static IReadOnlyList<ControlData> Controls() =>
    [
        Selector("timebase", TimeBaseAt, 18,
            "1ns", "2ns", "5ns", "10ns", "20ns", "50ns", "100ns", "200ns", "500ns",
            "1us", "2us", "5us", "10us", "20us", "50us", "100us", "200us", "500us", "1ms", "2ms", "5ms"),
        Selector("ch1-scale", Scale1At, 2, "500mv", "1v", "2v", "5v"),
        Selector("ch2-scale", Scale2At, 2, "500mv", "1v", "2v", "5v"),
        Selector("trigger-source", SourceAt, 0, "ch1", "ch2"),
        Selector("trigger-edge", EdgeAt, 0, "rising", "falling"),
        Selector("trigger-mode", ModeAt, 0, "auto", "normal", "single"),
        Knob("ch1-position", null, 81, 45),
        Knob("ch2-position", null, 81, 10),
        Knob("trigger-level", LevelAt, 101, 50),
        Knob("trigger-position", null, 101, 20),
        new ControlData("arm", Key("arm"), ControlKind.PushButton, bounds: ArmAt),
        new ControlData("ch1-shown", Key("ch1-shown"), ControlKind.Switch, initialValue: 1),
        new ControlData("ch2-shown", Key("ch2-shown"), ControlKind.Switch, initialValue: 1),
    ];

    private static string Key(string name) => $"core.part.oscilloscope.{name}";

    // The scales of both channels are named alike.
    private static ControlData Selector(string id, PaintRectangle bounds, int initial, params string[] positions)
    {
        var named = id.EndsWith("-scale", StringComparison.Ordinal) ? "scale" : id;
        var keys = new string[positions.Length];
        for (var i = 0; i < keys.Length; i++)
            keys[i] = Key($"{named}.{positions[i]}");
        return new ControlData(id, Key(id), ControlKind.Selector, keys, bounds, initialValue: initial);
    }

    private static ControlData Knob(string id, PaintRectangle? bounds, int positions, int initial) =>
        new(id, Key(id), ControlKind.Knob, bounds: bounds, knobPositions: positions, initialValue: initial);

    public void Draw(IPainter painter)
    {
        painter.Rectangle(new PaintRectangle(0, 0, Width, Height), Cabinet, new PaintStroke(CabinetEdge, 16), cornerRadius: 60);
        DrawScreen(painter);

        var controls = Oscilloscope.Data.Controls;
        Label(painter, "TIME/DIV", TimeBaseAt);
        Label(painter, "CH1 /DIV", Scale1At);
        Label(painter, "CH2 /DIV", Scale2At);
        Label(painter, "SOURCE", SourceAt);
        Label(painter, "SLOPE", EdgeAt);
        Label(painter, "TRIGGER", ModeAt);
        Label(painter, "LEVEL", LevelAt);
        for (var c = 0; c < controls.Count; c++)
        {
            if (controls[c].Bounds is not { } bounds) continue;
            var value = c < painter.Controls.Count ? painter.Controls[c] : controls[c].InitialValue;
            var down = c == Oscilloscope.Arm && value != 0;
            painter.Rectangle(bounds, down ? CabinetEdge : Button, new PaintStroke(Metal, 8), cornerRadius: 40);
            var at = new PaintPoint(bounds.Centre.X, bounds.Centre.Y);
            if (controls[c].Kind == ControlKind.Selector)
                painter.Text(PaintText.Translated(controls[c].PositionKeys[value]), at, 110, Ink, TextAlignment.Centre);
            else if (c == Oscilloscope.TriggerLevel)
                painter.Text(
                    PaintText.Translated("core.ui.face.oscilloscope.level",
                        TextArgument.Quantity("level", value * Oscilloscope.VoltsPerLevelStep, "V")),
                    at, 110, Ink, TextAlignment.Centre);
            else
                painter.Text(PaintText.Raw("ARM"), at, 110, Ink, TextAlignment.Centre);
        }

        Socket(painter, Socket1, Channel1, "CH1");
        Socket(painter, Socket2, Channel2, "CH2");
    }

    private static void Label(IPainter painter, string text, PaintRectangle over) =>
        painter.Text(PaintText.Raw(text), new PaintPoint(over.Centre.X, over.Y - 80), 85, Ink, TextAlignment.Centre);

    private static void Socket(IPainter painter, PaintPoint at, PaintColor colour, string name)
    {
        painter.Ellipse(at, 110, 110, Metal, new PaintStroke(colour, 34));
        painter.Ellipse(at, 40, 40, CabinetEdge);
        painter.Text(PaintText.Raw(name), new PaintPoint(at.X + 240, at.Y), 100, colour, TextAlignment.Centre);
    }

    private static void DrawScreen(IPainter painter)
    {
        painter.Rectangle(Screen.Inflate(40), CabinetEdge, cornerRadius: 30);
        painter.Rectangle(new PaintRectangle(Screen.X, Screen.Y, Screen.Width, Screen.Height + 250), Glass);
        for (var x = 0; x <= Oscilloscope.DivisionsAcross; x++)
        {
            var at = Screen.X + x * Across;
            painter.Line(new PaintPoint(at, Screen.Y), new PaintPoint(at, Screen.Bottom), new PaintStroke(x == 5 ? Axis : Grid, 5));
        }
        for (var y = 0; y <= Oscilloscope.DivisionsUp; y++)
        {
            var at = Screen.Y + y * Up;
            painter.Line(new PaintPoint(Screen.X, at), new PaintPoint(Screen.Right, at), new PaintStroke(y == 4 ? Axis : Grid, 5));
        }
    }

    public void DrawVisuals(IPainter painter)
    {
        var reading = painter.Reading;
        var layout = Oscilloscope.Reading;
        if (reading.Count < layout.Size || painter.Controls.Count <= Oscilloscope.Arm) return;

        var captured = reading[layout.Offset("capture")] > 0;
        for (var channel = 0; channel < 2; channel++)
        {
            var name = channel == 0 ? "ch1" : "ch2";
            var colour = channel == 0 ? Channel1 : Channel2;
            var shown = Oscilloscope.Shown1 + channel;
            if (shown < painter.Controls.Count && painter.Controls[shown] == 0) continue;
            var volts = Oscilloscope.VoltsPerDivision[painter.Controls[Oscilloscope.Scale1 + channel]];
            var zero = Screen.Bottom - painter.Controls[Oscilloscope.Position1 + channel] * Oscilloscope.DivisionsPerPositionStep * Up;
            double Height(double value) => Math.Clamp(zero - value / volts * Up, Screen.Y, Screen.Bottom);

            // Where its 0 V is: a pointer beside the screen, where it cannot be taken for a part of a trace.
            var ground = Height(0);
            painter.Path(
                new PaintPathBuilder(new PaintPoint(Screen.X - 90, ground - 45)).LineTo(new PaintPoint(Screen.X, ground))
                    .LineTo(new PaintPoint(Screen.X - 90, ground + 45)).Close().Build(),
                colour);
            if (!captured) continue;

            Trace(painter, reading, layout.Offset($"{name}-min"), layout.Offset($"{name}-max"), colour, Height);

            painter.Text(
                PaintText.Translated("core.ui.face.oscilloscope.readout",
                    TextArgument.Raw("channel", channel == 0 ? "CH1" : "CH2"),
                    TextArgument.Quantity("frequency", reading[layout.Offset($"{name}-frequency")], "Hz"),
                    TextArgument.Quantity("rise", reading[layout.Offset($"{name}-rise")] * 1e-9, "s", decimals: 1),
                    TextArgument.Quantity("highest", reading[layout.Offset($"{name}-highest")], "V"),
                    TextArgument.Quantity("lowest", reading[layout.Offset($"{name}-lowest")], "V")),
                new PaintPoint(Screen.X + 40, Screen.Bottom + 75 + channel * 105), 78, colour, TextAlignment.Left);
        }

        // Where the capture started: the trigger's place along the top.
        var column = reading[layout.Offset("trigger-column")];
        if (captured && column >= 0)
        {
            var x = Screen.X + column * Screen.Width / Oscilloscope.Columns;
            painter.Path(
                new PaintPathBuilder(new PaintPoint(x - 40, Screen.Y)).LineTo(new PaintPoint(x + 40, Screen.Y))
                    .LineTo(new PaintPoint(x, Screen.Y + 60)).Close().Build(),
                Marker);
        }

        var state = (int)reading[layout.Offset("state")] switch
        {
            Oscilloscope.Triggered => "triggered",
            Oscilloscope.Running => "auto",
            Oscilloscope.Held => "held",
            _ => "waiting",
        };
        painter.Text(
            PaintText.Translated($"core.ui.face.oscilloscope.state.{state}"),
            new PaintPoint(Screen.Right - 40, Screen.Y + 70), 80, Marker, TextAlignment.Right);
    }

    /// <summary>
    /// A line through every column, from its lowest to its highest, from the end nearest where the last one left off; the
    /// first, with none before it, ends at the end nearest the second.
    /// </summary>
    private static void Trace(IPainter painter, IReadOnlyList<double> reading, int low, int high, PaintColor colour, Func<double, double> height)
    {
        var wide = Screen.Width / Oscilloscope.Columns;
        PaintPathBuilder? path = null;
        var last = 0.0;
        for (var k = 0; k < Oscilloscope.Columns; k++)
        {
            var x = Screen.X + (k + 0.5) * wide;
            var (first, second) = (height(reading[low + k]), height(reading[high + k]));
            var turned = k == 0
                ? Math.Abs(first - Middle(1)) < Math.Abs(second - Middle(1))
                : Math.Abs(second - last) < Math.Abs(first - last);
            if (turned)
                (first, second) = (second, first);
            if (path is null)
                path = new PaintPathBuilder(new PaintPoint(x, first));
            else
                path.LineTo(new PaintPoint(x, first));
            // A column that holds one level still takes a mark.
            path.LineTo(new PaintPoint(x, second));
            last = second;
        }
        painter.Path(path!.Build(), null, new PaintStroke(colour, 22));

        double Middle(int k) => (height(reading[low + k]) + height(reading[high + k])) / 2;
    }
}
