namespace RetroComputer.Modding.Tests;

/// <summary>
/// Ground bounce and what stops it (contract 0.35.0, Docs/research/parasites-1mhz.md §5): the figures are those of the research,
/// for 8 ns edges, and 1.9 V with no capacitor.
/// </summary>
public sealed class GroundBounceTests
{
    [Theory]
    [InlineData(null, 1.9)]
    [InlineData(0.0, 0.36)]
    [InlineData(393.7007874015748, 0.55)]     // 10 mm
    [InlineData(984.2519685039371, 0.80)]     // 25 mm
    [InlineData(1968.503937007874, 1.09)]     // 50 mm
    [InlineData(2000.0, 1.09)]                // 20 holes
    public void The_ground_jumps_by_what_the_nearest_capacitor_leaves(double? mils, double volts) =>
        Assert.Equal(volts, GroundBounce.Volts(mils), 3);

    [Fact]
    public void Eight_outputs_strike_and_only_a_bare_chip_reaches_the_voltage_that_does()
    {
        Assert.Equal(8, GroundBounce.Outputs);
        Assert.Equal(1.5, GroundBounce.StrikeVolts);
        Assert.True(GroundBounce.Volts(null) >= GroundBounce.StrikeVolts);
        Assert.True(GroundBounce.Volts(2000) < GroundBounce.StrikeVolts);
    }

    private static PartData Part(PinData pin, DecouplingData? decoupling = null) => new(
        "test.part", "test.part.name", [pin, new(2, "2", PinKind.Passive)], new ModulePackage(2), new Money(1), decoupling: decoupling);

    [Fact]
    public void A_decoupling_capacitor_is_two_passive_pins_and_a_reach()
    {
        var part = Part(new(1, "1", PinKind.Passive), new DecouplingData(1, 2, 2000));

        Assert.Equal(new DecouplingData(1, 2, 2000), part.Decoupling);
        Assert.Null(Part(new(1, "1", PinKind.Passive)).Decoupling);
    }

    [Theory]
    [InlineData(1, 1, 2000)]
    [InlineData(1, 3, 2000)]
    [InlineData(1, 2, 0)]
    public void A_decoupling_capacitor_on_other_pins_or_with_no_reach_is_refused(int first, int second, int reach) =>
        Assert.Throws<ArgumentException>(() => Part(new(1, "1", PinKind.Passive), new DecouplingData(first, second, reach)));

    [Fact]
    public void A_pin_that_acts_on_an_edge_declares_the_two_voltages_it_crosses()
    {
        var pin = new PinData(1, "E", PinKind.Input) { Edge = new EdgeThresholds(0.6, 2.2) };

        Assert.Equal(new EdgeThresholds(0.6, 2.2), Part(pin).Pins[0].Edge);
        Assert.Null(Part(pin).Pins[1].Edge);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(2, 2)]
    [InlineData(1, double.NaN)]
    [InlineData(1, double.PositiveInfinity)]
    public void Thresholds_out_of_order_are_refused(double low, double high) =>
        Assert.Throws<ArgumentException>(() => Part(new(1, "E", PinKind.Input) { Edge = new EdgeThresholds(low, high) }));
}
