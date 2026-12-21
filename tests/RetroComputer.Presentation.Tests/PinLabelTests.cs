using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The names of a part's pins written on it, once drawn large enough to read them, and the tag naming the pin under the
/// pointer at any size.
/// </summary>
public sealed class PinLabelTests
{
    private static readonly PaintPoint Origin = new(1000, 2000);

    /// <summary>Where the pins of <paramref name="data"/> are on the workbench, turned and moved as the part is.</summary>
    private static PaintPoint[] PinsOf(PartData data, Orientation orientation) =>
        [.. PackageGeometry.PinOffsets(data).Select(pin => orientation.Rotate(pin) + Origin)];

    /// <summary>The labels drawn for a part, each with the pin it names.</summary>
    private static List<(int Pin, OrientedText Label)> Labels(PartData data, Orientation orientation, double zoom)
    {
        var painter = new OrientedRecordingPainter();
        PinLabels.Draw(painter, data, Origin, PinsOf(data, orientation), orientation, zoom);
        return [.. painter.Texts.Select(text => (data.Pins.Single(pin => pin.Name == text.Text.Text).Number, text))];
    }

    private static double Legible(PartData data) => PinLabels.MinimumPixels / (PinLabels.SizeMils(data) * WorkbenchViewModel.PixelsPerMil);

    [Fact]
    public void A_part_has_labels_once_a_pin_s_name_says_more_than_its_number_unless_it_draws_its_own_board()
    {
        Assert.All((PartData[])[W65C02S.Data, W65C22.Data, At28C256.Data, Hc00.Data, Led.Data], data => Assert.True(PinLabels.Has(data), data.Id));
        Assert.All(
            (PartData[])[Resistor.Data, Resistor220.Data, PushButton.Data, ArduinoMega.Data, ClockModule.Data, Breadboard.Data],
            data => Assert.False(PinLabels.Has(data), data.Id));
    }

    [Fact]
    public void A_ghost_part_has_no_labels_a_pending_part_has_them()
    {
        var part = new TopologyPart(new PlacedPart(7, W65C02S.Data.Id, null, new WorkbenchPoint(0, 0), []), W65C02S.Data, [], [], 0, 0);

        Assert.True(PinLabels.Has(part));
        Assert.True(PinLabels.Has(part with { Standing = PartStanding.Pending }));
        Assert.False(PinLabels.Has(part with { Standing = PartStanding.Ghost }));
    }

    [Fact]
    public void The_tag_of_a_pin_says_its_number_and_its_name_or_its_number_alone()
    {
        Assert.Equal("40 · RESB", PinLabels.Tag(W65C02S.Data, 40));
        Assert.Equal("2", PinLabels.Tag(PushButton.Data, 2));
    }

    [Fact]
    public void A_W65C02S_drawn_large_enough_has_its_forty_names_inside_its_body_facing_their_legs()
    {
        var labels = Labels(W65C02S.Data, Orientation.None, zoom: Legible(W65C02S.Data));

        Assert.Equal(Enumerable.Range(1, 40), labels.Select(label => label.Pin).Order());
        var pins = PinsOf(W65C02S.Data, Orientation.None);
        var body = PackageGeometry.Body(W65C02S.Data, PackageGeometry.PinOffsets(W65C02S.Data));
        foreach (var (pin, label) in labels)
        {
            Assert.True(body.Contains(label.At - Origin), $"Pin {pin}'s label lies outside the body.");
            Assert.Equal(pins[pin - 1].X, label.At.X, 6);
            Assert.Equal(PinLabels.SizeMils(W65C02S.Data), label.Size);
        }
    }

    [Fact]
    public void Below_about_eight_pixels_on_screen_no_label_is_drawn()
    {
        var threshold = Legible(W65C02S.Data);

        Assert.Empty(Labels(W65C02S.Data, Orientation.None, zoom: threshold * 0.99));
        Assert.Equal(40, Labels(W65C02S.Data, Orientation.None, zoom: threshold).Count);
        Assert.InRange(PinLabels.SizeMils(W65C02S.Data) * WorkbenchViewModel.PixelsPerMil * threshold, 7.99, 8.01);
    }

    [Theory]
    [InlineData(Orientation.None)]
    [InlineData(Orientation.Quarter)]
    [InlineData(Orientation.Half)]
    [InlineData(Orientation.ThreeQuarters)]
    public void Labels_stay_readable_whichever_way_the_part_is_turned_each_reading_away_from_its_leg(Orientation orientation)
    {
        var labels = Labels(W65C02S.Data, orientation, zoom: PinLabels.LegibleZoom(W65C02S.Data));
        var pins = PinsOf(W65C02S.Data, orientation);

        Assert.Equal(40, labels.Count);
        foreach (var (pin, label) in labels)
        {
            // Level, or read upwards: never upside down.
            Assert.Contains(label.Orientation, (Orientation[])[Orientation.None, Orientation.ThreeQuarters]);
            var leg = pins[pin - 1];
            var nearest = pins.Select((each, index) => (Distance: Distance(each, label.At), Pin: index + 1)).Min();
            Assert.Equal(pin, nearest.Pin);
            // The text starts at the edge by its leg and runs inwards, away from it.
            var (along, across) = label.Orientation == Orientation.None ? (leg.X - label.At.X, leg.Y - label.At.Y) : (label.At.Y - leg.Y, leg.X - label.At.X);
            Assert.Equal(label.Alignment == TextAlignment.Left ? -1 : 1, Math.Sign(along));
            Assert.Equal(0, across, 6);
        }
    }

    [Fact]
    public void An_LED_has_A_and_K_beside_its_leads()
    {
        var labels = Labels(Led.Data, Orientation.None, zoom: PinLabels.LegibleZoom(Led.Data));

        Assert.Equal([(1, "A"), (2, "K")], labels.Select(label => (label.Pin, label.Label.Text.Text)).Order());
        var pins = PinsOf(Led.Data, Orientation.None);
        foreach (var (pin, label) in labels)
        {
            Assert.Equal(Orientation.None, label.Orientation);
            Assert.InRange(Distance(label.At, pins[pin - 1]), 1, Package.PinPitchMils);
        }
    }

    [Fact]
    public void A_placement_preview_labels_its_part_once_legible()
    {
        var pins = PinsOf(W65C02S.Data, Orientation.None);
        var preview = new PlacementPreview(W65C02S.Data, null, 3, Origin, pins, [], [], IsBlocked: false);
        var zoom = PinLabels.LegibleZoom(W65C02S.Data);

        var painter = new OrientedRecordingPainter();
        new PreviewPainter(new ViewLog()).Draw(painter, preview, zoom);
        Assert.Equal(40, painter.Texts.Count(text => !text.Text.IsKey));

        var far = new OrientedRecordingPainter();
        new PreviewPainter(new ViewLog()).Draw(far, preview, zoom: 1);
        Assert.DoesNotContain(far.Texts, text => !text.Text.IsKey);
    }

    [Theory]
    [InlineData(WorkbenchViewModel.MinimumZoom)]
    [InlineData(WorkbenchViewModel.MaximumZoom)]
    public void A_tag_is_the_same_size_on_screen_whatever_the_zoom_on_a_plate_beside_its_pin(double zoom)
    {
        var painter = new OrientedRecordingPainter();

        PinLabels.DrawTag(painter, new PinTag(Origin, "40 · RESB"), zoom);

        var text = Assert.Single(painter.Texts);
        Assert.Equal(PaintText.Raw("40 · RESB"), text.Text);
        Assert.Equal(PinLabels.TagPixels, text.Size * WorkbenchViewModel.PixelsPerMil * zoom, 6);
        var plate = Assert.Single(painter.Calls.OfType<RectangleCall>());
        Assert.True(plate.Rectangle.Contains(text.At));
        Assert.False(plate.Rectangle.Contains(Origin), "The tag leaves its pin in sight.");
    }

    private static double Distance(PaintPoint a, PaintPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}

/// <summary>A text drawn, with the way it is turned.</summary>
public sealed record OrientedText(PaintText Text, PaintPoint At, double Size, PaintColor Colour, TextAlignment Alignment, Orientation Orientation);

/// <summary>Records the calls of a drawing, texts with the way they are turned.</summary>
public sealed class OrientedRecordingPainter : IOrientedTextPainter
{
    private readonly RecordingPainter _calls = new();

    public List<OrientedText> Texts { get; } = [];

    public IReadOnlyList<PaintCall> Calls => _calls.Calls;

    public IReadOnlyList<PaintPoint> Pins => [];
    public IReadOnlyList<int> Controls => [];
    public GradeData? Grade => null;
    public IReadOnlyList<double> Visuals => [];

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => _calls.Line(from, to, stroke);

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0) =>
        _calls.Rectangle(rectangle, fill, stroke, cornerRadius);

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
        _calls.Ellipse(centre, radiusX, radiusY, fill, stroke);

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null) => _calls.Path(path, fill, stroke);

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left) =>
        Text(text, at, size, colour, alignment, Orientation.None);

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment, Orientation orientation)
    {
        Texts.Add(new OrientedText(text, at, size, colour, alignment, orientation));
        _calls.Text(text, at, size, colour, alignment);
    }
}
