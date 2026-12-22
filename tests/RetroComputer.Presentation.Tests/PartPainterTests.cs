using RetroComputer.Game;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>A mod's drawing turned with its part, without the mod knowing: every primitive goes through the Orientation.</summary>
public sealed class PartPainterTests
{
    private static readonly PaintStroke Stroke = new(new PaintColor(0, 0, 0), 10);
    private static readonly PaintPoint Origin = new(1000, 2000);

    /// <summary>A drawing in the part's own coordinates: a line, a rectangle, an ellipse, an arc and a text.</summary>
    private static void Draw(IPainter painter)
    {
        painter.Line(new PaintPoint(0, 0), new PaintPoint(100, 0), Stroke);
        painter.Rectangle(new PaintRectangle(0, -50, 200, 50), null, Stroke);
        painter.Ellipse(new PaintPoint(100, 0), 40, 10, null, Stroke);
        painter.Path(new PaintPathBuilder(new PaintPoint(0, 0)).ArcTo(new PaintPoint(100, 0), 60, 20, clockwise: true, isLargeArc: false).Build(), null, Stroke);
        painter.Text(PaintText.Raw("U1"), new PaintPoint(50, -20), 40, new PaintColor(255, 255, 255));
    }

    [Fact]
    public void A_drawing_sees_the_reading_the_clock_the_scale_and_what_it_kept_of_its_part()
    {
        var recorder = new OrientedRecorder();
        var states = new Dictionary<Type, object>();
        var first = new PartPainter(recorder, Origin, [], reading: [1.5, 2], seconds: 3.25, pixelsPerMil: 0.2, states: states);
        var again = new PartPainter(recorder, Origin, [], states: states);

        first.State<Kept>().Count = 7;

        Assert.Equal([1.5, 2], first.Reading);
        Assert.Equal((3.25, 0.2), (first.Seconds, first.PixelsPerMil));
        Assert.Equal(7, again.State<Kept>().Count);
        // A part with nothing kept gets a new object each time, and sees no reading.
        var bare = new PartPainter(recorder, Origin, []);
        bare.State<Kept>().Count = 1;
        Assert.Equal(0, bare.State<Kept>().Count);
        Assert.Empty(bare.Reading);
    }

    private sealed class Kept
    {
        public int Count;
    }

    [Theory]
    [InlineData(Orientation.None, 100, 0)]
    [InlineData(Orientation.Quarter, 0, 100)]
    [InlineData(Orientation.Half, -100, 0)]
    [InlineData(Orientation.ThreeQuarters, 0, -100)]
    public void Lines_rectangles_ellipses_arcs_and_texts_turn_with_the_part(Orientation orientation, double x, double y)
    {
        var recorder = new OrientedRecorder();
        var turned = new PaintPoint(x, y);
        var painter = new PartPainter(recorder, Origin, [Origin, Origin + turned], orientation: orientation);

        Draw(painter);

        var swaps = orientation is Orientation.Quarter or Orientation.ThreeQuarters;
        var line = Assert.IsType<LineCall>(recorder.Calls[0]);
        Assert.Equal((Origin, Origin + turned), (line.From, line.To));
        var rectangle = Assert.IsType<RectangleCall>(recorder.Calls[1]).Rectangle;
        Assert.Equal(swaps ? (50.0, 200.0) : (200.0, 50.0), (rectangle.Width, rectangle.Height));
        Assert.True(rectangle.Contains(Origin + orientation.Rotate(new PaintPoint(150, -25))));
        var ellipse = Assert.IsType<EllipseCall>(recorder.Calls[2]);
        Assert.Equal((Origin + turned, swaps ? 10.0 : 40.0, swaps ? 40.0 : 10.0), (ellipse.Centre, ellipse.RadiusX, ellipse.RadiusY));
        var arc = Assert.IsType<ArcTo>(Assert.IsType<PathCall>(recorder.Calls[3]).Path.Segments[1]);
        Assert.Equal((Origin + turned, swaps ? 20.0 : 60.0, swaps ? 60.0 : 20.0, true), (arc.To, arc.RadiusX, arc.RadiusY, arc.Clockwise));
        var text = Assert.Single(recorder.Texts);
        Assert.Equal((Origin + orientation.Rotate(new PaintPoint(50, -20)), orientation), (text.At, text.Orientation));
        // The drawing sees its pins as if the part were not turned.
        Assert.Equal(new PaintPoint(100, 0), painter.Pins[1]);
    }

    [Fact]
    public void A_painter_that_cannot_turn_texts_gets_them_upright_at_their_turned_place()
    {
        var recorder = new RecordingPainter();
        var painter = new PartPainter(recorder, Origin, [], orientation: Orientation.Half);

        painter.Text(PaintText.Raw("U1"), new PaintPoint(50, -20), 40, new PaintColor(255, 255, 255));

        Assert.Equal(Origin + new PaintPoint(-50, 20), Assert.IsType<TextCall>(Assert.Single(recorder.Calls)).At);
    }

    private sealed class OrientedRecorder : IOrientedTextPainter
    {
        public List<(PaintText Text, PaintPoint At, Orientation Orientation)> Texts { get; } = [];

        public List<object> Calls { get; } = [];

        public IReadOnlyList<PaintPoint> Pins => [];
        public IReadOnlyList<int> Controls => [];
        public GradeData? Grade => null;
        public IReadOnlyList<double> Visuals => [];

        public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => Calls.Add(new LineCall(from, to, stroke));

        public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0) =>
            Calls.Add(new RectangleCall(rectangle, fill, stroke, cornerRadius));

        public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
            Calls.Add(new EllipseCall(centre, radiusX, radiusY, fill, stroke));

        public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null) => Calls.Add(new PathCall(path, fill, stroke));

        public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left)
        {
            Texts.Add((text, at, Orientation.None));
            Calls.Add(new TextCall(text, at, size, colour, alignment));
        }

        public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment, Orientation orientation)
        {
            Texts.Add((text, at, orientation));
            Calls.Add(new TextCall(text, at, size, colour, alignment));
        }
    }
}
