namespace RetroComputer.Modding.Tests;

public sealed class NetLinksTests
{
    private static NetDrivers Drivers(params NetValue[] values)
    {
        var drivers = new NetDrivers();
        foreach (var value in values)
            drivers.Add(value);
        return drivers;
    }

    private static NetValue[] Values(NetLinks links, NetDrivers[] own) =>
        [.. Enumerable.Range(0, links.NetCount).Select(net => links.Resolve(net, own))];

    [Fact]
    public void A_pull_up_brings_a_weak_1_to_a_net_no_one_else_drives()
    {
        var links = new NetLinks(2, [new NetLink(0, 1, NetLinkKind.Resistor)]);

        Assert.Equal([NetValue.Strong1, NetValue.Weak1], Values(links, [Drivers(NetValue.Strong1), default]));
    }

    [Fact]
    public void A_strong_driver_on_the_far_side_of_the_resistor_wins_and_its_own_level_does_not_come_back()
    {
        var links = new NetLinks(2, [new NetLink(0, 1, NetLinkKind.Resistor)]);

        Assert.Equal([NetValue.Strong1, NetValue.Strong0], Values(links, [Drivers(NetValue.Strong1), Drivers(NetValue.Strong0)]));
        Assert.Equal([NetValue.Z, NetValue.Z], Values(links, [default, default]));
    }

    [Fact]
    public void Two_resistors_in_series_carry_a_weak_level_without_making_it_strong()
    {
        var links = new NetLinks(3, [new NetLink(0, 1, NetLinkKind.Resistor), new NetLink(1, 2, NetLinkKind.Resistor)]);

        Assert.Equal([NetValue.Strong0, NetValue.Weak0, NetValue.Weak0], Values(links, [Drivers(NetValue.Strong0), default, default]));
        Assert.Equal([NetValue.Weak1, NetValue.Weak1, NetValue.Weak1], Values(links, [Drivers(NetValue.Weak1), default, default]));
    }

    [Fact]
    public void Resistors_in_a_loop_hold_nothing_once_the_driver_is_gone()
    {
        // Two in parallel and a ring of three: a level the resistors brought never keeps itself up.
        var links = new NetLinks(3,
        [
            new NetLink(0, 1, NetLinkKind.Resistor), new NetLink(0, 1, NetLinkKind.Resistor),
            new NetLink(1, 2, NetLinkKind.Resistor), new NetLink(2, 0, NetLinkKind.Resistor),
        ]);

        Assert.Equal([NetValue.Strong1, NetValue.Weak1, NetValue.Weak1], Values(links, [Drivers(NetValue.Strong1), default, default]));
        Assert.Equal([NetValue.Z, NetValue.Z, NetValue.Z], Values(links, [default, default, default]));
    }

    [Fact]
    public void A_pull_up_and_a_pull_down_on_one_net_disagree_and_a_net_at_X_gives_X_weakly()
    {
        var links = new NetLinks(4, [new NetLink(0, 1, NetLinkKind.Resistor), new NetLink(2, 1, NetLinkKind.Resistor), new NetLink(3, 2, NetLinkKind.Resistor)]);

        Assert.Equal(NetValue.X, links.Resolve(1, [Drivers(NetValue.Strong1), default, Drivers(NetValue.Strong0), default]));
        Assert.Equal(NetValue.X, links.Resolve(1, [Drivers(NetValue.X), default, default, default]));
        Assert.Equal(NetValue.Strong0, links.Resolve(1, [Drivers(NetValue.X), Drivers(NetValue.Strong0), default, default]));
    }

    [Fact]
    public void A_made_contact_makes_two_nets_one_and_a_broken_one_parts_them()
    {
        var links = new NetLinks(3, [new NetLink(0, 1, NetLinkKind.Contact), new NetLink(1, 2, NetLinkKind.Resistor)]);
        NetDrivers[] own = [Drivers(NetValue.Strong0), default, Drivers(NetValue.Strong1)];

        Assert.False(links.IsClosed(0));
        Assert.Equal([NetValue.Strong0, NetValue.Weak1, NetValue.Strong1], Values(links, own));

        links.SetClosed(0, true);
        Assert.Equal([NetValue.Strong0, NetValue.Strong0, NetValue.Strong1], Values(links, own));
        Assert.Equal([0, 1], links.JoinedNets(1).ToArray().Order());
        Assert.False(links.Joined(1, own).IsShorted);

        own[1] = Drivers(NetValue.Strong1);
        Assert.True(links.Joined(0, own).IsShorted);
        Assert.Equal(NetValue.X, links.Resolve(0, own));
        Assert.Throws<InvalidOperationException>(() => links.SetClosed(1, true));
    }

    [Fact]
    public void Each_net_knows_which_nets_its_drivers_may_reach()
    {
        var links = new NetLinks(5, [new NetLink(0, 1, NetLinkKind.Contact), new NetLink(1, 2, NetLinkKind.Resistor)]);

        Assert.Equal([0, 1, 2], links.Neighbourhood(2).ToArray().Order());
        Assert.True(links.IsLinked(0));
        Assert.False(links.IsLinked(3));
        Assert.True(links.Neighbourhood(4).IsEmpty);
        Assert.Throws<ArgumentException>(() => new NetLinks(2, [new NetLink(0, 0, NetLinkKind.Resistor)]));
        Assert.Throws<ArgumentException>(() => new NetLinks(2, [new NetLink(0, 2, NetLinkKind.Contact)]));
    }
}
