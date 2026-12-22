using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// How an LCD answers to its contrast, <c>VDD − V0</c> in volts: how dark a lit pixel is, and how dark one that is not lit
/// is. Both are continuous between the marks of the data sheet: nothing at 3.8 V or less, pale but legible at 4.2 V, ideal at
/// 4.4 V, the unlit pixels starting to show at 4.6 V, and at 5.0 V every pixel of the lines that are scanned a dark rectangle.
/// </summary>
public static class LcdContrast
{
    /// <summary>The contrast under which the screen is blank, in volts.</summary>
    public const double BlankVolts = 3.8;

    /// <summary>The contrast at which the lit pixels are pale but legible.</summary>
    public const double PaleVolts = 4.2;

    /// <summary>The contrast at which the screen is at its best: the lit pixels are fully dark and the others do not show.</summary>
    public const double IdealVolts = 4.4;

    /// <summary>The contrast from which the unlit pixels begin to show.</summary>
    public const double GhostVolts = 4.6;

    /// <summary>The contrast at which the screen is too dark: every pixel of the scanned lines shows.</summary>
    public const double TooDarkVolts = 5.0;

    /// <summary>How dark a lit pixel is at this contrast, from 0 (not there) to 1 (fully dark): 0.8 at 4.2 V.</summary>
    public static double Lit(double volts) =>
        volts <= BlankVolts ? 0
        : volts < PaleVolts ? (volts - BlankVolts) / (PaleVolts - BlankVolts) * 0.8
        : volts < IdealVolts ? 0.8 + (volts - PaleVolts) / (IdealVolts - PaleVolts) * 0.2
        : 1;

    /// <summary>How dark a pixel that is not lit is at this contrast, from 0 to 1: 0.1 at 4.6 V, 0.85 at 5.0 V.</summary>
    public static double Unlit(double volts) =>
        volts <= IdealVolts ? 0
        : volts <= GhostVolts ? (volts - IdealVolts) / (GhostVolts - IdealVolts) * 0.1
        : Math.Min(1, 0.1 + (volts - GhostVolts) / (TooDarkVolts - GhostVolts) * 0.75);
}

/// <summary>
/// What an LCD draws, as data: the size of its board and where its window and its character cells lie, in millimetres from
/// the board's top left corner, and how many cells it has.
/// </summary>
/// <param name="Columns">How many characters a row shows.</param>
/// <param name="Rows">How many rows it shows.</param>
/// <param name="BoardWidth">The board's width, strip of its connector included.</param>
/// <param name="BoardHeight">The board's height.</param>
/// <param name="StripWidth">The width of the strip on the left that carries the connector.</param>
/// <param name="Bezel">The black frame, from the end of the strip.</param>
/// <param name="Window">The glass, from the end of the strip.</param>
/// <param name="FirstCell">Where the first dot of the first cell lies, from the end of the strip.</param>
/// <param name="CellPitch">The distance from one cell's first dot to the next one's, along a row.</param>
/// <param name="RowPitch">The distance from one row's first dot to the next row's.</param>
/// <param name="DotWidth">The width of a dot, its gap included.</param>
/// <param name="DotHeight">The height of a dot, its gap included.</param>
/// <remarks>
/// A look may also say how long a pixel takes to come and to go (<see cref="FadeInSeconds"/>, <see cref="FadeOutSeconds"/>),
/// whether its connector sits in a black header on a strip or is plain holes in the board (<see cref="HeaderBody"/>), and
/// whether the module has a backlight, with the two pads that feed it (<see cref="Backlit"/>).
/// </remarks>
public sealed record LcdLook(
    int Columns, int Rows, double BoardWidth, double BoardHeight, double StripWidth,
    (double X, double Y, double Width, double Height) Bezel, (double X, double Y, double Width, double Height) Window,
    (double X, double Y) FirstCell, double CellPitch, double RowPitch, double DotWidth, double DotHeight)
{
    /// <summary>How long a pixel takes to come, in seconds.</summary>
    public double FadeInSeconds { get; init; } = LcdDrawing.FadeSeconds;

    /// <summary>How long a pixel takes to go, in seconds.</summary>
    public double FadeOutSeconds { get; init; } = LcdDrawing.FadeSeconds;

    /// <summary>Whether the connector's pins sit in a black header (the 8×1's) rather than in plain holes of the board.</summary>
    public bool HeaderBody { get; init; } = true;

    /// <summary>How many of its pins are the connector's, the first ones; any others are the backlight's pads.</summary>
    public int ConnectorPins { get; init; } = 14;

    /// <summary>
    /// Whether it has a backlight: its glass is olive and dull, lit by its visual channel <see cref="Lcd8x2.BacklightChannel"/>,
    /// and its element <see cref="BacklightElement"/> burning out leaves a stain; its pins after the connector's are its pads.
    /// </summary>
    public bool Backlit { get; init; }

    /// <summary>The index of the analog element that is the backlight, when there is one.</summary>
    public int BacklightElement { get; init; } = Lcd8x2.Backlight;

    /// <summary>A millimetre, in thousandths of an inch.</summary>
    public const double Mil = 39.3701;

    /// <summary>The 8×1 module, 61 × 24.2 mm: the Newhaven NHD-0108BZ-RN-GBW and its connector's strip of 8 mm.</summary>
    public static LcdLook Eight1 { get; } = new(
        Lcd8x1.Columns, Lcd8x1.Rows, 61, 24.2, 8, (3, 0.3, 47.1, 23.7), (9, 5.8, 35.1, 12.7), (10.07, 8.5), 4.2, 7.2, 0.7, 0.9);

    /// <summary>
    /// The 8×2 module, 58 × 32 mm: the Newhaven NHD-0208BZ-FL-YBW, its connector in plain holes on the left of the screen, no
    /// strip, its backlight's pads at the right edge, a glass of 38 × 16 mm for its dots.
    /// </summary>
    public static LcdLook Eight2 { get; } = new(
        Lcd8x2.Columns, Lcd8x2.Rows, 58, 32, 0, (7, 2, 46, 28), (9.5, 7.5, 40, 17), (11, 8.3), 4.7, 8.2, 0.7, 0.9)
    {
        FadeInSeconds = 0.15,
        FadeOutSeconds = 0.2,
        HeaderBody = false,
        Backlit = true,
    };

    /// <summary>How many rows of dots a cell has, and how many dots it has.</summary>
    public const int Rows8 = 8, DotsPerCell = 40;

    /// <summary>The board's width in thousandths of an inch.</summary>
    public int BoardWidthMils => (int)Math.Round(BoardWidth * Mil);

    /// <summary>The board's height in thousandths of an inch.</summary>
    public int BoardHeightMils => (int)Math.Round(BoardHeight * Mil);
}

/// <summary>
/// An LCD seen from above, to scale: a green board whose left strip carries the connector, a dotted line where the strip
/// ends, the bezel, the glass; and, in the layer of the electrical state, the dots of the screen: each pixel lit or not as the
/// part's reading says, darkened as its contrast says (<see cref="LcdContrast"/>), faded in and out in 120 ms by the view's
/// clock. A cursor is the row under the character; a blinking one is the whole cell, changing about every 0.4 s. The pins are not
/// named on the board.
/// </summary>
public sealed class LcdDrawing(LcdLook look, ReadingLayout layout) : IPartDrawing
{
    /// <summary>How long a pixel takes to come or go, in seconds. A matter of the view: the reading does not wait for it.</summary>
    public const double FadeSeconds = 0.12;

    /// <summary>How long a blinking cursor stays in each state, in seconds.</summary>
    public const double BlinkSeconds = 0.4;

    /// <summary>A dot narrower than this many screen pixels is drawn with no gap around it.</summary>
    public const double GapMinimumPixels = 2.2;

    /// <summary>The share of a dot's width that is the gap between it and the next.</summary>
    public const double GapShare = 0.1;

    private static readonly PaintColor Board = new(0x1E, 0x5C, 0x3A);
    private static readonly PaintColor BoardEdge = new(0x16, 0x45, 0x29);
    private static readonly PaintColor Junction = new(0xFF, 0xFF, 0xFF, 0x30);
    private static readonly PaintColor SocketBody = new(0x1C, 0x1C, 0x1E);
    private static readonly PaintColor SocketHole = new(0x10, 0x10, 0x12);
    private static readonly PaintColor Metal = new(0xB8, 0xBC, 0xC2);
    private static readonly PaintColor Bezel = new(0x23, 0x23, 0x26);
    private static readonly PaintColor BezelEdge = new(0x3C, 0x3C, 0x40);
    private static readonly PaintColor Glass = new(183, 190, 174);
    private static readonly PaintColor GlassUnlit = new(0x6A, 0x70, 0x44);
    private static readonly PaintColor Silkscreen = new(0xE8, 0xE8, 0xDC);

    /// <summary>The colour of a backlight at its brightest within its limit: yellow-green.</summary>
    public static readonly PaintColor BacklightGlow = new(0xC4, 0xE8, 0x28);

    /// <summary>The colour of a backlight burning out: almost white.</summary>
    public static readonly PaintColor BacklightHot = new(0xFC, 0xFF, 0xE6);

    private static readonly PaintColor Stain = new(0x0A, 0x08, 0x04);

    /// <summary>The colour of a dark pixel.</summary>
    public static readonly PaintColor Ink = new(34, 38, 46);

    private readonly int _cells = look.Columns * look.Rows;
    private readonly int _dots = layout.Offset("dots");
    private readonly int _on = layout.Offset("on");
    private readonly int _cursor = layout.Offset("cursor");
    private readonly int _lines = layout.Offset("lines");
    private readonly int _contrast = layout.Offset("contrast");

    /// <summary>What the drawing keeps for one part: the level of each pixel, from 0 (gone) to 1 (there), and when it last moved them.</summary>
    public sealed class Fade
    {
        public double[] Levels = [];
        public double[] Targets = [];
        public double LastSeconds = double.NaN;
    }

    public void Draw(IPainter painter)
    {
        var mil = LcdLook.Mil;
        painter.Rectangle(new PaintRectangle(0, 0, look.BoardWidth * mil, look.BoardHeight * mil), Board, new PaintStroke(BoardEdge, 10), cornerRadius: 20);

        // The connector: a black header over the board, with a socket for each pin, or plain holes in the board. The pins after
        // the connector's are pads, named on the board.
        var connector = Math.Min(painter.Pins.Count, look.ConnectorPins);
        if (look.HeaderBody)
        {
            for (var i = 0; i + 1 < connector; i += 2)
            {
                var (a, b) = (painter.Pins[i], painter.Pins[i + 1]);
                painter.Rectangle(PaintRectangle.Between(a, b).Inflate(48), SocketBody);
            }
        }
        for (var i = 0; i < connector; i++)
        {
            var pin = painter.Pins[i];
            painter.Rectangle(new PaintRectangle(pin.X - 22, pin.Y - 22, 44, 44), SocketHole, new PaintStroke(Metal, 4));
        }
        if (look.Backlit)
        {
            for (var i = connector; i < painter.Pins.Count; i++)
            {
                var pad = painter.Pins[i];
                painter.Rectangle(new PaintRectangle(pad.X - 40, pad.Y - 40, 80, 80), SocketHole, new PaintStroke(Metal, 8));
                painter.Text(PaintText.Raw(i - connector == 0 ? "A" : "K"), new PaintPoint(pad.X, pad.Y - 85), 60, Silkscreen, TextAlignment.Centre);
            }
        }

        // A thin dotted line where the strip ends and the screen's board begins.
        if (look.StripWidth > 0)
        {
            var junction = look.StripWidth * mil;
            for (double y = 20; y < look.BoardHeight * mil - 20; y += 70)
                painter.Line(new PaintPoint(junction, y), new PaintPoint(junction, Math.Min(y + 40, look.BoardHeight * mil - 20)), new PaintStroke(Junction, 8));
        }

        var bezel = look.Bezel;
        painter.Rectangle(Place(bezel.X, bezel.Y, bezel.Width, bezel.Height), Bezel, new PaintStroke(BezelEdge, 10), cornerRadius: 30);
        var window = Place(look.Window.X, look.Window.Y, look.Window.Width, look.Window.Height);
        painter.Rectangle(window, look.Backlit ? GlassUnlit : Glass);
        // The shade the bezel casts on the top of the glass, fading out.
        for (var band = 0; band < 3; band++)
            painter.Rectangle(window with { Height = window.Height * (0.12 - 0.04 * band) }, new PaintColor(0, 0, 0, 0x16));
    }

    public void DrawVisuals(IPainter painter)
    {
        var reading = painter.Reading;
        if (reading.Count < layout.Size)
            return;

        if (look.Backlit)
            DrawBacklight(painter);

        var fade = painter.State<Fade>();
        if (fade.Levels.Length != _cells * LcdLook.DotsPerCell)
            fade = ResetFade(painter);

        var displayOn = reading[_on] != 0;
        var scanned = Math.Min(look.Rows, (int)reading[_lines]);
        var contrast = reading[_contrast];
        var cursorCell = (int)reading[_cursor];
        var underline = reading[_cursor + 1] != 0;
        var blink = reading[_cursor + 2] != 0;
        var blinkLit = blink && (long)Math.Floor(painter.Seconds / BlinkSeconds) % 2 == 1;

        var seconds = painter.Seconds;
        var elapsed = double.IsNaN(fade.LastSeconds) || seconds < fade.LastSeconds ? double.PositiveInfinity : seconds - fade.LastSeconds;
        var stepIn = elapsed / look.FadeInSeconds;
        var stepOut = elapsed / look.FadeOutSeconds;
        fade.LastSeconds = seconds;

        var lit = LcdContrast.Lit(contrast);
        var unlit = LcdContrast.Unlit(contrast);
        var gap = look.DotWidth * LcdLook.Mil * painter.PixelsPerMil < GapMinimumPixels ? 0 : look.DotWidth * LcdLook.Mil * GapShare;
        var origin = (X: (look.StripWidth + look.FirstCell.X) * LcdLook.Mil, Y: look.FirstCell.Y * LcdLook.Mil);

        for (var cell = 0; cell < _cells; cell++)
        {
            var row = cell / look.Columns;
            var column = cell % look.Columns;
            // The controller scans its lines whether the display is on or not: a display that is off shows no dot, but at a high
            // contrast the rectangles of the lines it scans still show, as on a real module before its program ran.
            var scannedRow = row < scanned;
            for (var dotRow = 0; dotRow < LcdLook.Rows8; dotRow++)
            {
                var bits = (int)reading[_dots + cell * LcdLook.Rows8 + dotRow];
                for (var bit = 0; bit < 5; bit++)
                {
                    var index = cell * LcdLook.DotsPerCell + dotRow * 5 + bit;
                    var target = 0.0;
                    if (scannedRow)
                    {
                        var on = displayOn && ((bits >> (4 - bit) & 1) != 0
                            || (cell == cursorCell && ((underline && dotRow == LcdLook.Rows8 - 1) || blinkLit)));
                        target = on ? 1 : 0;
                    }

                    // A dot starts to move on the frame that first shows its new state, so that it takes the same time at any frame rate.
                    var level = fade.Levels[index];
                    var rising = target > level;
                    if ((rising ? stepIn : stepOut) >= 1)
                        level = target;
                    else if (target == fade.Targets[index])
                        level = level < target ? Math.Min(target, level + stepIn) : Math.Max(target, level - stepOut);
                    fade.Targets[index] = target;
                    fade.Levels[index] = level;

                    // Dots of lines that are not scanned never show, not even as the rectangles of a screen too dark.
                    var floor = scannedRow ? unlit : 0;
                    var alpha = (floor + (lit - floor) * level) * 0.94;
                    if (alpha < 0.01)
                        continue;
                    var x = origin.X + column * look.CellPitch * LcdLook.Mil + bit * look.DotWidth * LcdLook.Mil;
                    var y = origin.Y + row * look.RowPitch * LcdLook.Mil + dotRow * look.DotHeight * LcdLook.Mil;
                    painter.Rectangle(
                        new PaintRectangle(x, y, look.DotWidth * LcdLook.Mil - gap, look.DotHeight * LcdLook.Mil - gap),
                        Ink.WithAlpha((byte)Math.Round(alpha * 255)));
                }
            }
        }
    }

    /// <summary>
    /// The backlight over the dull olive glass: tinted yellow-green as bright as its current makes it, with a halo from
    /// 60 mA that is slight within the limit; past it the glass goes toward white and the halo spreads, as the element's
    /// overload builds up.
    /// </summary>
    private void DrawBacklight(IPainter painter)
    {
        var brightness = painter.Visuals.Count > Lcd8x2.BacklightChannel ? Math.Clamp(painter.Visuals[Lcd8x2.BacklightChannel], 0, 1) : 0;
        if (brightness < 0.01)
            return;

        // Over its limit the glass goes quickly toward white: at a third of the way to burning out it is there.
        var overload = painter.Overloads.Count > look.BacklightElement ? Math.Clamp(painter.Overloads[look.BacklightElement] * 3, 0, 1) : 0;
        var colour = new PaintColor(
            (byte)(BacklightGlow.R + (BacklightHot.R - BacklightGlow.R) * overload),
            (byte)(BacklightGlow.G + (BacklightHot.G - BacklightGlow.G) * overload),
            (byte)(BacklightGlow.B + (BacklightHot.B - BacklightGlow.B) * overload));
        var window = Place(look.Window.X, look.Window.Y, look.Window.Width, look.Window.Height);

        // The halo: nothing at the weak currents, slight at 60 mA, wide and strong in overload.
        var halo = Math.Max(0, (brightness - 0.3) / 0.7);
        if (halo > 0)
        {
            var reach = 45 * (1 + 3 * overload);
            var strength = 0x16 * halo * (1 + 0.8 * overload);
            for (var ring = 3; ring >= 1; ring--)
                painter.Rectangle(window.Inflate(reach * ring), colour.WithAlpha((byte)Math.Min(255, strength)), cornerRadius: 40 * ring);
        }

        painter.Rectangle(window, colour.WithAlpha((byte)Math.Round(brightness * (0.82 + 0.16 * overload) * 255)));
    }

    /// <summary>
    /// A backlight that burnt out leaves a dark stain at the right edge of the screen, on the side of its pads A and K, beyond
    /// the last cell so that the text stays readable. Any other burn-out has the default mark.
    /// </summary>
    public bool DrawBurntMark(IPainter painter)
    {
        if (!look.Backlit || !IsBurnt(painter, look.BacklightElement))
            return false;

        var window = Place(look.Window.X, look.Window.Y, look.Window.Width, look.Window.Height);
        var centre = new PaintPoint(window.Right, window.Y + window.Height / 2);
        painter.Ellipse(centre, 1.7 * LcdLook.Mil, window.Height * 0.42, Stain.WithAlpha(0x58));
        painter.Ellipse(new PaintPoint(centre.X - 0.1 * LcdLook.Mil, centre.Y + 0.05 * window.Height), 1.1 * LcdLook.Mil, window.Height * 0.3, Stain.WithAlpha(0x78));
        return true;
    }

    private static bool IsBurnt(IPainter painter, int element)
    {
        var burnt = painter.BurntElements;
        for (var i = 0; i < burnt.Count; i++)
        {
            if (burnt[i] == element)
                return true;
        }
        return false;
    }

    private Fade ResetFade(IPainter painter)
    {
        var fade = painter.State<Fade>();
        fade.Levels = new double[_cells * LcdLook.DotsPerCell];
        fade.Targets = new double[_cells * LcdLook.DotsPerCell];
        fade.LastSeconds = double.NaN;
        return fade;
    }

    /// <summary>A rectangle of the screen's board given in millimetres from the end of the strip, in thousandths of an inch from the board's corner.</summary>
    private PaintRectangle Place(double x, double y, double width, double height) =>
        new((look.StripWidth + x) * LcdLook.Mil, y * LcdLook.Mil, width * LcdLook.Mil, height * LcdLook.Mil);
}
