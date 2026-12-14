namespace RetroComputer.Modding.Tests;

public sealed class HoleTests
{
    private static readonly HoleData[] FourHoles =
    [
        new("a1", 0, 0),
        new("b1", 0, 100),
        new("a2", 100, 0),
        new("b2", 100, 100),
    ];

    [Fact]
    public void A_part_with_no_pins_holds_other_parts_in_its_holes()
    {
        var board = Board(FourHoles, [new(["a1", "b1"]), new(["a2", "b2"])]);

        Assert.Empty(board.Pins);
        Assert.Equal(0, board.Package.PinCount);
        Assert.Equal(4, board.Holes.Count);
        Assert.Equal(new HoleData("b2", 100, 100), board.Holes[3]);
        Assert.Equal(["a2", "b2"], board.HoleGroups[1].Holes);
    }

    [Fact]
    public void A_part_has_no_holes_by_default()
    {
        var chip = new PartData("test.chip", "test.part.chip", [new(1, "A", PinKind.Input)], new ModulePackage(1), new Money(1));

        Assert.Empty(chip.Holes);
        Assert.Empty(chip.HoleGroups);
    }

    [Fact]
    public void Two_holes_of_a_part_never_share_a_name()
    {
        HoleData[] holes = [new("a1", 0, 0), new("a1", 100, 0)];

        Assert.Throws<ArgumentException>(() => Board(holes, []));
    }

    [Fact]
    public void A_hole_group_names_holes_of_the_part()
    {
        Assert.Throws<ArgumentException>(() => Board(FourHoles, [new(["a1", "z9"])]));
    }

    [Fact]
    public void A_hole_belongs_to_one_group_at_most()
    {
        Assert.Throws<ArgumentException>(() => Board(FourHoles, [new(["a1", "b1"]), new(["b1", "b2"])]));
    }

    [Fact]
    public void A_hole_group_joins_at_least_one_hole()
    {
        Assert.Throws<ArgumentException>(() => new HoleGroupData([]));
    }

    private static PartData Board(IReadOnlyList<HoleData> holes, IReadOnlyList<HoleGroupData> groups) =>
        new("test.board", "test.part.board", [], new BoardPackage(), new Money(1), holes: holes, holeGroups: groups);
}
