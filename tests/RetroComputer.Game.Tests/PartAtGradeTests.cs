namespace RetroComputer.Game.Tests;

/// <summary>A part at a grade: no grade named is the standard grade, whichever way it is compared or written.</summary>
public sealed class PartAtGradeTests
{
    [Fact]
    public void No_grade_is_the_standard_grade_for_equality_order_and_text()
    {
        var unnamed = new PartAtGrade("test.wire", null);
        var standard = new PartAtGrade("test.wire", "standard");

        Assert.Equal(standard, unnamed);
        Assert.Equal(standard.GetHashCode(), unnamed.GetHashCode());
        Assert.Equal(0, unnamed.CompareTo(standard));
        Assert.Equal("standard", unnamed.Grade);
        Assert.Contains("standard", unnamed.ToString(), StringComparison.Ordinal);
        Assert.True(unnamed.CompareTo(new PartAtGrade("test.wire", "z")) < 0);
    }

    [Fact]
    public void The_inventory_counts_an_unnamed_grade_with_the_standard_one()
    {
        var inventory = new Inventory();

        inventory.Add("test.wire", null, 2);
        inventory.Add("test.wire", "standard", 1);

        Assert.Equal(3, inventory.Count("test.wire", null));
        Assert.Equal(3, inventory.Count("test.wire", "standard"));
    }
}
