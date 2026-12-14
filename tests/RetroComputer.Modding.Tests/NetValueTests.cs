namespace RetroComputer.Modding.Tests;

public sealed class NetValueTests
{
    [Fact]
    public void A_net_no_one_drives_is_Z()
    {
        Assert.Equal(NetValue.Z, default(NetValue));
    }

    [Theory]
    [InlineData(NetValue.Strong0, NetValue.Strong1)]
    [InlineData(NetValue.Weak0, NetValue.Weak1)]
    public void Two_drivers_of_the_same_strength_that_disagree_give_X(NetValue a, NetValue b)
    {
        Assert.Equal(NetValue.X, NetDrivers.Resolve([a, b]));
        Assert.Equal(NetValue.X, NetDrivers.Resolve([b, a]));
    }

    [Theory]
    [InlineData(NetValue.Strong0, NetValue.Weak1, NetValue.Strong0)]
    [InlineData(NetValue.Strong1, NetValue.Weak0, NetValue.Strong1)]
    [InlineData(NetValue.Strong1, NetValue.Weak1, NetValue.Strong1)]
    public void A_strong_driver_wins_over_a_weak_one(NetValue strong, NetValue weak, NetValue expected)
    {
        Assert.Equal(expected, NetDrivers.Resolve([strong, weak]));
        Assert.Equal(expected, NetDrivers.Resolve([weak, strong]));
    }

    [Theory]
    [InlineData(NetValue.Strong0)]
    [InlineData(NetValue.Strong1)]
    [InlineData(NetValue.Weak0)]
    [InlineData(NetValue.Weak1)]
    [InlineData(NetValue.X)]
    [InlineData(NetValue.Z)]
    public void Z_leaves_the_other_driver_alone_and_agreeing_drivers_keep_their_value(NetValue value)
    {
        Assert.Equal(value, NetDrivers.Resolve([value, NetValue.Z]));
        Assert.Equal(value, NetDrivers.Resolve([NetValue.Z, value]));
        Assert.Equal(value, NetDrivers.Resolve([value, value]));
    }

    [Theory]
    [InlineData(NetValue.Strong0)]
    [InlineData(NetValue.Strong1)]
    [InlineData(NetValue.Weak0)]
    [InlineData(NetValue.Weak1)]
    [InlineData(NetValue.Z)]
    public void X_wins_over_everything(NetValue other)
    {
        Assert.Equal(NetValue.X, NetDrivers.Resolve([NetValue.X, other]));
        Assert.Equal(NetValue.X, NetDrivers.Resolve([other, NetValue.X]));
    }

    [Fact]
    public void A_strong_driver_wins_over_weak_drivers_that_disagree()
    {
        Assert.Equal(NetValue.Strong1, NetDrivers.Resolve([NetValue.Weak0, NetValue.Weak1, NetValue.Strong1]));
        Assert.Equal(NetValue.Strong1, NetDrivers.Resolve([NetValue.Weak0, NetValue.Strong1, NetValue.Weak1]));
        Assert.Equal(NetValue.Strong1, NetDrivers.Resolve([NetValue.Strong1, NetValue.Weak0, NetValue.Weak1]));
    }

    [Fact]
    public void No_driver_gives_Z()
    {
        Assert.Equal(NetValue.Z, NetDrivers.Resolve([]));
        Assert.Equal(NetValue.Z, new NetDrivers().Value);
    }

    [Fact]
    public void Drivers_add_up_one_at_a_time()
    {
        var drivers = new NetDrivers();
        drivers.Add(NetValue.Weak1);
        Assert.Equal(NetValue.Weak1, drivers.Value);

        drivers.Add(NetValue.Strong0);
        Assert.Equal(NetValue.Strong0, drivers.Value);

        drivers.Add(NetValue.Strong1);
        Assert.Equal(NetValue.X, drivers.Value);
    }

    [Theory]
    [InlineData(NetValue.Strong1, true, false)]
    [InlineData(NetValue.Weak1, true, false)]
    [InlineData(NetValue.Strong0, false, true)]
    [InlineData(NetValue.Weak0, false, true)]
    [InlineData(NetValue.Z, false, false)]
    [InlineData(NetValue.X, false, false)]
    public void Level_ignores_strength(NetValue value, bool high, bool low)
    {
        Assert.Equal(high, value.IsHigh());
        Assert.Equal(low, value.IsLow());
    }
}
