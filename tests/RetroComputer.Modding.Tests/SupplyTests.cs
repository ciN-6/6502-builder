namespace RetroComputer.Modding.Tests;

public sealed class SupplyTests
{
    private static readonly PartData Module = new(
        "test.module", "test.part.module",
        [new(1, "+5V", PinKind.PushPull), new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1),
        supply: new SupplyData("test.supply.module", 1, 3));

    [Fact]
    public void A_supply_declares_a_name_a_maximum_current_and_a_short_circuit_current()
    {
        var supply = new SupplyData("test.supply.module", 1, 3);

        Assert.Equal("test.supply.module", supply.NameKey);
        Assert.Equal(1, supply.MaxAmperes);
        Assert.Equal(3, supply.ShortCircuitAmperes);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(-1, 3)]
    [InlineData(double.NaN, 3)]
    [InlineData(1, 0)]
    [InlineData(1, double.PositiveInfinity)]
    public void A_supply_carrying_no_current_or_an_unknown_one_is_refused(double max, double shorted) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupplyData("test.supply.module", max, shorted));

    [Fact]
    public void A_supply_has_a_name_key() =>
        Assert.Throws<ArgumentException>(() => new SupplyData(" ", 1, 3));

    [Fact]
    public void A_part_is_no_supply_by_default()
    {
        var part = new PartData("test.led", "test.part.led", [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)], new TwoLeadPackage(), new Money(1));

        Assert.Null(part.Supply);
        Assert.Null(part.SupplyAt(PartData.StandardGradeId));
    }

    [Fact]
    public void A_part_declaring_a_supply_is_one_at_every_grade_that_does_not_replace_it()
    {
        Assert.Equal(new SupplyData("test.supply.module", 1, 3), Module.Supply);
        Assert.Equal(Module.Supply, Module.SupplyAt(PartData.StandardGradeId));
        Assert.Equal(Module.Supply, Module.SupplyAt("unknown"));
    }

    [Fact]
    public void A_grade_may_be_a_supply_when_the_part_is_not()
    {
        var powered = new GradeData("powered", "test.grade.powered", new Money(2)) { Supply = new SupplyData("test.supply.powered", 1, 3) };
        var board = new PartData(
            "test.board", "test.part.board", [], new BoardPackage(), new Money(1),
            grades: [new GradeData("standard", "test.grade.standard", new Money(1)), powered]);

        Assert.Null(board.SupplyAt("standard"));
        Assert.Null(board.SupplyAt(null));
        Assert.Equal("test.supply.powered", board.SupplyAt("powered")!.NameKey);
    }

    [Fact]
    public void The_contract_is_at_least_0_32_because_a_part_may_declare_a_supply() =>
        Assert.True(ContractVersion.Current >= new Version(0, 32, 0));
}
