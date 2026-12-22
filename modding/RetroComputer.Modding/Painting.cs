namespace RetroComputer.Modding;

/// <summary>
/// What a part draws itself with, with no graphics toolkit: lines, rectangles, ellipses, paths and text.
/// The view implements it directly over its own drawing surface, on the UI thread, never in the simulation.
/// </summary>
/// <remarks>
/// Coordinates are in thousandths of an inch from the part's origin, x to the right and y down: the
/// origin of a DIP or a module is its pin 1, that of a part with two leads its first lead, that of a part
/// with holes the origin its holes are given from. <see cref="Pins"/> says where each pin of the part is.
/// The package declared in the part's data is drawn first; <see cref="IPartDrawing.Draw"/> draws over it.
/// </remarks>
public interface IPainter
{
    /// <summary>Where each pin of the part being drawn is, pin <c>n</c> at index <c>n − 1</c>; empty for a part with no pins.</summary>
    IReadOnlyList<PaintPoint> Pins { get; }

    /// <summary>
    /// The value of each of the part's controls as the build holds it, in the order its data declares them (see
    /// <see cref="ControlData"/>); empty for a part with none, or a painter that does not know them.
    /// </summary>
    IReadOnlyList<int> Controls => [];

    /// <summary>The grade the part is placed at, or <see langword="null"/>.</summary>
    GradeData? Grade => null;

    /// <summary>
    /// The value of each of the part's visual channels, in the order its data declares them (see
    /// <see cref="PartData.VisualChannels"/>), averaged since the snapshot before: an LED's brightness. Given only to
    /// <see cref="IPartDrawing.DrawVisuals"/>; empty elsewhere, and while the workbench is switched off.
    /// </summary>
    IReadOnlyList<double> Visuals => [];

    /// <summary>
    /// How far each of the part's elements is overloaded, from 0 (not at all) to 1 (burnt out), in the order of the
    /// element numbers (<see cref="PartData.ElementCount"/>): what an element that shines too bright shows. Given only to
    /// <see cref="IPartDrawing.DrawVisuals"/>; empty elsewhere, and while the workbench is switched off.
    /// </summary>
    IReadOnlyList<double> Overloads => [];

    /// <summary>
    /// The numbers of the part's elements that burnt out, in order; empty for an intact part, and for a painter that does
    /// not know them. Given to <see cref="IPartDrawing.Draw"/> and <see cref="IPartDrawing.DrawVisuals"/>, switched on or off.
    /// </summary>
    IReadOnlyList<int> BurntElements => [];

    /// <summary>
    /// The part's reading, for an instrument: its <see cref="PartData.Reading"/>'s values as of the last snapshot, field after
    /// field in the layout's order (<see cref="ReadingLayout.Offset"/>), as its chip last wrote them. Given only to
    /// <see cref="IPartDrawing.DrawVisuals"/>, while the workbench is switched on; empty elsewhere, and for a part with no reading.
    /// </summary>
    IReadOnlyList<double> Reading => [];

    /// <summary>
    /// The time of the view's own clock, in seconds, at the frame being drawn: it only grows, from an origin that means
    /// nothing, and is the same for every part of a frame. For an effect of the view alone, such as a fade or a blink: what a
    /// drawing shows over time must follow it, never the number of frames, so that it looks the same at 30 and at 144 frames a
    /// second. It is not simulated time: the simulation, the Reading and the judges never depend on it. 0 for a painter with no clock.
    /// </summary>
    double Seconds => 0;

    /// <summary>
    /// How many pixels of the screen a thousandth of an inch takes at the zoom of the workbench: what a drawing needs to
    /// leave out what is too small to see. 1 for a painter that does not know.
    /// </summary>
    double PixelsPerMil => 1;

    /// <summary>
    /// What the drawing keeps of this part from one frame to the next, such as the level of each pixel of a fade: one object
    /// of type <typeparamref name="T"/> for each part placed and each drawing, made the first time it is asked for. It is
    /// the view's and lives only as long as the view: it is never saved, and the simulation never sees it. A painter that
    /// keeps nothing gives a new one each time.
    /// </summary>
    T State<T>() where T : class, new() => new();

    /// <summary>A straight line.</summary>
    void Line(PaintPoint from, PaintPoint to, PaintStroke stroke);

    /// <summary>A rectangle, filled, outlined or both, its corners rounded by <paramref name="cornerRadius"/>.</summary>
    void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0);

    /// <summary>An ellipse around <paramref name="centre"/>, filled, outlined or both.</summary>
    void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null);

    /// <summary>A path, filled, outlined or both.</summary>
    void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null);

    /// <summary>
    /// A line of text: translated and formatted for the player's language when it is a key, shown as is
    /// when it is a marking.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="at">Where it is anchored: the middle of its height, on its left end, centre or right end as <paramref name="alignment"/> says.</param>
    /// <param name="size">The height of its letters, in thousandths of an inch.</param>
    /// <param name="colour">Its colour.</param>
    /// <param name="alignment">Which end of the text <paramref name="at"/> is.</param>
    void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left);
}

/// <summary>A part's drawing of its own, over its package: markings, a face, what its reading shows.</summary>
/// <remarks>
/// It runs on the UI thread each time the view redraws the build, never in the simulation, so it must not
/// touch the part's chip. If it throws, the view draws the package alone and writes the exception to its log.
/// </remarks>
public interface IPartDrawing
{
    /// <summary>Draws the part over its package.</summary>
    void Draw(IPainter painter);

    /// <summary>
    /// Draws what its visual channels show, <see cref="IPainter.Visuals"/>, such as an LED's glow, over the build: the
    /// view calls it at each frame while the workbench is switched on, in the layer of the electrical state, never
    /// for a part with neither a visual channel nor a reading (<see cref="IPainter.Reading"/>). Does nothing by default.
    /// </summary>
    void DrawVisuals(IPainter painter) { }

    /// <summary>
    /// Draws the mark a burnt-out part keeps (<see cref="IPainter.BurntElements"/>), over what <see cref="Draw"/> drew, where
    /// the view draws it by default for every part. Returns <see langword="true"/> to replace the view's mark with its own,
    /// <see langword="false"/> (the default, drawing nothing) to keep it.
    /// </summary>
    bool DrawBurntMark(IPainter painter) => false;

    /// <summary>
    /// Draws the cloud of smoke of a part that has just burnt out, <paramref name="age"/> seconds after it did, for the
    /// <see cref="BurnOutEffects.SmokeSeconds"/> it lasts, in the layer of the electrical state. Returns
    /// <see langword="true"/> to replace the view's smoke with its own, <see langword="false"/> (the default, drawing nothing) to keep it.
    /// The age is the view's own time, never the number of frames: it looks the same at 30 and at 144 frames a second.
    /// </summary>
    bool DrawSmoke(IPainter painter, double age) => false;
}

/// <summary>What the view shows when a part burns out, for every part, with no code from the part.</summary>
public static class BurnOutEffects
{
    /// <summary>How long the smoke lasts, in seconds of the view's clock.</summary>
    public const double SmokeSeconds = 3;
}

/// <summary>A point, in thousandths of an inch.</summary>
public readonly record struct PaintPoint(double X, double Y)
{
    public static PaintPoint operator +(PaintPoint a, PaintPoint b) => new(a.X + b.X, a.Y + b.Y);

    public static PaintPoint operator -(PaintPoint a, PaintPoint b) => new(a.X - b.X, a.Y - b.Y);
}

/// <summary>A rectangle, in thousandths of an inch, from its top left corner.</summary>
public readonly record struct PaintRectangle(double X, double Y, double Width, double Height)
{
    /// <summary>The rectangle between two corners, in any order.</summary>
    public static PaintRectangle Between(PaintPoint a, PaintPoint b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    public double Right => X + Width;

    public double Bottom => Y + Height;

    public PaintPoint Centre => new(X + Width / 2, Y + Height / 2);

    /// <summary>The same rectangle grown by <paramref name="margin"/> on every side.</summary>
    public PaintRectangle Inflate(double margin) => new(X - margin, Y - margin, Width + 2 * margin, Height + 2 * margin);

    /// <summary>Whether the point is inside, edges included.</summary>
    public bool Contains(PaintPoint point) => point.X >= X && point.X <= Right && point.Y >= Y && point.Y <= Bottom;
}

/// <summary>A colour, opaque unless an alpha below 255 is given.</summary>
public readonly record struct PaintColor(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>The same colour with another alpha.</summary>
    public PaintColor WithAlpha(byte alpha) => this with { A = alpha };
}

/// <summary>How a line or an outline is drawn: its colour and thickness, in thousandths of an inch.</summary>
/// <param name="RoundCaps">Whether its ends are rounded, as a wire's, rather than cut square.</param>
public readonly record struct PaintStroke(PaintColor Colour, double Thickness, bool RoundCaps = false);

/// <summary>Which end of a text its anchor point is.</summary>
public enum TextAlignment
{
    Left,
    Centre,
    Right,
}

/// <summary>
/// A text a part draws: a key the view translates and formats with typed arguments, or a marking shown as
/// is (a chip's silkscreen, a pin name), which is never translated.
/// </summary>
public sealed record PaintText
{
    private PaintText(string text, bool isKey, IReadOnlyList<TextArgument> arguments)
    {
        Text = text;
        IsKey = isKey;
        Arguments = arguments;
    }

    /// <summary>The key, or the marking.</summary>
    public string Text { get; }

    /// <summary>Whether <see cref="Text"/> is a key to translate.</summary>
    public bool IsKey { get; }

    /// <summary>The arguments of the key's message; none for a marking.</summary>
    public IReadOnlyList<TextArgument> Arguments { get; }

    /// <summary>The same kind of text, the same text, the same arguments in the same order.</summary>
    public bool Equals(PaintText? other) =>
        other is not null && Text == other.Text && IsKey == other.IsKey && Arguments.SequenceEqual(other.Arguments);

    public override int GetHashCode() => HashCode.Combine(Text, IsKey, Arguments.Count);

    /// <summary>A key, translated and formatted in the player's language with its arguments.</summary>
    public static PaintText Translated(string key, params IReadOnlyList<TextArgument> arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return new PaintText(key, isKey: true, [.. arguments]);
    }

    /// <summary>A marking, shown as is.</summary>
    public static PaintText Raw(string marking)
    {
        ArgumentNullException.ThrowIfNull(marking);
        return new PaintText(marking, isKey: false, []);
    }
}

/// <summary>A named, typed argument of a translated <see cref="PaintText"/>.</summary>
/// <param name="Name">Its name in the message, such as <c>frequency</c> for <c>{frequency}</c>.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Text">The raw text, the key, or the unit's symbol of a quantity.</param>
/// <param name="Value">The number of a number or a quantity.</param>
/// <param name="Decimals">How many decimals a number or a quantity is shown with.</param>
public sealed record TextArgument(string Name, TextArgumentKind Kind, string Text, double Value, int Decimals)
{
    /// <summary>An identifier shown as is (<c>a13</c>, <c>74HC161</c>).</summary>
    public static TextArgument Raw(string name, string text) => new(name, TextArgumentKind.Raw, text, 0, 0);

    /// <summary>A key, translated in the player's language.</summary>
    public static TextArgument Key(string name, string key) => new(name, TextArgumentKind.Key, key, 0, 0);

    /// <summary>A number, formatted for the language.</summary>
    public static TextArgument Number(string name, double value, int decimals = 0) =>
        new(name, TextArgumentKind.Number, "", value, decimals);

    /// <summary>A number with a unit, scaled to an SI prefix and formatted for the language (<c>1.00 MHz</c>).</summary>
    public static TextArgument Quantity(string name, double value, string unitSymbol, int decimals = 2) =>
        new(name, TextArgumentKind.Quantity, unitSymbol, value, decimals);
}

/// <summary>What a <see cref="TextArgument"/> is.</summary>
public enum TextArgumentKind
{
    Raw,
    Key,
    Number,
    Quantity,
}

/// <summary>An outline made of segments, built with a <see cref="PaintPathBuilder"/>.</summary>
public sealed class PaintPath
{
    internal PaintPath(IReadOnlyList<PathSegment> segments) => Segments = segments;

    /// <summary>Its segments, the first one a <see cref="MoveTo"/>.</summary>
    public IReadOnlyList<PathSegment> Segments { get; }
}

/// <summary>Builds a <see cref="PaintPath"/> segment by segment, from a starting point.</summary>
public sealed class PaintPathBuilder
{
    private readonly List<PathSegment> _segments = [];

    public PaintPathBuilder(PaintPoint start) => _segments.Add(new MoveTo(start));

    /// <summary>Starts a new figure, not joined to the last one.</summary>
    public PaintPathBuilder MoveTo(PaintPoint to) => Add(new MoveTo(to));

    public PaintPathBuilder LineTo(PaintPoint to) => Add(new LineTo(to));

    /// <summary>An arc of a circle of <paramref name="radius"/> to <paramref name="to"/>.</summary>
    public PaintPathBuilder ArcTo(PaintPoint to, double radius, bool clockwise, bool isLargeArc = false) =>
        Add(new ArcTo(to, radius, radius, clockwise, isLargeArc));

    /// <summary>An arc of an ellipse of radii <paramref name="radiusX"/> and <paramref name="radiusY"/> to <paramref name="to"/>.</summary>
    public PaintPathBuilder ArcTo(PaintPoint to, double radiusX, double radiusY, bool clockwise, bool isLargeArc) =>
        Add(new ArcTo(to, radiusX, radiusY, clockwise, isLargeArc));

    public PaintPathBuilder QuadraticTo(PaintPoint control, PaintPoint to) => Add(new QuadraticTo(control, to));

    public PaintPathBuilder CubicTo(PaintPoint control1, PaintPoint control2, PaintPoint to) =>
        Add(new CubicTo(control1, control2, to));

    /// <summary>Closes the current figure back to its start.</summary>
    public PaintPathBuilder Close() => Add(new ClosePath());

    /// <summary>The path as built so far; the builder may go on without changing it.</summary>
    public PaintPath Build() => new([.. _segments]);

    private PaintPathBuilder Add(PathSegment segment)
    {
        _segments.Add(segment);
        return this;
    }
}

/// <summary>A segment of a <see cref="PaintPath"/>.</summary>
public abstract record PathSegment;

/// <summary>Starts a figure at a point.</summary>
public sealed record MoveTo(PaintPoint To) : PathSegment;

/// <summary>A straight line to a point.</summary>
public sealed record LineTo(PaintPoint To) : PathSegment;

/// <summary>An arc of an ellipse to a point.</summary>
public sealed record ArcTo(PaintPoint To, double RadiusX, double RadiusY, bool Clockwise, bool IsLargeArc) : PathSegment;

/// <summary>A quadratic Bézier curve to a point.</summary>
public sealed record QuadraticTo(PaintPoint Control, PaintPoint To) : PathSegment;

/// <summary>A cubic Bézier curve to a point.</summary>
public sealed record CubicTo(PaintPoint Control1, PaintPoint Control2, PaintPoint To) : PathSegment;

/// <summary>Closes the figure back to its start.</summary>
public sealed record ClosePath : PathSegment;
