namespace RetroComputer.Modding.Tests;

public sealed class PaintingTests
{
    [Fact]
    public void A_path_keeps_its_segments_in_order()
    {
        var path = new PaintPathBuilder(new PaintPoint(0, 0))
            .LineTo(new PaintPoint(100, 0))
            .ArcTo(new PaintPoint(100, 100), 50, clockwise: true)
            .QuadraticTo(new PaintPoint(50, 150), new PaintPoint(0, 100))
            .CubicTo(new PaintPoint(0, 80), new PaintPoint(0, 20), new PaintPoint(0, 0))
            .Close()
            .Build();

        Assert.Equal(
            [
                new MoveTo(new PaintPoint(0, 0)),
                new LineTo(new PaintPoint(100, 0)),
                new ArcTo(new PaintPoint(100, 100), 50, 50, Clockwise: true, IsLargeArc: false),
                new QuadraticTo(new PaintPoint(50, 150), new PaintPoint(0, 100)),
                new CubicTo(new PaintPoint(0, 80), new PaintPoint(0, 20), new PaintPoint(0, 0)),
                new ClosePath(),
            ],
            path.Segments);
    }

    [Fact]
    public void A_built_path_does_not_change_when_its_builder_goes_on()
    {
        var builder = new PaintPathBuilder(new PaintPoint(0, 0)).LineTo(new PaintPoint(10, 0));
        var path = builder.Build();

        builder.LineTo(new PaintPoint(10, 10));

        Assert.Equal(2, path.Segments.Count);
    }

    [Fact]
    public void A_text_is_a_key_with_typed_arguments_or_a_raw_marking()
    {
        var translated = PaintText.Translated("test.part.clock.frequency",
            TextArgument.Quantity("frequency", 1_000_000, "Hz"), TextArgument.Raw("pin", "PHI2"));
        var raw = PaintText.Raw("74HC00");

        Assert.True(translated.IsKey);
        Assert.Equal("test.part.clock.frequency", translated.Text);
        Assert.Equal(new TextArgument("frequency", TextArgumentKind.Quantity, "Hz", 1_000_000, 2), translated.Arguments[0]);
        Assert.Equal(new TextArgument("pin", TextArgumentKind.Raw, "PHI2", 0, 0), translated.Arguments[1]);
        Assert.False(raw.IsKey);
        Assert.Equal("74HC00", raw.Text);
        Assert.Empty(raw.Arguments);
        Assert.Equal(PaintText.Translated("test.key", TextArgument.Number("n", 1)), PaintText.Translated("test.key", TextArgument.Number("n", 1)));
        Assert.NotEqual(PaintText.Translated("test.key"), PaintText.Raw("test.key"));
    }

    [Fact]
    public void A_colour_is_opaque_unless_told_otherwise()
    {
        Assert.Equal(255, new PaintColor(10, 20, 30).A);
        Assert.Equal(new PaintColor(10, 20, 30, 128), new PaintColor(10, 20, 30).WithAlpha(128));
    }

    [Fact]
    public void A_part_has_no_drawing_of_its_own_unless_it_gives_one()
    {
        var drawing = new NoDrawing();
        var plain = new PartData("test.board", "test.part.board", [], new BoardPackage(), new Money(1));
        var drawn = new PartData("test.board", "test.part.board", [], new BoardPackage(), new Money(1), drawing: drawing);

        Assert.Null(plain.Drawing);
        Assert.Same(drawing, drawn.Drawing);
    }

    [Fact]
    public void A_wire_is_a_package_with_no_pins()
    {
        Assert.Equal(0, new WirePackage().PinCount);
    }

    private sealed class NoDrawing : IPartDrawing
    {
        public void Draw(IPainter painter) { }
    }
}
