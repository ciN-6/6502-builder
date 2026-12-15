using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Draws the package a part's data declares, with no code from its mod: a DIP, a module, a part with two
/// leads, a part with holes such as a breadboard; and wires. Graphics are drawn by code, with no art.
/// </summary>
public static class PackagePainter
{
    private const int Pitch = Package.PinPitchMils;

    public static readonly PaintColor BoardBody = new(0xEE, 0xEA, 0xE0);
    public static readonly PaintColor BoardEdge = new(0xC9, 0xC2, 0xB2);
    public static readonly PaintColor Groove = new(0xD8, 0xD2, 0xC4);
    public static readonly PaintColor HoleColour = new(0x4A, 0x48, 0x44);
    public static readonly PaintColor ChipBody = new(0x26, 0x26, 0x29);
    public static readonly PaintColor ChipEdge = new(0x3C, 0x3C, 0x40);
    public static readonly PaintColor ChipMarking = new(0xD8, 0xD8, 0xD0);
    public static readonly PaintColor Metal = new(0xB8, 0xBC, 0xC2);
    public static readonly PaintColor ModuleBody = new(0x1E, 0x5C, 0x3A);
    public static readonly PaintColor HeaderPin = new(0xD4, 0xB0, 0x48);
    public static readonly PaintColor LeadBody = new(0xD9, 0xC6, 0x98);
    public static readonly PaintColor InstrumentBody = new(0x00, 0x7C, 0x88);
    public static readonly PaintColor HeaderBody = new(0x1C, 0x1C, 0x1E);

    /// <summary>The colours wires take in turn, by their id: red, black, blue, yellow, green, orange, white.</summary>
    public static readonly IReadOnlyList<PaintColor> WireColours =
    [
        new(0xD0, 0x30, 0x30), new(0x24, 0x24, 0x26), new(0x30, 0x60, 0xD0), new(0xE0, 0xC0, 0x30),
        new(0x30, 0xA0, 0x50), new(0xE0, 0x80, 0x30), new(0xEE, 0xEE, 0xEE),
    ];

    /// <summary>Draws the part's package in its own coordinates, its pins where <see cref="IPainter.Pins"/> says.</summary>
    /// <param name="painter">The painter, in the part's coordinates.</param>
    /// <param name="data">The part's data.</param>
    /// <param name="marked">
    /// Whether a DIP carries its name; a part whose own drawing goes over its package, such as a push-button on a
    /// DIP's legs, carries its own markings instead.
    /// </param>
    public static void Draw(IPainter painter, PartData data, bool marked = true)
    {
        var body = PackageGeometry.Body(data, painter.Pins);
        switch (data.Package)
        {
            case DipPackage dip: Dip(painter, data, dip, body, marked); break;
            case ModulePackage: Module(painter, data, body); break;
            case TwoLeadPackage: TwoLeads(painter, painter.Pins); break;
            case HeaderPackage headers: Headers(painter, headers, body); break;
            default: Holder(painter, data, body); break;
        }
    }

    /// <summary>Draws a wire along its path on the workbench, in the colour its id gives it.</summary>
    public static void Wire(IPainter painter, IReadOnlyList<PaintPoint> path, int placedId)
    {
        if (path.Count < 2)
            return;

        var colour = WireColours[placedId % WireColours.Count];
        var builder = new PaintPathBuilder(path[0]);
        for (var i = 1; i < path.Count; i++)
            builder.LineTo(path[i]);
        painter.Path(builder.Build(), null, new PaintStroke(Darker(colour), 34, RoundCaps: true));
        painter.Path(builder.Build(), null, new PaintStroke(colour, 24, RoundCaps: true));
        painter.Ellipse(path[0], 16, 16, Metal);
        painter.Ellipse(path[^1], 16, 16, Metal);
    }

    private static void Dip(IPainter painter, PartData data, DipPackage dip, PaintRectangle body, bool marked)
    {
        var rows = dip.Width.RowSpacingMils();
        foreach (var pin in painter.Pins)
        {
            // Each leg runs from the body's edge into its hole.
            var bottom = pin.Y > -rows / 2.0;
            var legTop = bottom ? body.Bottom - 5 : pin.Y - 14;
            var legBottom = bottom ? pin.Y + 14 : body.Y + 5;
            painter.Rectangle(new PaintRectangle(pin.X - 20, legTop, 40, legBottom - legTop), Metal);
        }

        painter.Rectangle(body, ChipBody, new PaintStroke(ChipEdge, 8), cornerRadius: 12);

        // The notch at pin 1's end, and the dot beside pin 1.
        var middle = body.Y + body.Height / 2;
        var notch = new PaintPathBuilder(new PaintPoint(body.X, middle - 35))
            .ArcTo(new PaintPoint(body.X, middle + 35), 35, clockwise: true)
            .Close()
            .Build();
        painter.Path(notch, ChipEdge);
        painter.Ellipse(new PaintPoint(body.X + 45, body.Bottom - 40), 14, 14, ChipEdge);

        if (!marked)
            return;
        var size = Math.Min(80, body.Height * 0.42);
        painter.Text(PaintText.Translated(data.NameKey), body.Centre, size, ChipMarking, TextAlignment.Centre);
    }

    private static void Module(IPainter painter, PartData data, PaintRectangle body)
    {
        painter.Rectangle(body, ModuleBody, new PaintStroke(Darker(ModuleBody), 10), cornerRadius: 20);
        foreach (var pin in painter.Pins)
        {
            painter.Rectangle(new PaintRectangle(pin.X - 40, pin.Y - 40, 80, 80), Darker(ModuleBody));
            painter.Rectangle(new PaintRectangle(pin.X - 16, pin.Y - 16, 32, 32), HeaderPin);
        }

        // A module with controls on it has its name above them; any other, across its middle.
        var hasControls = data.Controls.Any(control => control.Bounds is not null);
        var at = hasControls ? new PaintPoint(body.Centre.X, body.Y + PackageGeometry.ModuleNameMargin / 2.0 + 20) : body.Centre;
        painter.Text(PaintText.Translated(data.NameKey), at, 90, ChipMarking, TextAlignment.Centre);
    }

    /// <summary>An instrument's board, each header a black strip with a socket for each pin, where wires plug in.</summary>
    private static void Headers(IPainter painter, HeaderPackage package, PaintRectangle body)
    {
        painter.Rectangle(body, InstrumentBody, new PaintStroke(Darker(InstrumentBody), 10), cornerRadius: 40);
        foreach (var header in package.Headers)
        {
            var first = header.PinAt(0);
            var last = header.PinAt(header.Pins.Count - 1);
            painter.Rectangle(PaintRectangle.Between(first, last).Inflate(48), HeaderBody);
        }
        foreach (var pin in painter.Pins)
            painter.Rectangle(new PaintRectangle(pin.X - 22, pin.Y - 22, 44, 44), Darker(HeaderBody), new PaintStroke(Metal, 4));
    }

    private static void TwoLeads(IPainter painter, IReadOnlyList<PaintPoint> pins)
    {
        var (first, second) = (pins[0], pins[1]);
        painter.Line(first, second, new PaintStroke(Metal, 14, RoundCaps: true));

        // A body along the middle of the leads, turned as they are.
        var length = Math.Sqrt((second.X - first.X) * (second.X - first.X) + (second.Y - first.Y) * (second.Y - first.Y));
        if (length == 0)
            return;
        var (ux, uy) = ((second.X - first.X) / length, (second.Y - first.Y) / length);
        var half = Math.Min(130, length * 0.32);
        const double width = 45;
        var centre = new PaintPoint((first.X + second.X) / 2, (first.Y + second.Y) / 2);
        PaintPoint Corner(double along, double across) => new(centre.X + ux * along - uy * across, centre.Y + uy * along + ux * across);
        var outline = new PaintPathBuilder(Corner(-half, -width))
            .LineTo(Corner(half, -width))
            .LineTo(Corner(half, width))
            .LineTo(Corner(-half, width))
            .Close()
            .Build();
        painter.Path(outline, LeadBody, new PaintStroke(Darker(LeadBody), 8));
    }

    private static void Holder(IPainter painter, PartData data, PaintRectangle body)
    {
        painter.Rectangle(body, BoardBody, new PaintStroke(BoardEdge, 10), cornerRadius: 40);

        // A groove where the widest gap between rows of holes is, if one is at least three pitches wide.
        var rows = data.Holes.Select(hole => hole.YMils).Distinct().Order().ToList();
        var (gap, below) = (0, 0);
        for (var i = 1; i < rows.Count; i++)
        {
            if (rows[i] - rows[i - 1] > gap)
                (gap, below) = (rows[i] - rows[i - 1], rows[i]);
        }

        if (gap >= 3 * Pitch)
            painter.Rectangle(new PaintRectangle(body.X + 20, below - gap / 2.0 - 40, body.Width - 40, 80), Groove);

        foreach (var hole in data.Holes)
            painter.Rectangle(new PaintRectangle(hole.XMils - 16, hole.YMils - 16, 32, 32), HoleColour, cornerRadius: 4);
    }

    private static PaintColor Darker(PaintColor colour) =>
        new((byte)(colour.R * 0.7), (byte)(colour.G * 0.7), (byte)(colour.B * 0.7), colour.A);
}
