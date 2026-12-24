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
    /// Whether a DIP or a module carries its name; a part whose own drawing goes over its package, such as a
    /// push-button on a DIP's legs, carries its own markings instead. A module with controls placed on it keeps its
    /// name above them either way.
    /// </param>
    /// <param name="name">
    /// The <b>Name</b> the player gave the part, if any: written in place of the model's name wherever the package carries one,
    /// once legible at <paramref name="zoom"/> (<see cref="PinLabels.MinimumPixels"/>), and nothing else drawn there until then.
    /// </param>
    /// <param name="zoom">How close the player looks, which decides whether a Name is legible.</param>
    /// <returns>
    /// Whether the package carries the part's name, so that a Name given to it replaced it, legible or not; when it does not, a
    /// Name goes on a label beside the part (<see cref="NameLabel"/>).
    /// </returns>
    public static bool Draw(IPainter painter, PartData data, bool marked = true, string? name = null, double zoom = 1)
    {
        var body = PackageGeometry.Body(data, painter.Pins, painter.Grade?.Id);
        switch (data.Package)
        {
            case DipPackage dip: return Dip(painter, data, dip, body, marked, name, zoom);
            case ModulePackage: return Module(painter, data, body, marked, name, zoom);
            case TwoLeadPackage: TwoLeads(painter, painter.Pins); break;
            case PinPatternPackage: Pattern(painter, body); break;
            case HeaderPackage headers: Headers(painter, data, headers, body); break;
            default: Holder(painter, data.HolesAt(painter.Grade?.Id), body); break;
        }
        return false;
    }

    /// <summary>
    /// Writes a Name across a chip's body, where its marking would be: for a chip whose own drawing wrote its markings, which the
    /// Name replaces. Nothing before it is legible at this zoom.
    /// </summary>
    public static void WriteChipName(IPainter painter, PartData data, string name, double zoom)
    {
        var body = PackageGeometry.Body(data, painter.Pins, painter.Grade?.Id);
        WriteName(painter, name, body.Centre, Math.Min(80, body.Height * 0.42), body.Width * 0.9, zoom);
    }

    /// <summary>
    /// Writes a Name across a body, as large as the model's name would be but never wider than the body: nothing before it is
    /// legible at this zoom.
    /// </summary>
    private static void WriteName(IPainter painter, string name, PaintPoint at, double size, double room, double zoom)
    {
        size = Math.Min(size, room / (PinLabels.CharacterWidth * name.Length));
        if (PinLabels.IsLegible(size, zoom))
            painter.Text(PaintText.Raw(name), at, size, ChipMarking, TextAlignment.Centre);
    }

    /// <summary>How far each end of a wire is stripped, bare metal going into its hole.</summary>
    public const double StrippedMils = 45;

    /// <summary>
    /// Draws a wire through its points on the workbench, its ends and Bends, along its <see cref="WireCurve"/>, in the colour
    /// its id gives it. For a preview or a wire being drawn; a wire of the build has its curve from the layout.
    /// </summary>
    public static void Wire(IPainter painter, IReadOnlyList<PaintPoint> path, int placedId, IReadOnlyList<bool>? corners = null)
    {
        if (path.Count < 2)
            return;
        Wire(painter, WireCurve.Through(path, corners), placedId);
    }

    /// <summary>
    /// Draws a wire along its curve, in the colour its id gives it: a shadow, a coloured sheath with its sheen, and both
    /// ends stripped into their holes.
    /// </summary>
    public static void Wire(IPainter painter, WireCurve curve, int placedId)
    {
        if (curve.Segments.Count == 0)
            return;

        var colour = WireColours[placedId % WireColours.Count];
        var sheath = curve.Trimmed(StrippedMils);
        var path = sheath.ToPath();

        // The bare ends, under the sheath.
        painter.Line(curve.Start, sheath.Start, new PaintStroke(Metal, 12, RoundCaps: true));
        painter.Line(curve.End, sheath.End, new PaintStroke(Metal, 12, RoundCaps: true));
        painter.Ellipse(curve.Start, 12, 12, Metal);
        painter.Ellipse(curve.End, 12, 12, Metal);

        painter.Path(Shifted(path, new PaintPoint(6, 10)), null, new PaintStroke(new PaintColor(0, 0, 0, 0x50), 30, RoundCaps: true));
        painter.Path(path, null, new PaintStroke(Darker(colour), 30, RoundCaps: true));
        painter.Path(path, null, new PaintStroke(colour, 20, RoundCaps: true));
        painter.Path(Shifted(path, new PaintPoint(-3, -4)), null, new PaintStroke(Lighter(colour).WithAlpha(0xA0), 5, RoundCaps: true));
    }

    /// <summary>The flat ribbon of a cable: grey, its width growing with its conductors, as a wire's sheath is at 1.</summary>
    public static readonly PaintColor RibbonBody = new(0xA8, 0xA8, 0xA0);

    /// <summary>The housing of a cable's plugs.</summary>
    public static readonly PaintColor PlugHousing = new(0x2A, 0x2A, 0x2E);

    /// <summary>How wide the ribbon of a cable of <paramref name="conductors"/> is, in thousandths of an inch.</summary>
    public static double RibbonWidth(int conductors) => 24 + 8 * (conductors - 1);

    /// <summary>
    /// Draws a cable along its curve, shared by all its conductors: a shadow and a flat grey ribbon whose width grows with
    /// <paramref name="conductors"/>, a stripe in the colour its id gives it along conductor 1's edge, and at each end a
    /// housing over the row of plugs, one metal plug in each hole or on each pin.
    /// </summary>
    /// <param name="painter">The painter, in the workbench's coordinates.</param>
    /// <param name="curve">The curve it follows, from plug 1 of its first end to plug 1 of its other end.</param>
    /// <param name="placedId">Its id, which gives its stripe its colour.</param>
    /// <param name="conductors">How many conductors it has.</param>
    /// <param name="from">Where the plugs of its first end are, plug 1 first.</param>
    /// <param name="to">Where the plugs of its other end are.</param>
    public static void Cable(IPainter painter, WireCurve curve, int placedId, int conductors, IReadOnlyList<PaintPoint> from, IReadOnlyList<PaintPoint> to)
    {
        if (curve.Segments.Count == 0)
            return;

        var width = RibbonWidth(conductors);
        var path = curve.ToPath();
        painter.Path(Shifted(path, new PaintPoint(6, 10)), null, new PaintStroke(new PaintColor(0, 0, 0, 0x50), width, RoundCaps: true));
        painter.Path(path, null, new PaintStroke(Darker(RibbonBody), width, RoundCaps: true));
        painter.Path(path, null, new PaintStroke(RibbonBody, width - 8, RoundCaps: true));

        var stripe = Offset(curve, -(width / 2 - 8));
        if (stripe is not null)
            painter.Path(stripe, null, new PaintStroke(WireColours[placedId % WireColours.Count], 8));

        // A preview has no plugs for an end not placed yet.
        if (from.Count > 0)
            Plugs(painter, from);
        if (to.Count > 0)
            Plugs(painter, to);
    }

    /// <summary>A housing over a straight row of plugs, with a metal plug in each.</summary>
    private static void Plugs(IPainter painter, IReadOnlyList<PaintPoint> row)
    {
        double left = row.Min(plug => plug.X), top = row.Min(plug => plug.Y);
        double right = row.Max(plug => plug.X), bottom = row.Max(plug => plug.Y);
        painter.Rectangle(
            new PaintRectangle(left - 42, top - 42, right - left + 84, bottom - top + 84), PlugHousing, new PaintStroke(Lighter(PlugHousing), 6), cornerRadius: 10);
        foreach (var plug in row)
            painter.Ellipse(plug, 12, 12, Metal);
    }

    /// <summary>The curve moved sideways by <paramref name="distance"/> along its normal, as a polyline; none if it is too short.</summary>
    private static PaintPath? Offset(WireCurve curve, double distance)
    {
        var samples = curve.Samples;
        if (samples.Count < 2)
            return null;
        PaintPathBuilder? builder = null;
        for (var i = 0; i < samples.Count; i++)
        {
            var before = samples[Math.Max(0, i - 1)].At;
            var after = samples[Math.Min(samples.Count - 1, i + 1)].At;
            var (dx, dy) = (after.X - before.X, after.Y - before.Y);
            var length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1e-6)
                continue;
            var point = new PaintPoint(samples[i].At.X + dy / length * distance, samples[i].At.Y - dx / length * distance);
            if (builder is null)
                builder = new PaintPathBuilder(point);
            else
                builder.LineTo(point);
        }

        return builder?.Build();
    }

    private static PaintPath Shifted(PaintPath path, PaintPoint by)
    {
        PaintPathBuilder? builder = null;
        foreach (var segment in path.Segments)
        {
            switch (segment)
            {
                case MoveTo move when builder is null: builder = new PaintPathBuilder(move.To + by); break;
                case CubicTo curve: builder!.CubicTo(curve.Control1 + by, curve.Control2 + by, curve.To + by); break;
                case LineTo line: builder!.LineTo(line.To + by); break;
            }
        }
        return builder?.Build() ?? path;
    }

    private static PaintColor Lighter(PaintColor colour) =>
        new((byte)(colour.R + (255 - colour.R) * 0.55), (byte)(colour.G + (255 - colour.G) * 0.55), (byte)(colour.B + (255 - colour.B) * 0.55), colour.A);

    private static bool Dip(IPainter painter, PartData data, DipPackage dip, PaintRectangle body, bool marked, string? name, double zoom)
    {
        var rows = dip.Width.RowSpacingMils();
        for (var number = 1; number <= painter.Pins.Count; number++)
        {
            if (!dip.HasLeg(number))
                continue;
            // Each leg runs from the body's edge into its hole.
            var pin = painter.Pins[number - 1];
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
            return false;
        var size = Math.Min(80, body.Height * 0.42);
        if (name is not null)
            WriteName(painter, name, body.Centre, size, body.Width * 0.9, zoom);
        else
            painter.Text(PaintText.Translated(data.NameKey), body.Centre, size, ChipMarking, TextAlignment.Centre);
        return name is not null;
    }

    /// <summary>A part with pins at places of its own: a plain body, each pin a leg of metal up to it.</summary>
    private static void Pattern(IPainter painter, PaintRectangle body)
    {
        foreach (var pin in painter.Pins)
            painter.Rectangle(new PaintRectangle(pin.X - 20, Math.Min(pin.Y, body.Bottom) - 14, 40, Math.Abs(body.Bottom - pin.Y) + 28), Metal);
        painter.Rectangle(body, ChipBody, new PaintStroke(ChipEdge, 8), cornerRadius: 12);
    }

    private static bool Module(IPainter painter, PartData data, PaintRectangle body, bool marked, string? name, double zoom)
    {
        painter.Rectangle(body, ModuleBody, new PaintStroke(Darker(ModuleBody), 10), cornerRadius: 20);
        foreach (var pin in painter.Pins)
        {
            painter.Rectangle(new PaintRectangle(pin.X - 40, pin.Y - 40, 80, 80), Darker(ModuleBody));
            painter.Rectangle(new PaintRectangle(pin.X - 16, pin.Y - 16, 32, 32), HeaderPin);
        }

        // A module with controls on it has its name above them; any other, across its middle.
        var hasControls = data.Controls.Any(control => control.Bounds is not null);
        if (!marked && !hasControls)
            return false;
        var at = hasControls ? new PaintPoint(body.Centre.X, body.Y + PackageGeometry.ModuleNameMargin / 2.0 + 20) : body.Centre;
        if (name is not null)
            WriteName(painter, name, at, 90, body.Width * 0.9, zoom);
        else
            painter.Text(PaintText.Translated(data.NameKey), at, 90, ChipMarking, TextAlignment.Centre);
        return name is not null;
    }

    /// <summary>An instrument's board, each header a black strip with a socket for each pin, where wires plug in.</summary>
    private static void Headers(IPainter painter, PartData data, HeaderPackage package, PaintRectangle body)
    {
        painter.Rectangle(body, InstrumentBody, new PaintStroke(Darker(InstrumentBody), 10), cornerRadius: 40);
        foreach (var header in package.Headers)
        {
            // A probe's ends are no header: its drawing shows its socket, and its lead where the end is.
            if (header.Pins.All(data.IsProbePin))
                continue;
            var first = header.PinAt(0);
            var last = header.PinAt(header.Pins.Count - 1);
            painter.Rectangle(PaintRectangle.Between(first, last).Inflate(48), HeaderBody);
        }
        for (var i = 0; i < painter.Pins.Count; i++)
        {
            var pin = painter.Pins[i];
            if (!data.IsProbePin(i + 1))
                painter.Rectangle(new PaintRectangle(pin.X - 22, pin.Y - 22, 44, 44), Darker(HeaderBody), new PaintStroke(Metal, 4));
        }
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

    private static void Holder(IPainter painter, IReadOnlyList<HoleData> holes, PaintRectangle body)
    {
        painter.Rectangle(body, BoardBody, new PaintStroke(BoardEdge, 10), cornerRadius: 40);

        // A groove where the widest gap between rows of holes is, if one is at least three pitches wide.
        var rows = holes.Select(hole => hole.YMils).Distinct().Order().ToList();
        var (gap, below) = (0, 0);
        for (var i = 1; i < rows.Count; i++)
        {
            if (rows[i] - rows[i - 1] > gap)
                (gap, below) = (rows[i] - rows[i - 1], rows[i]);
        }

        if (gap >= 3 * Pitch)
            painter.Rectangle(new PaintRectangle(body.X + 20, below - gap / 2.0 - 40, body.Width - 40, 80), Groove);

        foreach (var hole in holes)
            painter.Rectangle(new PaintRectangle(hole.XMils - 16, hole.YMils - 16, 32, 32), HoleColour, cornerRadius: 4);
    }

    private static PaintColor Darker(PaintColor colour) =>
        new((byte)(colour.R * 0.7), (byte)(colour.G * 0.7), (byte)(colour.B * 0.7), colour.A);
}
