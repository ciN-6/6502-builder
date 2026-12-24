using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// What the view shows of a damaged chip, for every chip with no code of its own: a crack across its body that grows at each
/// step of damage (<c>TopologyPart.DamageStep</c>, 1 to 3): a short break, then a longer one with a branch, then a long one
/// with several. It says nothing in words and has no tooltip (ADR-0004: the game does not name the mistake), and it is a function
/// of the step alone, so it needs no clock. The burn mark of a chip burnt out replaces it. It is drawn on the workbench's painter,
/// in the workbench's coordinates, whichever way the part is turned.
/// </summary>
public static class ChipCrackPainter
{
    /// <summary>The colour of the crack's light edge, which is what the eye sees against a dark body.</summary>
    public static readonly PaintColor Colour = new(0xD6, 0xD2, 0xC8, 0xE0);

    private static readonly PaintColor Shadow = new(0x06, 0x06, 0x08, 0xD0);

    /// <summary>
    /// The main break, in units of the body's narrow side: across it (from one long edge to the other), and along it, from a
    /// point a little off the middle, so that it does not cross the chip's marking.
    /// </summary>
    private static readonly (double Along, double Across)[] Main =
    [
        (0.00, -0.50), (0.14, -0.36), (0.04, -0.22), (0.20, -0.06), (0.08, 0.10), (0.24, 0.28), (0.14, 0.50),
    ];

    /// <summary>The branches, each leaving a point of the main break, with the step it appears at.</summary>
    private static readonly (int Step, int From, (double Along, double Across) To)[] Branches =
    [
        (2, 3, (0.40, 0.00)),
        (3, 1, (-0.16, -0.30)),
        (3, 4, (-0.12, 0.26)),
        (3, 5, (0.44, 0.40)),
    ];

    /// <summary>How many points of the main break each step reaches: a short break, then most of the way across, then right across.</summary>
    private static readonly int[] Reach = [0, 3, 5, 7];

    /// <summary>Draws the crack of a chip at a step of damage over its body; nothing for a step under 1.</summary>
    public static void Draw(IPainter workbench, PaintRectangle body, int step)
    {
        if (step < 1)
            return;
        step = Math.Min(step, Reach.Length - 1);

        // The crack runs across the narrow side of the body, whichever way the chip is turned.
        var narrow = Math.Min(body.Width, body.Height);
        var lengthwise = body.Width >= body.Height;
        var centre = body.Centre;
        var side = Math.Max(body.Width, body.Height);
        var offset = Math.Min(0.3 * side, 0.5 * side - 0.46 * narrow);
        PaintPoint At((double Along, double Across) point) => lengthwise
            ? new(centre.X + offset + point.Along * narrow, centre.Y + point.Across * narrow)
            : new(centre.X + point.Across * narrow, centre.Y + offset + point.Along * narrow);

        var width = Math.Max(6, narrow * 0.035);
        var light = new PaintStroke(Colour, width, RoundCaps: true);
        var dark = new PaintStroke(Shadow, width * 1.8, RoundCaps: true);
        for (var p = 1; p < Reach[step]; p++)
            Segment(workbench, At(Main[p - 1]), At(Main[p]), light, dark, width);

        foreach (var (appearsAt, from, to) in Branches)
        {
            if (step >= appearsAt)
                Segment(workbench, At(Main[from]), At(to), light, dark, width);
        }
    }

    private static void Segment(IPainter workbench, PaintPoint from, PaintPoint to, PaintStroke light, PaintStroke dark, double width)
    {
        // The dark edge first, a little aside, so the crack looks cut into the package.
        workbench.Line(new PaintPoint(from.X + width, from.Y + width), new PaintPoint(to.X + width, to.Y + width), dark);
        workbench.Line(from, to, light);
    }
}
