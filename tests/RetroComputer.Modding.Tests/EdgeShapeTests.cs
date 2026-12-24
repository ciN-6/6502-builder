namespace RetroComputer.Modding.Tests;

/// <summary>
/// The one model of an edge on a long wire (contract 0.34.0, Docs/research/parasites-1mhz.md §4): the figures are those of
/// the design of the 1 MHz tickets, computed on a numeric model apart from this code.
/// </summary>
public sealed class EdgeShapeTests
{
    private const double MilsPerCentimetre = 1000 / 2.54;

    /// <summary>The crystal oscillator's output: 3 ns behind 70 Ω.</summary>
    private static EdgeShape Oscillator(double centimetres) => new(3, 70, centimetres * MilsPerCentimetre);

    [Theory]
    [InlineData(24, 4.611)]
    [InlineData(25, 4.592)]
    public void A_3_ns_edge_on_a_long_wire_falls_back_after_its_peak(double centimetres, double volts) =>
        Assert.Equal(volts, 5 * Oscillator(centimetres).LowestAfterPeak(), 0.002);

    [Fact]
    public void A_short_wire_a_slow_edge_and_a_perfect_output_never_dip()
    {
        Assert.Equal(1, Oscillator(0).LowestAfterPeak());
        // A slow edge on a metre of wire still wavers, far from any threshold (the research: PHI2 takes 8 %).
        Assert.InRange(new EdgeShape(100, 50, 100 * MilsPerCentimetre).LowestAfterPeak(), 0.97, 1);
        Assert.Equal(1, new EdgeShape(3, 0, 100 * MilsPerCentimetre).LowestAfterPeak());
    }

    [Fact]
    public void With_no_wire_and_no_resistance_the_edge_is_a_ramp_from_10_to_90_percent_in_its_rise_time()
    {
        var samples = new double[1001];
        new EdgeShape(100, 0, 0).Sample(samples, 0.2);

        Assert.Equal(0, samples[0]);
        Assert.Equal(1, samples[^1], 1e-12);
        var first = Array.FindIndex(samples, value => value >= 0.1) * 0.2;
        var last = Array.FindIndex(samples, value => value >= 0.9) * 0.2;
        Assert.Equal(100, last - first, 0.5);
    }

    [Fact]
    public void The_samples_of_a_long_wire_start_at_0_overshoot_dip_as_told_and_settle_at_1()
    {
        var shape = Oscillator(25);
        var samples = new double[4000];
        shape.Sample(samples, 0.05);

        Assert.Equal(0, samples[0]);
        var peak = Array.IndexOf(samples, samples.Max());
        Assert.True(samples[peak] > 1.2);
        Assert.Equal(shape.LowestAfterPeak(), samples.Skip(peak).Min(), 0.001);
        Assert.Equal(1, samples[^1], 0.001);
    }

    [Fact]
    public void An_edge_carries_when_it_happens_and_between_which_voltages()
    {
        var edge = new SignalEdge(12, 0, 5, Oscillator(1));

        Assert.Equal((12L, 0.0, 5.0, Oscillator(1)), (edge.Time, edge.FromVolts, edge.ToVolts, edge.Shape));
    }
}
