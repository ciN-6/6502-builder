using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// The curve a wire is drawn along, from one end to the other through its Bends: a centripetal Catmull-Rom spline, which
/// passes through every point with no loop and no marked overshoot, as cubic Béziers. A wire with no Bend sags a little
/// instead of running straight, in proportion to its length up to a ceiling, always towards the same side of the screen,
/// whichever end it was drawn from: parallel wires stay parallel. There is no physics: the same points always give the same
/// curve, and the sag is only drawn, never counted in the wire's length. Points are in thousandths of an inch.
/// </summary>
public sealed class WireCurve
{
    /// <summary>How far a wire with no Bend sags at its middle, as a fraction of its length.</summary>
    public const double SagRatio = 0.08;

    /// <summary>How far a wire with no Bend sags at most, in thousandths of an inch.</summary>
    public const double MaxSagMils = 120;

    /// <summary>How many straight pieces each Bézier is cut into to find what is near the curve.</summary>
    private const int SamplesPerSegment = 16;

    private WireCurve(PaintPoint start, IReadOnlyList<CubicTo> segments)
    {
        Start = start;
        Segments = segments;
        var samples = new List<(PaintPoint, int)> { (start, 0) };
        var from = start;
        for (var i = 0; i < segments.Count; i++)
        {
            for (var step = 1; step <= SamplesPerSegment; step++)
                samples.Add((PointOn(from, segments[i], step / (double)SamplesPerSegment), i));
            from = segments[i].To;
        }
        Samples = samples;
    }

    /// <summary>Where it starts: the wire's first end.</summary>
    public PaintPoint Start { get; }

    /// <summary>Its Béziers, end to end, one from each point to the next.</summary>
    public IReadOnlyList<CubicTo> Segments { get; }

    /// <summary>
    /// Points along it, the start first, each with the index of the Bézier it lies on: a Bézier <c>i</c> runs from the
    /// wire's point <c>i</c> to its point <c>i + 1</c>, so a Bend added there goes at index <c>i</c> of the Bends.
    /// </summary>
    public IReadOnlyList<(PaintPoint At, int Segment)> Samples { get; }

    /// <summary>Where it ends: the wire's other end.</summary>
    public PaintPoint End => Segments.Count > 0 ? Segments[^1].To : Start;

    /// <summary>
    /// The curve through <paramref name="points"/>: a wire's first end, its Bends, its other end. A point flagged in
    /// <paramref name="corners"/> (parallel to <paramref name="points"/>, none for no Corner) is a Corner: the curve turns
    /// sharply there, straight to the next Corner or end, and curved on the side of a soft Bend, never overshooting it.
    /// </summary>
    public static WireCurve Through(IReadOnlyList<PaintPoint> points, IReadOnlyList<bool>? corners = null)
    {
        // Points at the same place do not break it.
        var distinct = new List<PaintPoint>(points.Count);
        var sharp = new List<bool>(points.Count);
        for (var i = 0; i < points.Count; i++)
        {
            if (distinct.Count != 0 && SquaredDistance(distinct[^1], points[i]) <= 1e-6)
                continue;
            distinct.Add(points[i]);
            sharp.Add(corners is not null && i < corners.Count && corners[i]);
        }

        // The ends are as sharp as a Corner: nothing carries the curve beyond them.
        if (sharp.Count > 0)
            sharp[0] = sharp[^1] = true;

        if (distinct.Count == 0)
            return new WireCurve(default, []);
        if (distinct.Count == 1)
            return new WireCurve(distinct[0], []);
        if (distinct.Count == 2)
            return Sagging(distinct[0], distinct[1]);

        var segments = new List<CubicTo>(distinct.Count - 1);
        for (var i = 0; i + 1 < distinct.Count; i++)
        {
            if (sharp[i] && sharp[i + 1])
            {
                // Between two Corners, or a Corner and an end: straight.
                segments.Add(Straight(distinct[i], distinct[i + 1]));
                continue;
            }

            // Beyond either end or Corner, the point mirrored across it, so that the curve reads the same both ways.
            var p0 = i > 0 && !sharp[i] ? distinct[i - 1] : Mirror(distinct[i + 1], distinct[i]);
            var p3 = i + 2 < distinct.Count && !sharp[i + 1] ? distinct[i + 2] : Mirror(distinct[i], distinct[i + 1]);
            segments.Add(CatmullRom(p0, distinct[i], distinct[i + 1], p3));
        }

        return new WireCurve(distinct[0], segments);
    }

    /// <summary>The curve as a path, to draw.</summary>
    public PaintPath ToPath()
    {
        var builder = new PaintPathBuilder(Start);
        foreach (var segment in Segments)
            builder.CubicTo(segment.Control1, segment.Control2, segment.To);
        return builder.Build();
    }

    /// <summary>
    /// The curve with <paramref name="mils"/> taken off each end, roughly along it, where the stripped ends of a wire show;
    /// the whole curve when it is too short.
    /// </summary>
    public WireCurve Trimmed(double mils)
    {
        if (Segments.Count == 0)
            return this;

        var segments = Segments.ToList();
        var start = Start;
        var firstLength = Length(start, segments[0]);
        var lastFrom = segments.Count > 1 ? segments[^2].To : start;
        var lastLength = Length(lastFrom, segments[^1]);
        if (firstLength < 3 * mils || lastLength < 3 * mils)
            return this;

        // The last first, so that a single segment is cut at both ends of the same Bézier.
        var (lastHead, _) = Split(lastFrom, segments[^1], 1 - mils / lastLength);
        segments[^1] = lastHead;
        var t = mils / firstLength;
        if (segments.Count == 1)
            t = mils / (firstLength - mils);
        var (head, tail) = Split(start, segments[0], t);
        segments[0] = tail;
        return new WireCurve(head.To, segments);
    }

    /// <summary>How far <paramref name="point"/> is from the curve.</summary>
    public double DistanceTo(PaintPoint point)
    {
        var best = double.MaxValue;
        for (var i = 1; i < Samples.Count; i++)
            best = Math.Min(best, DistanceToSegment(point, Samples[i - 1].At, Samples[i].At));
        return Samples.Count == 1 ? Math.Sqrt(SquaredDistance(point, Start)) : best;
    }

    /// <summary>The Bézier of the curve nearest <paramref name="point"/>: a Bend added there goes at this index.</summary>
    public int SegmentNearest(PaintPoint point)
    {
        var (best, segment) = (double.MaxValue, 0);
        for (var i = 1; i < Samples.Count; i++)
        {
            var distance = DistanceToSegment(point, Samples[i - 1].At, Samples[i].At);
            if (distance < best)
                (best, segment) = (distance, Samples[i].Segment);
        }
        return segment;
    }

    /// <summary>A wire with no Bend: a slight arc, sagging towards the bottom of the screen, or its right for an upright wire.</summary>
    private static WireCurve Sagging(PaintPoint from, PaintPoint to)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        var normal = new PaintPoint(-dy / length, dx / length);
        if (normal.Y < -1e-9 || (Math.Abs(normal.Y) <= 1e-9 && normal.X < 0))
            normal = new PaintPoint(-normal.X, -normal.Y);

        // A cubic whose two controls sit 4/3 of the sag off the chord sags by exactly the sag at its middle.
        var push = Math.Min(length * SagRatio, MaxSagMils) * 4 / 3;
        var offset = new PaintPoint(normal.X * push, normal.Y * push);
        var c1 = new PaintPoint(from.X + dx / 3, from.Y + dy / 3) + offset;
        var c2 = new PaintPoint(from.X + 2 * dx / 3, from.Y + 2 * dy / 3) + offset;
        return new WireCurve(from, [new CubicTo(c1, c2, to)]);
    }

    /// <summary>A Bézier that runs straight from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static CubicTo Straight(PaintPoint from, PaintPoint to) => new(Lerp(from, to, 1.0 / 3), Lerp(from, to, 2.0 / 3), to);

    /// <summary>The Bézier from <paramref name="p1"/> to <paramref name="p2"/> of a centripetal Catmull-Rom spline.</summary>
    private static CubicTo CatmullRom(PaintPoint p0, PaintPoint p1, PaintPoint p2, PaintPoint p3)
    {
        var d1 = Math.Pow(SquaredDistance(p0, p1), 0.25);
        var d2 = Math.Pow(SquaredDistance(p1, p2), 0.25);
        var d3 = Math.Pow(SquaredDistance(p2, p3), 0.25);

        var c1 = d1 < 1e-9
            ? p1
            : Scale(Add(Add(Scale(p2, d1 * d1), Scale(p0, -d2 * d2)), Scale(p1, 2 * d1 * d1 + 3 * d1 * d2 + d2 * d2)), 1 / (3 * d1 * (d1 + d2)));
        var c2 = d3 < 1e-9
            ? p2
            : Scale(Add(Add(Scale(p1, d3 * d3), Scale(p3, -d2 * d2)), Scale(p2, 2 * d3 * d3 + 3 * d3 * d2 + d2 * d2)), 1 / (3 * d3 * (d3 + d2)));
        return new CubicTo(c1, c2, p2);
    }

    private static PaintPoint PointOn(PaintPoint from, CubicTo segment, double t)
    {
        var u = 1 - t;
        return Add(Add(Scale(from, u * u * u), Scale(segment.Control1, 3 * u * u * t)),
            Add(Scale(segment.Control2, 3 * u * t * t), Scale(segment.To, t * t * t)));
    }

    private static (CubicTo Head, CubicTo Tail) Split(PaintPoint from, CubicTo segment, double t)
    {
        var a = Lerp(from, segment.Control1, t);
        var b = Lerp(segment.Control1, segment.Control2, t);
        var c = Lerp(segment.Control2, segment.To, t);
        var ab = Lerp(a, b, t);
        var bc = Lerp(b, c, t);
        var middle = Lerp(ab, bc, t);
        return (new CubicTo(a, ab, middle), new CubicTo(bc, c, segment.To));
    }

    private static double Length(PaintPoint from, CubicTo segment)
    {
        var length = 0.0;
        var previous = from;
        for (var step = 1; step <= SamplesPerSegment; step++)
        {
            var next = PointOn(from, segment, step / (double)SamplesPerSegment);
            length += Math.Sqrt(SquaredDistance(previous, next));
            previous = next;
        }
        return length;
    }

    private static PaintPoint Mirror(PaintPoint point, PaintPoint across) => new(2 * across.X - point.X, 2 * across.Y - point.Y);

    private static PaintPoint Lerp(PaintPoint a, PaintPoint b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static PaintPoint Add(PaintPoint a, PaintPoint b) => new(a.X + b.X, a.Y + b.Y);

    private static PaintPoint Scale(PaintPoint point, double factor) => new(point.X * factor, point.Y * factor);

    private static double SquaredDistance(PaintPoint a, PaintPoint b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    private static double DistanceToSegment(PaintPoint point, PaintPoint a, PaintPoint b)
    {
        var length = SquaredDistance(a, b);
        if (length == 0)
            return Math.Sqrt(SquaredDistance(point, a));
        var t = Math.Clamp(((point.X - a.X) * (b.X - a.X) + (point.Y - a.Y) * (b.Y - a.Y)) / length, 0, 1);
        return Math.Sqrt(SquaredDistance(point, new PaintPoint(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y))));
    }
}
