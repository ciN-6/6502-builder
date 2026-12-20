using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>A wire drawn as a supple curve through its Bends, against a recording painter: no physics, the same build, the same drawing.</summary>
public sealed class WireCurveTests
{
    private static readonly PaintPoint From = new(1000, 1000), To = new(2000, 1300);

    [Fact]
    public void A_wire_is_a_curve_from_one_end_to_the_other_through_each_bend()
    {
        PaintPoint[] points = [From, new(1300, 600), new(1700, 1500), To];

        var curve = WireCurve.Through(points);

        Assert.Equal(From, curve.Start);
        Assert.Equal([new PaintPoint(1300, 600), new PaintPoint(1700, 1500), To], curve.Segments.Select(segment => segment.To));
        Assert.All(points, point => Assert.True(curve.DistanceTo(point) < 1e-6));
    }

    [Fact]
    public void Drawn_twice_the_same_wire_paints_exactly_the_same_calls_and_its_sheath_is_cubic()
    {
        PaintPoint[] points = [From, new(1300, 600), To];
        var first = new RecordingPainter();
        var second = new RecordingPainter();

        PackagePainter.Wire(first, points, 3);
        PackagePainter.Wire(second, points, 3);

        Assert.Equal(Describe(first), Describe(second));
        var sheath = first.Calls.OfType<PathCall>().ToList();
        Assert.NotEmpty(sheath);
        Assert.All(sheath, call => Assert.Contains(call.Path.Segments, segment => segment is CubicTo));
        // The stripped ends start exactly at the ends.
        Assert.Contains(first.Calls.OfType<EllipseCall>(), call => call.Centre == From);
        Assert.Contains(first.Calls.OfType<EllipseCall>(), call => call.Centre == To);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_same_wire_drawn_from_either_end_follows_the_same_curve(bool withBend)
    {
        PaintPoint[] points = withBend ? [From, new(1300, 600), To] : [From, To];

        var forth = WireCurve.Through(points);
        var back = WireCurve.Through([.. points.Reverse()]);

        foreach (var (at, _) in forth.Samples)
            Assert.True(back.DistanceTo(at) < 2, $"{at} is {back.DistanceTo(at)} from the curve drawn the other way.");
    }

    [Fact]
    public void A_wire_with_no_bend_sags_a_little_towards_the_bottom_whichever_way_it_is_drawn()
    {
        var right = WireCurve.Through([new PaintPoint(0, 0), new PaintPoint(1000, 0)]);
        var left = WireCurve.Through([new PaintPoint(1000, 0), new PaintPoint(0, 0)]);
        var long_ = WireCurve.Through([new PaintPoint(0, 0), new PaintPoint(10_000, 0)]);

        Assert.Equal(1000 * WireCurve.SagRatio, Lowest(right), 3);
        Assert.Equal(Lowest(right), Lowest(left), 3);
        Assert.Equal(WireCurve.MaxSagMils, Lowest(long_), 3);
    }

    [Fact]
    public void Two_parallel_wires_of_the_same_length_have_the_same_curve_moved()
    {
        var shift = new PaintPoint(0, 100);
        var first = WireCurve.Through([From, To]);
        var second = WireCurve.Through([To + shift, From + shift]);

        foreach (var (at, _) in first.Samples)
            Assert.True(second.DistanceTo(at + shift) < 2);
    }

    [Fact]
    public void Points_at_the_same_place_do_not_break_the_curve()
    {
        var curve = WireCurve.Through([From, From, new PaintPoint(1500, 900), new PaintPoint(1500, 900), To]);

        Assert.Equal(2, curve.Segments.Count);
        Assert.All(curve.Samples, sample => Assert.False(double.IsNaN(sample.At.X) || double.IsNaN(sample.At.Y)));
    }

    private static double Lowest(WireCurve curve) => curve.Samples.Max(sample => sample.At.Y);

    private static List<string> Describe(RecordingPainter painter) =>
        [.. painter.Calls.Select(call => call is PathCall path ? string.Join(";", path.Path.Segments) : call.ToString()!)];
}
