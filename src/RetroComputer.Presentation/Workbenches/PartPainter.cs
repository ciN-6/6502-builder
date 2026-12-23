using RetroComputer.Game;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Hands a part's drawing a painter in the part's own coordinates: every point it draws is turned by the part's
/// Orientation, then moved by the part's origin on the workbench, before it reaches the painter underneath. The drawing
/// never sees the Orientation: radii of ellipses and arcs swap with a quarter turn, and texts turn with the part when the
/// painter underneath can turn them (<see cref="IOrientedTextPainter"/>), upside down at a half turn like a silkscreen.
/// </summary>
/// <param name="workbench">The painter in the workbench's coordinates.</param>
/// <param name="origin">The part's origin on the workbench.</param>
/// <param name="pins">Where its pins are on the workbench.</param>
/// <param name="controls">The values of its controls, as the build holds them; none by default.</param>
/// <param name="grade">The grade it is placed at; none by default.</param>
/// <param name="visuals">The values of its visual channels, for its visuals' drawing; none by default.</param>
/// <param name="orientation">Which way the part is turned around its origin; none by default.</param>
/// <param name="reading">The values of its reading, for its visuals' drawing; none by default.</param>
/// <param name="seconds">The time of the view's clock; 0 by default.</param>
/// <param name="pixelsPerMil">How many pixels of the screen a thousandth of an inch takes; 1 by default.</param>
/// <param name="states">What the part's drawings keep from one frame to the next; none kept by default.</param>
/// <param name="overloads">How far each of its elements is overloaded, for its visuals' drawing; none by default.</param>
/// <param name="burntElements">The numbers of its elements that burnt out; none by default.</param>
public sealed class PartPainter(
    IPainter workbench, PaintPoint origin, IReadOnlyList<PaintPoint> pins, IReadOnlyList<int>? controls = null, GradeData? grade = null,
    IReadOnlyList<double>? visuals = null, Orientation orientation = Orientation.None, IReadOnlyList<double>? reading = null,
    double seconds = 0, double pixelsPerMil = 1, Dictionary<Type, object>? states = null, IReadOnlyList<double>? overloads = null,
    IReadOnlyList<int>? burntElements = null) : IPainter
{
    /// <summary>The pins, from the part's origin, in the part's own coordinates, as if it were not turned.</summary>
    public IReadOnlyList<PaintPoint> Pins { get; } = [.. pins.Select(pin => orientation.Unrotate(pin - origin))];

    /// <inheritdoc/>
    public IReadOnlyList<int> Controls { get; } = controls ?? [];

    /// <inheritdoc/>
    public GradeData? Grade { get; } = grade;

    /// <inheritdoc/>
    public IReadOnlyList<double> Visuals { get; } = visuals ?? [];

    /// <inheritdoc/>
    public IReadOnlyList<double> Overloads { get; } = overloads ?? [];

    /// <inheritdoc/>
    public IReadOnlyList<int> BurntElements { get; } = burntElements ?? [];

    /// <inheritdoc/>
    public IReadOnlyList<double> Reading { get; } = reading ?? [];

    /// <inheritdoc/>
    public double Seconds { get; } = seconds;

    /// <inheritdoc/>
    public double PixelsPerMil { get; } = pixelsPerMil;

    /// <inheritdoc/>
    public T State<T>() where T : class, new()
    {
        if (states is null)
            return new T();
        if (!states.TryGetValue(typeof(T), out var state))
            states[typeof(T)] = state = new T();
        return (T)state;
    }

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => workbench.Line(At(from), At(to), stroke);

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0)
    {
        var turned = orientation.Rotate(rectangle);
        workbench.Rectangle(turned with { X = turned.X + origin.X, Y = turned.Y + origin.Y }, fill, stroke, cornerRadius);
    }

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null)
    {
        var (rx, ry) = orientation.SwapsAxes() ? (radiusY, radiusX) : (radiusX, radiusY);
        workbench.Ellipse(At(centre), rx, ry, fill, stroke);
    }

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null) => workbench.Path(Moved(path), fill, stroke);

    /// <summary>
    /// Whether texts are dropped: set while a chip's own drawing runs when the player gave the chip a <b>Name</b>, which is written
    /// in place of everything the drawing writes on it (its maker, its marking, its grade).
    /// </summary>
    public bool SuppressText { get; set; }

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left)
    {
        if (SuppressText)
            return;
        if (orientation != Orientation.None && workbench is IOrientedTextPainter oriented)
            oriented.Text(text, At(at), size, colour, alignment, orientation);
        else
            workbench.Text(text, At(at), size, colour, alignment);
    }

    /// <summary>A point of the part, turned and moved onto the workbench.</summary>
    private PaintPoint At(PaintPoint point) => orientation.Rotate(point) + origin;

    private PaintPath Moved(PaintPath path)
    {
        if (origin == default && orientation == Orientation.None)
            return path;

        var swap = orientation.SwapsAxes();
        PaintPathBuilder? builder = null;
        foreach (var segment in path.Segments)
        {
            switch (segment)
            {
                case MoveTo move when builder is null: builder = new PaintPathBuilder(At(move.To)); break;
                case MoveTo move: builder.MoveTo(At(move.To)); break;
                case LineTo line: builder!.LineTo(At(line.To)); break;
                case ArcTo arc:
                    builder!.ArcTo(At(arc.To), swap ? arc.RadiusY : arc.RadiusX, swap ? arc.RadiusX : arc.RadiusY, arc.Clockwise, arc.IsLargeArc);
                    break;
                case QuadraticTo curve: builder!.QuadraticTo(At(curve.Control), At(curve.To)); break;
                case CubicTo curve: builder!.CubicTo(At(curve.Control1), At(curve.Control2), At(curve.To)); break;
                case ClosePath: builder!.Close(); break;
            }
        }

        return builder?.Build() ?? path;
    }
}

/// <summary>
/// A painter in the workbench's coordinates that can turn a text by quarter turns, for a part turned on the workbench. It
/// belongs to the view: a mod's drawing never sees it, and its <see cref="IPainter"/> stays as it is.
/// </summary>
public interface IOrientedTextPainter : IPainter
{
    /// <summary>Draws a text turned by <paramref name="orientation"/> around <paramref name="at"/>, laid out as <see cref="IPainter.Text"/> lays it out.</summary>
    void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment, Orientation orientation);
}
