using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// The snapshot says which pins of which parts were in conflict since the one before: both sides of a short circuit,
/// at the offsets the topology gives, and nothing once it is over.
/// </summary>
public sealed class PinConflictSnapshotTests
{
    private const int High = 2, Low = 5;

    private static LoopDriver ShortedPair()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, new WorkbenchPoint(0, 0)));
        driver.Send(id => new PlacePart(id, High, TestParts.High.Id, null, default, [new(1, LoopDriver.Board, "a1"), new(2, LoopDriver.Board, "c1")]));
        driver.Send(id => new PlacePart(id, Low, TestParts.Low.Id, null, default, [new(1, LoopDriver.Board, "a2")]));
        return driver;
    }

    private static bool InConflict(Snapshot snapshot, int placedId, int pin)
    {
        var part = snapshot.Topology.Parts.Single(part => part.Part.Id == placedId);
        return snapshot.PinConflicts[part.PinOffset + pin - 1];
    }

    [Fact]
    public void The_pins_of_both_sides_of_a_short_circuit_are_flagged_and_no_other()
    {
        var driver = ShortedPair();
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();

        var snapshot = driver.Slice();

        Assert.Equal(3, snapshot.Topology.PinCount);
        Assert.Equal(snapshot.Topology.PinCount, snapshot.PinConflicts.Length);
        Assert.True(InConflict(snapshot, High, 1));
        Assert.True(InConflict(snapshot, Low, 1));
        Assert.False(InConflict(snapshot, High, 2));
    }

    [Fact]
    public void Nothing_is_flagged_while_switched_off()
    {
        var driver = ShortedPair();

        var snapshot = driver.Slice();

        Assert.Equal(3, snapshot.PinConflicts.Length);
        Assert.DoesNotContain(true, snapshot.PinConflicts.ToArray());
    }

    [Fact]
    public void Once_the_conflict_is_over_the_next_snapshot_shows_nothing()
    {
        var driver = ShortedPair();
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        Assert.True(InConflict(driver.Slice(), High, 1));

        driver.Send(id => new RemovePart(id, Low));
        driver.Slice();
        var after = driver.Slice();

        Assert.DoesNotContain(true, after.PinConflicts.ToArray());
    }

    [Fact]
    public void Power_off_clears_the_flags()
    {
        var driver = ShortedPair();
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        Assert.True(InConflict(driver.Slice(), High, 1));

        driver.Send(id => new SetPower(id, On: false));
        var off = driver.Slice();

        Assert.DoesNotContain(true, off.PinConflicts.ToArray());
    }
}
