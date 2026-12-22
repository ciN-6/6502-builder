namespace RetroComputer.Modding.Testing;

/// <summary>
/// A painter that draws nothing and records every call, so that a test can run a part's
/// <see cref="IPartDrawing.Draw"/> and check what it drew, with no view.
/// </summary>
public sealed class RecordingPainter : IPainter
{
    private readonly List<PaintCall> _calls = [];

    /// <param name="pins">Where the pins of the part being drawn are, pin <c>n</c> at index <c>n − 1</c>; none by default.</param>
    /// <param name="controls">The values of the part's controls, in the order its data declares them; none by default.</param>
    /// <param name="grade">The grade the part is placed at; none by default.</param>
    /// <param name="visuals">The values of the part's visual channels, for <see cref="IPartDrawing.DrawVisuals"/>; none by default.</param>
    /// <param name="reading">The part's reading, for <see cref="IPartDrawing.DrawVisuals"/>; none by default. It may be set again between two draws.</param>
    /// <param name="pixelsPerMil">How many pixels of the screen a thousandth of an inch takes; 1 by default.</param>
    /// <param name="overloads">How far each of the part's elements is overloaded, from 0 to 1, for <see cref="IPartDrawing.DrawVisuals"/>; none by default.</param>
    /// <param name="burntElements">The numbers of the part's elements that burnt out; none by default.</param>
    public RecordingPainter(
        IReadOnlyList<PaintPoint>? pins = null, IReadOnlyList<int>? controls = null, GradeData? grade = null, IReadOnlyList<double>? visuals = null,
        IReadOnlyList<double>? reading = null, double pixelsPerMil = 1, IReadOnlyList<double>? overloads = null, IReadOnlyList<int>? burntElements = null)
    {
        Overloads = [.. overloads ?? []];
        BurntElements = [.. burntElements ?? []];
        Reading = [.. reading ?? []];
        PixelsPerMil = pixelsPerMil;
        Pins = [.. pins ?? []];
        Controls = [.. controls ?? []];
        Grade = grade;
        Visuals = [.. visuals ?? []];
    }

    /// <inheritdoc/>
    public IReadOnlyList<double> Visuals { get; }

    /// <inheritdoc/>
    public IReadOnlyList<double> Overloads { get; }

    /// <inheritdoc/>
    public IReadOnlyList<int> BurntElements { get; }

    /// <summary>The part's reading; set it between two draws to give the drawing a new snapshot.</summary>
    public IReadOnlyList<double> Reading { get; set; }

    /// <summary>The view's clock, in seconds; set it between two draws to let time pass for a drawing that fades or blinks. It starts at 0.</summary>
    public double Seconds { get; set; }

    /// <summary>How many pixels of the screen a thousandth of an inch takes.</summary>
    public double PixelsPerMil { get; set; }

    /// <summary>What the drawing keeps from one draw to the next, as the view keeps it for a part placed: kept for as long as this painter lives.</summary>
    public T State<T>() where T : class, new()
    {
        if (!_states.TryGetValue(typeof(T), out var state))
            _states[typeof(T)] = state = new T();
        return (T)state;
    }

    private readonly Dictionary<Type, object> _states = [];

    /// <summary>Forgets the calls recorded so far, to record the next draw alone; what the drawing keeps (<see cref="State{T}"/>) stays.</summary>
    public void Clear() => _calls.Clear();

    /// <inheritdoc/>
    public IReadOnlyList<PaintPoint> Pins { get; }

    /// <inheritdoc/>
    public IReadOnlyList<int> Controls { get; }

    /// <inheritdoc/>
    public GradeData? Grade { get; }

    /// <summary>The calls made so far, in order.</summary>
    public IReadOnlyList<PaintCall> Calls => _calls;

    /// <inheritdoc/>
    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => _calls.Add(new LineCall(from, to, stroke));

    /// <inheritdoc/>
    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0) =>
        _calls.Add(new RectangleCall(rectangle, fill, stroke, cornerRadius));

    /// <inheritdoc/>
    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
        _calls.Add(new EllipseCall(centre, radiusX, radiusY, fill, stroke));

    /// <inheritdoc/>
    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null) => _calls.Add(new PathCall(path, fill, stroke));

    /// <inheritdoc/>
    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left) =>
        _calls.Add(new TextCall(text, at, size, colour, alignment));
}

/// <summary>A call recorded by a <see cref="RecordingPainter"/>.</summary>
public abstract record PaintCall;

/// <summary><see cref="IPainter.Line"/>.</summary>
public sealed record LineCall(PaintPoint From, PaintPoint To, PaintStroke Stroke) : PaintCall;

/// <summary><see cref="IPainter.Rectangle"/>.</summary>
public sealed record RectangleCall(PaintRectangle Rectangle, PaintColor? Fill, PaintStroke? Stroke, double CornerRadius) : PaintCall;

/// <summary><see cref="IPainter.Ellipse"/>.</summary>
public sealed record EllipseCall(PaintPoint Centre, double RadiusX, double RadiusY, PaintColor? Fill, PaintStroke? Stroke) : PaintCall;

/// <summary><see cref="IPainter.Path"/>.</summary>
public sealed record PathCall(PaintPath Path, PaintColor? Fill, PaintStroke? Stroke) : PaintCall;

/// <summary><see cref="IPainter.Text"/>.</summary>
public sealed record TextCall(PaintText Text, PaintPoint At, double Size, PaintColor Colour, TextAlignment Alignment) : PaintCall;
