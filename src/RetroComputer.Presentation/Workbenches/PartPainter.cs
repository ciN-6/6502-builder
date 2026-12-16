using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Hands a part's drawing a painter in the part's own coordinates: every point it draws is moved by the
/// part's origin on the workbench before it reaches the painter underneath.
/// </summary>
/// <param name="workbench">The painter in the workbench's coordinates.</param>
/// <param name="origin">The part's origin on the workbench.</param>
/// <param name="pins">Where its pins are on the workbench.</param>
/// <param name="controls">The values of its controls, as the build holds them; none by default.</param>
/// <param name="grade">The grade it is placed at; none by default.</param>
/// <param name="visuals">The values of its visual channels, for its visuals' drawing; none by default.</param>
public sealed class PartPainter(
    IPainter workbench, PaintPoint origin, IReadOnlyList<PaintPoint> pins, IReadOnlyList<int>? controls = null, GradeData? grade = null,
    IReadOnlyList<double>? visuals = null) : IPainter
{
    /// <summary>The pins, from the part's origin.</summary>
    public IReadOnlyList<PaintPoint> Pins { get; } = [.. pins.Select(pin => pin - origin)];

    /// <inheritdoc/>
    public IReadOnlyList<int> Controls { get; } = controls ?? [];

    /// <inheritdoc/>
    public GradeData? Grade { get; } = grade;

    /// <inheritdoc/>
    public IReadOnlyList<double> Visuals { get; } = visuals ?? [];

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => workbench.Line(from + origin, to + origin, stroke);

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0) =>
        workbench.Rectangle(rectangle with { X = rectangle.X + origin.X, Y = rectangle.Y + origin.Y }, fill, stroke, cornerRadius);

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
        workbench.Ellipse(centre + origin, radiusX, radiusY, fill, stroke);

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null) => workbench.Path(Moved(path), fill, stroke);

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left) =>
        workbench.Text(text, at + origin, size, colour, alignment);

    private PaintPath Moved(PaintPath path)
    {
        if (origin == default)
            return path;

        PaintPathBuilder? builder = null;
        foreach (var segment in path.Segments)
        {
            switch (segment)
            {
                case MoveTo move when builder is null: builder = new PaintPathBuilder(move.To + origin); break;
                case MoveTo move: builder.MoveTo(move.To + origin); break;
                case LineTo line: builder!.LineTo(line.To + origin); break;
                case ArcTo arc: builder!.ArcTo(arc.To + origin, arc.RadiusX, arc.RadiusY, arc.Clockwise, arc.IsLargeArc); break;
                case QuadraticTo curve: builder!.QuadraticTo(curve.Control + origin, curve.To + origin); break;
                case CubicTo curve: builder!.CubicTo(curve.Control1 + origin, curve.Control2 + origin, curve.To + origin); break;
                case ClosePath: builder!.Close(); break;
            }
        }

        return builder?.Build() ?? path;
    }
}
