namespace RetroComputer.Modding.Tests;

/// <summary>The probes an instrument declares (contract 0.34.0).</summary>
public sealed class ProbeDataTests
{
    private static PartData Instrument(params ProbeData[] probes) => new(
        "test.instrument", "test.part.instrument", [new(1, "TIP", PinKind.Passive), new(2, "GND", PinKind.Passive), new(3, "OUT", PinKind.PushPull)],
        new ModulePackage(3), new Money(1), probes: probes);

    [Fact]
    public void A_probe_takes_two_passive_pins_of_the_part()
    {
        var part = Instrument(new ProbeData("one", "test.probe.one", 1, 2));

        Assert.Equal((1, 2), (part.Probes[0].TipPin, part.Probes[0].GroundPin));
        Assert.Equal([true, true, false], Enumerable.Range(1, 3).Select(part.IsProbePin));
        Assert.Empty(Instrument().Probes);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    [InlineData(1, 4)]
    public void An_end_on_a_pin_that_is_not_a_passive_one_of_its_own_is_refused(int tip, int ground) =>
        Assert.Throws<ArgumentException>(() => Instrument(new ProbeData("one", "test.probe.one", tip, ground)));

    [Fact]
    public void Two_probes_share_no_id_and_no_pin()
    {
        Assert.Throws<ArgumentException>(() => Instrument(new("one", "test.probe", 1, 2), new("one", "test.probe", 1, 2)));
        Assert.Throws<ArgumentException>(() => Instrument(new("one", "test.probe", 1, 2), new("two", "test.probe", 2, 1)));
    }
}
