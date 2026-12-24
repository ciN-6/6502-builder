using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Tests;

public sealed class BreadboardTests
{
    private static readonly PartData Board = Breadboard.Data;

    [Fact]
    public void The_breadboard_is_a_core_part_with_830_holes_and_no_pins()
    {
        Assert.Equal("core.breadboard", Board.Id);
        Assert.Equal("core", Board.ModId);
        Assert.Empty(Board.Pins);
        Assert.Equal(830, Board.Holes.Count);
    }

    [Fact]
    public void Each_of_the_63_columns_has_two_strips_of_five_holes()
    {
        Assert.Equal(["a1", "b1", "c1", "d1", "e1"], GroupOf("a1"));
        Assert.Equal(["f1", "g1", "h1", "i1", "j1"], GroupOf("j1"));
        Assert.Equal(["a63", "b63", "c63", "d63", "e63"], GroupOf("c63"));
        Assert.Equal(["f63", "g63", "h63", "i63", "j63"], GroupOf("f63"));
        Assert.DoesNotContain(Board.Holes, hole => hole.Name == "a64");
    }

    [Theory]
    [InlineData("tp")]
    [InlineData("tn")]
    [InlineData("bp")]
    [InlineData("bn")]
    public void Each_of_the_four_rails_joins_its_50_holes_end_to_end(string rail)
    {
        var group = GroupOf(rail + "1");

        Assert.Equal(50, group.Count);
        Assert.Contains(rail + "50", group);
    }

    [Fact]
    public void Every_hole_is_in_one_strip_or_rail()
    {
        Assert.Equal(126 + 4, Board.HoleGroups.Count);
        Assert.Equal(830, Board.HoleGroups.Sum(group => group.Holes.Count));
    }

    [Fact]
    public void Holes_sit_at_the_pin_pitch()
    {
        Assert.Equal(Package.PinPitchMils, Hole("a2").XMils - Hole("a1").XMils);
        Assert.Equal(Package.PinPitchMils, Hole("b1").YMils - Hole("a1").YMils);
        Assert.Equal(Hole("a1").XMils, Hole("j1").XMils);
    }

    [Fact]
    public void A_narrow_DIP_straddles_the_groove_each_pin_in_its_own_strip()
    {
        // A 14-pin narrow DIP with pin 1 at f10: pins 1 to 7 along row f, pins 8 to 14 back along row e.
        Assert.Equal(DipWidth.Narrow.RowSpacingMils(), Hole("f10").YMils - Hole("e10").YMils);

        var pinHoles = Enumerable.Range(1, 14)
            .Select(pin => pin <= 7 ? $"f{9 + pin}" : $"e{9 + 15 - pin}")
            .ToList();
        var groups = pinHoles.Select(hole => string.Join(",", GroupOf(hole))).ToList();

        Assert.Equal(14, groups.Distinct().Count());
        Assert.All(pinHoles, hole => Assert.Equal(Package.PinPitchMils * (int.Parse(hole[1..]) - 1), Hole(hole).XMils - Hole("a1").XMils));
    }

    private static HoleData Hole(string name) => Board.Holes.Single(hole => hole.Name == name);

    private static IReadOnlyList<string> GroupOf(string hole) =>
        Board.HoleGroups.Single(group => group.Holes.Contains(hole)).Holes;

    private static IReadOnlyList<HoleData> PoweredHoles => Board.HolesAt("powered");

    private static IReadOnlyList<HoleGroupData> PoweredGroups => Board.HoleGroupsAt("powered");

    [Fact]
    public void The_breadboard_has_a_standard_grade_at_5_and_a_powered_one_at_12()
    {
        Assert.Equal([PartData.StandardGradeId, "powered"], Board.Grades.Select(grade => grade.Id));
        Assert.Equal(new Money(500), Board.Grade(PartData.StandardGradeId)!.Price);
        Assert.Equal(new Money(1200), Board.Grade("powered")!.Price);
        Assert.Equal("core.part.breadboard.grade.powered", Board.Grade("powered")!.NameKey);
        Assert.Null(Board.Grade(PartData.StandardGradeId)!.Holes);
        Assert.Same(Board.Holes, Board.HolesAt(PartData.StandardGradeId));
    }

    [Fact]
    public void Only_the_powered_grade_is_a_supply_of_one_amp_carrying_three_when_shorted_and_the_standard_is_not()
    {
        Assert.Null(Board.SupplyAt(PartData.StandardGradeId));
        Assert.Null(Board.SupplyAt(null));
        Assert.Equal(new SupplyData("core.supply.powered-breadboard", 1, 3), Board.SupplyAt("powered"));
    }

    [Fact]
    public void The_powered_grade_has_six_holes_a_strip_from_a_to_l_and_the_same_four_rails_of_50()
    {
        Assert.Equal(63 * 12 + 200, PoweredHoles.Count);
        Assert.Equal(126 + 4, PoweredGroups.Count);
        Assert.Equal(["a1", "b1", "c1", "d1", "e1", "f1"], PoweredGroups.Single(group => group.Holes.Contains("c1")).Holes);
        Assert.Equal(["g63", "h63", "i63", "j63", "k63", "l63"], PoweredGroups.Single(group => group.Holes.Contains("l63")).Holes);
        Assert.All(new[] { "tp", "tn", "bp", "bn" }, rail =>
            Assert.Equal(50, PoweredGroups.Single(group => group.Holes.Contains(rail + "1")).Holes.Count));
    }

    [Fact]
    public void The_plus_rails_are_held_at_5_V_and_the_minus_rails_at_ground_and_nothing_else_is_held()
    {
        HoleLevel? LevelOf(string hole) => PoweredGroups.Single(group => group.Holes.Contains(hole)).Level;

        Assert.Equal(HoleLevel.FiveVolts, LevelOf("tp7"));
        Assert.Equal(HoleLevel.FiveVolts, LevelOf("bp50"));
        Assert.Equal(HoleLevel.Ground, LevelOf("tn1"));
        Assert.Equal(HoleLevel.Ground, LevelOf("bn33"));
        Assert.Equal(4, PoweredGroups.Count(group => group.Level is not null));
        Assert.All(Board.HoleGroups, group => Assert.Null(group.Level));
    }

    [Fact]
    public void The_powered_board_is_two_rows_taller_and_the_groove_keeps_a_narrow_DIP_s_width()
    {
        HoleData Hole(string name) => PoweredHoles.Single(hole => hole.Name == name);

        Assert.Equal(DipWidth.Narrow.RowSpacingMils(), Hole("g10").YMils - Hole("f10").YMils);
        Assert.Equal(Board.Holes.Single(hole => hole.Name == "bp1").YMils + 2 * Package.PinPitchMils, Hole("bp1").YMils);
        Assert.Equal(Board.Holes.Single(hole => hole.Name == "a1").YMils, Hole("a1").YMils);
        Assert.Equal(Board.Holes.Single(hole => hole.Name == "tp1").XMils, Hole("tp1").XMils);
    }
}
