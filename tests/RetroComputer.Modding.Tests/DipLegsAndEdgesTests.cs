namespace RetroComputer.Modding.Tests;

/// <summary>A DIP with legs missing, and the duration of an output's edges (contract 0.33.0).</summary>
public sealed class DipLegsAndEdgesTests
{
    [Fact]
    public void A_DIP_has_every_leg_unless_its_data_lists_those_it_has()
    {
        var whole = new DipPackage(14, DipWidth.Narrow);
        var corners = new DipPackage(14, DipWidth.Narrow) { Legs = [1, 7, 8, 14] };

        Assert.All(Enumerable.Range(1, 14), pin => Assert.True(whole.HasLeg(pin)));
        Assert.Equal([1, 7, 8, 14], Enumerable.Range(1, 14).Where(corners.HasLeg));
        Assert.Equal(14, corners.PinCount);
        Assert.NotEqual(whole, corners);
        Assert.Equal(corners, new DipPackage(14, DipWidth.Narrow) { Legs = [14, 8, 7, 1] });
        Assert.Equal(corners.GetHashCode(), new DipPackage(14, DipWidth.Narrow) { Legs = [14, 8, 7, 1] }.GetHashCode());
    }

    [Theory]
    [InlineData()]
    [InlineData(0, 1)]
    [InlineData(1, 15)]
    [InlineData(1, 1)]
    [InlineData(7, 8)]
    public void The_legs_of_a_DIP_are_pins_of_it_each_once(params int[] legs) =>
        Assert.Throws<ArgumentException>(() => new DipPackage(14, DipWidth.Narrow) { Legs = legs });

    [Fact]
    public void A_pin_with_no_leg_is_not_connected()
    {
        var package = new DipPackage(2, DipWidth.Narrow) { Legs = [1] };

        Assert.Throws<ArgumentException>(() => Part(package, new(1, "OUT", PinKind.PushPull), new(2, "IN", PinKind.Input)));
        Assert.Equal(package, Part(package, new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)).Package);
    }

    [Fact]
    public void An_output_may_say_how_long_its_edges_last_and_says_nothing_by_default()
    {
        var part = Part(
            new ModulePackage(2),
            new(1, "OUT", PinKind.PushPull) { EdgeNanoseconds = 3 }, new(2, "Y", PinKind.PushPull));

        Assert.Equal((3, 0), (part.Pins[0].EdgeNanoseconds, part.Pins[1].EdgeNanoseconds));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void An_edge_lasts_a_finite_time_of_0_or_more(double nanoseconds) =>
        Assert.Throws<ArgumentException>(() => Part(new ModulePackage(1), new PinData(1, "OUT", PinKind.PushPull) { EdgeNanoseconds = nanoseconds }));

    private static PartData Part(Package package, params PinData[] pins) => new("test.part", "test.part.name", pins, package, new Money(1));
}
