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

    [Fact]
    public void A_hole_group_holds_no_level_by_default()
    {
        Assert.Null(new HoleGroupData(["a1"]).Level);
    }

    [Fact]
    public void A_hole_group_may_declare_the_level_it_is_held_at()
    {
        var group = new HoleGroupData(["a1", "b1"]) { Level = HoleLevel.FiveVolts };

        Assert.Equal(HoleLevel.FiveVolts, group.Level);
    }

    [Fact]
    public void A_part_without_grade_overrides_has_the_same_holes_at_every_grade()
    {
        var board = Board(FourHoles, [new(["a1", "b1"])]);

        Assert.Equal(board.Holes, board.HolesAt(null));
        Assert.Equal(board.Holes, board.HolesAt(PartData.StandardGradeId));
        Assert.Equal(board.HoleGroups, board.HoleGroupsAt("unknown"));
    }

    [Fact]
    public void A_grade_replaces_the_holes_and_hole_groups_of_its_part()
    {
        HoleData[] six = [.. FourHoles, new("c1", 0, 200), new("c2", 100, 200)];
        var powered = new GradeData("powered", "test.grade.powered", new Money(2))
        {
            Holes = six,
            HoleGroups = [new(["a1", "c1"]), new(["a2", "c2"]) { Level = HoleLevel.Ground }],
        };
        var board = Board(FourHoles, [new(["a1", "b1"])], [new GradeData("standard", "test.grade.standard", new Money(1)), powered]);

        Assert.Equal(FourHoles, board.HolesAt("standard"));
        Assert.Equal(["a1", "b1"], Assert.Single(board.HoleGroupsAt("standard")).Holes);
        Assert.Equal(six, board.HolesAt("powered"));
        Assert.Equal(HoleLevel.Ground, board.HoleGroupsAt("powered")[1].Level);
        Assert.Equal(FourHoles, board.Holes);
    }

    [Fact]
    public void A_grade_overriding_only_the_holes_keeps_the_hole_groups_of_its_part()
    {
        var grade = new GradeData("big", "test.grade.big", new Money(1)) { Holes = [.. FourHoles, new("c1", 0, 200)] };
        var board = Board(FourHoles, [new(["a1", "b1"])], [grade]);

        Assert.Equal(5, board.HolesAt("big").Count);
        Assert.Equal(board.HoleGroups, board.HoleGroupsAt("big"));
    }

    [Fact]
    public void The_holes_of_a_grade_are_checked_like_the_holes_of_its_part()
    {
        var twice = new GradeData("g", "test.grade.g", new Money(1)) { Holes = [new("a1", 0, 0), new("a1", 100, 0)] };
        var unknown = new GradeData("g", "test.grade.g", new Money(1)) { HoleGroups = [new(["z9"])] };
        var shared = new GradeData("g", "test.grade.g", new Money(1)) { HoleGroups = [new(["a1", "b1"]), new(["b1", "b2"])] };
        var orphaned = new GradeData("g", "test.grade.g", new Money(1)) { Holes = [new("a1", 0, 0)] };

        Assert.Throws<ArgumentException>(() => Board(FourHoles, [], [twice]));
        Assert.Throws<ArgumentException>(() => Board(FourHoles, [], [unknown]));
        Assert.Throws<ArgumentException>(() => Board(FourHoles, [], [shared]));
        // The part's own group names b1, which this grade no longer has.
        Assert.Throws<ArgumentException>(() => Board(FourHoles, [new(["a1", "b1"])], [orphaned]));
    }

    private static PartData Board(IReadOnlyList<HoleData> holes, IReadOnlyList<HoleGroupData> groups, IReadOnlyList<GradeData>? grades = null) =>
        new("test.board", "test.part.board", [], new BoardPackage(), new Money(1), grades, holes: holes, holeGroups: groups);
}
