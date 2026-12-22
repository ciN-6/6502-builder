namespace RetroComputer.Modding.Testing.Tests;

public sealed class RecordingPainterTests
{
    private static readonly PaintColor Black = new(0, 0, 0);

    [Fact]
    public void A_drawing_runs_against_the_painter_which_records_its_calls_in_order()
    {
        var painter = new RecordingPainter(pins: [new PaintPoint(0, 0), new PaintPoint(400, 0)]);

        new LeadsJoined().Draw(painter);

        Assert.Equal(
            [
                new LineCall(new PaintPoint(0, 0), new PaintPoint(400, 0), new PaintStroke(Black, 20)),
                new TextCall(PaintText.Raw("R1"), new PaintPoint(200, -60), 50, Black, TextAlignment.Centre),
            ],
            painter.Calls);
    }

    [Fact]
    public void Each_kind_of_call_is_recorded_with_its_arguments()
    {
        var painter = new RecordingPainter();
        var path = new PaintPathBuilder(new PaintPoint(0, 0)).LineTo(new PaintPoint(1, 1)).Build();
        var stroke = new PaintStroke(Black, 5);

        painter.Rectangle(new PaintRectangle(0, 0, 10, 20), Black, stroke, cornerRadius: 3);
        painter.Ellipse(new PaintPoint(5, 5), 2, 3, null, stroke);
        painter.Path(path, Black);

        Assert.Empty(painter.Pins);
        Assert.Equal(
            [
                new RectangleCall(new PaintRectangle(0, 0, 10, 20), Black, stroke, 3),
                new EllipseCall(new PaintPoint(5, 5), 2, 3, null, stroke),
                new PathCall(path, Black, null),
            ],
            painter.Calls);
    }

    [Fact]
    public void A_drawing_sees_the_overloads_and_the_burnt_elements_it_is_given_and_none_by_default()
    {
        var given = new RecordingPainter(overloads: [0.25, 1], burntElements: [1]);
        var bare = new RecordingPainter();

        Assert.Equal([0.25, 1], given.Overloads);
        Assert.Equal([1], given.BurntElements);
        Assert.Empty(bare.Overloads);
        Assert.Empty(bare.BurntElements);
    }

    [Fact]
    public void A_drawing_keeps_the_view_s_mark_and_smoke_unless_it_says_it_replaces_them()
    {
        IPartDrawing drawing = new LeadsJoined();
        var painter = new RecordingPainter();

        Assert.False(drawing.DrawBurntMark(painter));
        Assert.False(drawing.DrawSmoke(painter, 0.5));
        Assert.Empty(painter.Calls);
    }

    /// <summary>A two-lead part drawing a line between its leads and its marking above.</summary>
    private sealed class LeadsJoined : IPartDrawing
    {
        public void Draw(IPainter painter)
        {
            var (first, second) = (painter.Pins[0], painter.Pins[1]);
            painter.Line(first, second, new PaintStroke(Black, 20));
            painter.Text(PaintText.Raw("R1"), new PaintPoint((first.X + second.X) / 2, -60), 50, Black, TextAlignment.Centre);
        }
    }
}
