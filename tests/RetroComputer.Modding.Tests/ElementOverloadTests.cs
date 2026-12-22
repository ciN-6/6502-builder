namespace RetroComputer.Modding.Tests;

/// <summary>The rule that says when an element with too much current burns out.</summary>
public sealed class ElementOverloadTests
{
    private const long Second = 1_000_000_000;

    [Fact]
    public void Above_the_limit_it_grows_by_the_current_over_the_limit_less_one_each_second_either_way()
    {
        foreach (var amperes in new[] { 0.05, -0.05 })
        {
            var overload = new ElementOverload(0.02);
            Assert.True(overload.Follow(amperes, now: Second));

            Assert.Equal(0.75, overload.At(3 * Second / 2), 9);
            Assert.InRange(overload.BurnsAt, Second + 666_666_666, Second + 666_666_667);
            Assert.Equal(1, overload.At(10 * Second));
        }
    }

    [Fact]
    public void At_the_limit_or_under_it_stays_where_it_is()
    {
        var overload = new ElementOverload(0.02);

        Assert.False(overload.Follow(0.02, 0));
        Assert.Equal((0, ElementOverload.Never), (overload.At(100 * Second), overload.BurnsAt));

        overload.Follow(0.03, 100 * Second);
        Assert.True(overload.Follow(0, 101 * Second));
        Assert.Equal((0.5, ElementOverload.Never), (overload.At(500 * Second), overload.BurnsAt));

        overload.Follow(0.03, 500 * Second);
        Assert.Equal(501 * Second, overload.BurnsAt);
    }

    [Fact]
    public void Built_up_in_pieces_it_burns_at_the_nanosecond_it_would_in_one()
    {
        var overload = new ElementOverload(0.03);
        for (var piece = 0L; piece < 14; piece++)
        {
            overload.Follow(0.05, 2 * piece * Second / 10);
            overload.Follow(0, (2 * piece + 1) * Second / 10);
        }
        overload.Follow(0.05, 28 * Second / 10);

        Assert.Equal(29 * Second / 10, overload.BurnsAt);
    }

    [Fact]
    public void A_current_so_little_above_the_limit_that_no_time_is_long_enough_never_burns()
    {
        var overload = new ElementOverload(1);

        overload.Follow(1 + 1e-12, 0);

        Assert.Equal(ElementOverload.Never, overload.BurnsAt);
    }
}
