using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// The logic loop as the game starts it, with no career, until "New career" makes one: what it shows before,
/// and how a new career takes the place of the one played.
/// </summary>
public sealed class NewCareerTests
{
    [Fact]
    public void Before_any_career_the_loop_shows_an_empty_workbench_and_refuses_what_needs_a_career()
    {
        var driver = WithoutCareer();

        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new SetPower(id, On: true));
        var snapshot = driver.Slice();

        Assert.Equal(2, snapshot.LastCommandId);
        Assert.False(snapshot.IsPowered);
        Assert.Empty(snapshot.Topology.Parts);
        Assert.Empty(snapshot.Career.Inventory);
        Assert.Equal(default, snapshot.Career.Money);
        Assert.Equal(
            [new Rejected(1, RejectionKeys.NoCareer, []), new Rejected(2, RejectionKeys.NoCareer, [])],
            driver.Events().Cast<Rejected>().Select(rejected => rejected with { Arguments = [] }));
    }

    [Fact]
    public void New_career_makes_a_career_whose_first_tech_unlocks_at_once()
    {
        var driver = WithoutCareer(TestTechs.Tree(TestTechs.Start), newCareer: () => new Career());

        driver.Send(id => new NewCareer(id));
        var snapshot = driver.Slice();

        Assert.Equal(1, snapshot.LastCommandId);
        Assert.Equal(["test.start"], snapshot.Career.UnlockedTechs);
        Assert.Equal(new Money(2000), snapshot.Career.Money);
        Assert.Equal(1, snapshot.Career.Inventory[TestParts.Board.Id]);
        Assert.Equal([new TechUnlocked("test.start", "test.tech.start")], driver.Events());
    }

    [Fact]
    public void A_new_career_takes_the_place_of_the_one_played_switched_off_with_a_new_build_and_no_seed()
    {
        var driver = WithoutCareer();
        driver.Send(id => new NewCareer(id));
        driver.PlaceInverterCircuit();
        driver.Send(id => new SetPower(id, On: true));
        var played = driver.Slice();
        Assert.True(played.IsPowered);
        Assert.NotEqual(0ul, played.Seed);

        driver.Send(id => new NewCareer(id));
        var fresh = driver.Slice();

        Assert.False(fresh.IsPowered);
        Assert.Equal(0ul, fresh.Seed);
        Assert.Empty(fresh.Topology.Parts);
        Assert.True(fresh.Topology.Version > played.Topology.Version, "The view draws the new, empty build.");
        Assert.True(fresh.Career.Version > played.Career.Version, "The view shows the new career's inventory.");
        Assert.Equal(TestParts.Career().Inventory.Count(TestParts.Board.Id), fresh.Career.Inventory[TestParts.Board.Id]);

        driver.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        driver.Slice();
        Assert.Equal(RejectionKeys.NoSeedToReplay, Assert.IsType<Rejected>(driver.Events()[^1]).MessageKey);
    }
}
