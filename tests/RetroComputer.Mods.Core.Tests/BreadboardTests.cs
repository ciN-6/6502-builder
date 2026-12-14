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
}
