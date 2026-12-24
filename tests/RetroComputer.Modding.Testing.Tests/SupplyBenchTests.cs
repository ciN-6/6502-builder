namespace RetroComputer.Modding.Testing.Tests;

/// <summary>A supply on the part test bench: what a modder checks of a part that declares a supply (<see cref="SupplyData"/>).</summary>
public sealed class SupplyBenchTests
{
    private const long Second = 1_000_000_000;
    private const long HalfSecond = Second / 2;

    private sealed class Rails : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            context.Drive(1, NetValue.Strong1);
            context.Drive(2, NetValue.Strong0);
            context.SetVisual(0, 1);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private static readonly PartData SupplyPart = new(
        "test.supply", "test.part.supply",
        [new(1, "+5V", PinKind.PushPull), new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1),
        visualChannels: [new VisualChannelData("power")],
        supply: new SupplyData("test.supply.name", 1, 3));

    private static readonly PartData PlainPart = new(
        "test.plain", "test.part.plain",
        [new(1, "+5V", PinKind.PushPull), new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1),
        visualChannels: [new VisualChannelData("power")]);

    private static (PartTestBench Bench, BenchPart First, BenchPart Second, BenchNet Plus, BenchNet Ground) Pair(bool crossed)
    {
        var bench = new PartTestBench(seed: 1);
        var (plus, ground) = (bench.AddNet(), bench.AddNet());
        var first = bench.Place(SupplyPart, new Rails());
        var second = bench.Place(SupplyPart, new Rails());
        bench.Connect(first, 1, plus);
        bench.Connect(first, 2, ground);
        bench.Connect(second, crossed ? 2 : 1, plus);
        bench.Connect(second, crossed ? 1 : 2, ground);
        return (bench, first, second, plus, ground);
    }

    [Fact]
    public void Two_supplies_joined_the_same_way_do_not_burn()
    {
        var (bench, first, second, plus, ground) = Pair(crossed: false);

        bench.Advance(10 * Second);

        Assert.False(bench.IsSupplyBurnt(first) || bench.IsSupplyBurnt(second));
        Assert.Equal(0, bench.SupplyOverload(first));
        Assert.Equal((NetValue.Strong1, NetValue.Strong0), (bench.Read(plus), bench.Read(ground)));
    }

    [Fact]
    public void Two_supplies_joined_the_wrong_way_burn_together_after_half_a_second_to_the_nanosecond()
    {
        var (bench, first, second, plus, ground) = Pair(crossed: true);

        bench.Advance(HalfSecond - 1);
        Assert.False(bench.IsSupplyBurnt(first) || bench.IsSupplyBurnt(second));
        Assert.Equal(1, bench.SupplyOverload(first), 6);
        Assert.Equal(1, bench.Visual(first, "power"));
        Assert.Equal(NetValue.X, bench.Read(plus));

        bench.Advance(1);

        Assert.True(bench.IsSupplyBurnt(first) && bench.IsSupplyBurnt(second));
        Assert.Equal(1, bench.SupplyOverload(second));
        Assert.Equal(0, bench.Visual(first, "power"));
        Assert.Equal((NetValue.Z, NetValue.Z), (bench.Read(plus), bench.Read(ground)));
    }

    [Fact]
    public void A_supply_shorted_on_its_own_pins_burns_out_and_drives_nothing_after()
    {
        var bench = new PartTestBench(seed: 1);
        var net = bench.AddNet();
        var supply = bench.Place(SupplyPart, new Rails());
        bench.Connect(supply, 1, net);
        bench.Connect(supply, 2, net);

        bench.Advance(HalfSecond);

        Assert.True(bench.IsSupplyBurnt(supply));
        Assert.Equal(NetValue.Z, bench.Read(net));
        bench.Advance(Second);
        Assert.Equal(1, bench.SupplyOverload(supply));
    }

    [Fact]
    public void A_part_that_declares_no_supply_never_burns_whatever_it_drives_against()
    {
        var bench = new PartTestBench(seed: 1);
        var net = bench.AddNet();
        var plain = bench.Place(PlainPart, new Rails());
        var supply = bench.Place(SupplyPart, new Rails());
        bench.Connect(plain, 1, net);
        bench.Connect(supply, 2, net);

        bench.Advance(10 * Second);

        Assert.False(bench.IsSupplyBurnt(plain) || bench.IsSupplyBurnt(supply));
        Assert.Equal(0, bench.SupplyOverload(plain));
    }
}
