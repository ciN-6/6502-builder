using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>Power, seeds, pacing and what the simulation tells: the logic loop slice by slice.</summary>
public sealed class PowerTests
{
    [Fact]
    public void Powered_on_the_build_runs_and_the_snapshot_shows_its_levels()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        var off = driver.Slice();
        Assert.False(off.IsPowered);
        Assert.Equal(NetValue.Z, ValueAtPin(off, 3, 2));

        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        var on = driver.Slice();

        Assert.True(on.IsPowered);
        Assert.True(on.IsRunning);
        Assert.Equal(NetValue.Strong1, ValueAtPin(on, 2, 1));
        Assert.Equal(NetValue.Strong0, ValueAtPin(on, 3, 2));
        Assert.Equal(1f, on.NetFractionsAtOne[on.Topology.Parts[1].NetOfPin[0]]);
        Assert.Equal(0f, on.NetFractionsAtOne[on.Topology.Parts[2].NetOfPin[1]]);
        // The slice that switches it on starts the clock: the next one simulates the 4 ms since.
        Assert.Equal(LogicLoop.SliceNanoseconds, on.SimulatedTime);
        Assert.Equal(1, on.TargetSpeed);
        Assert.IsType<PoweredOn>(Assert.Single(driver.Events()));
    }

    [Fact]
    public void A_slice_simulates_what_real_time_owes_but_never_more_than_4_ms()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice(TimeSpan.Zero);

        Assert.Equal(1_000_000, driver.Slice(TimeSpan.FromMilliseconds(1)).SimulatedTime);
        Assert.Equal(5_000_000, driver.Slice(TimeSpan.FromMilliseconds(10)).SimulatedTime);
        Assert.Equal(9_000_000, driver.Slice(TimeSpan.Zero).SimulatedTime);
        Assert.Equal(11_000_000, driver.Slice(TimeSpan.Zero).SimulatedTime);
        Assert.Equal(11_000_000, driver.Slice(TimeSpan.Zero).SimulatedTime);
    }

    [Fact]
    public void Falling_behind_is_told_once_and_the_time_owed_is_dropped()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice(TimeSpan.Zero);
        driver.Events();

        var late = driver.Slice(TimeSpan.FromSeconds(1));
        driver.Slice(TimeSpan.FromSeconds(1));
        var events = driver.Events();

        Assert.Equal(LogicLoop.SliceNanoseconds, late.SimulatedTime);
        Assert.Equal([new SimulationLate(1)], events);

        driver.Slice(TimeSpan.FromMilliseconds(4));
        driver.Slice(TimeSpan.FromSeconds(1));
        Assert.Equal([new SimulationLate(1)], driver.Events());
    }

    [Fact]
    public void Each_power_on_takes_a_new_seed_unless_it_replays_the_same()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 4, TestParts.Noise.Id, null, default));

        var first = RunFor(driver, replay: false, slices: 5);
        var second = RunFor(driver, replay: false, slices: 5);
        var replayed = RunFor(driver, replay: true, slices: 5);

        Assert.NotEqual(first.Seed, second.Seed);
        Assert.Equal(second.Seed, replayed.Seed);
        Assert.Equal(second.Levels, replayed.Levels);
        Assert.Equal([false, false, true], driver.Events().OfType<PoweredOn>().Select(on => on.Replayed));
    }

    [Fact]
    public void The_same_seed_replays_the_same_run_however_real_time_falls()
    {
        var steady = new LoopDriver(newSeed: () => 42);
        steady.Send(id => new PlacePart(id, 4, TestParts.Noise.Id, null, default));
        steady.Send(id => new SetPower(id, On: true));
        steady.Slice(TimeSpan.Zero);
        for (var i = 0; i < 4; i++) steady.Slice(TimeSpan.FromMilliseconds(3));

        var jerky = new LoopDriver(newSeed: () => 42);
        jerky.Send(id => new PlacePart(id, 4, TestParts.Noise.Id, null, default));
        jerky.Send(id => new SetPower(id, On: true));
        jerky.Slice(TimeSpan.Zero);
        jerky.Slice(TimeSpan.FromMilliseconds(1));
        jerky.Slice(TimeSpan.FromMilliseconds(11));

        var a = steady.Slice(TimeSpan.Zero);
        var b = jerky.Slice(TimeSpan.Zero);
        while (b.SimulatedTime < a.SimulatedTime)
            b = jerky.Slice(TimeSpan.Zero);
        Assert.Equal(12_000_000, a.SimulatedTime);
        Assert.Equal(a.SimulatedTime, b.SimulatedTime);
        Assert.Equal(a.NetValues.ToArray(), b.NetValues.ToArray());
        Assert.Equal(a.EventCount, b.EventCount);
    }

    [Fact]
    public void A_short_circuit_is_told_when_it_starts()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new PlacePart(id, 5, TestParts.Low.Id, null, default, [new(1, Board, "a3")]));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        driver.Slice();

        var events = driver.Events();

        Assert.IsType<PoweredOn>(events[0]);
        var shortCircuit = Assert.IsType<ShortCircuit>(Assert.Single(events.Skip(1)));
        Assert.Equal(0, shortCircuit.Time);
        Assert.Contains(shortCircuit.PlacedId, (int[])[2, 5]);
    }

    [Fact]
    public void A_short_circuit_is_told_afresh_after_the_power_is_cut()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new PlacePart(id, 5, TestParts.Low.Id, null, default, [new(1, Board, "a3")]));
        foreach (var on in (bool[])[true, false, true])
        {
            driver.Send(id => new SetPower(id, on));
            driver.Slice();
            driver.Slice();
        }

        Assert.Equal([0, 0], driver.Events().OfType<ShortCircuit>().Select(shortCircuit => shortCircuit.Time));
    }

    [Fact]
    public void A_part_exception_switches_the_workbench_off_and_is_told()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        driver.Events();

        driver.Send(id => new PlacePart(id, 6, TestParts.Thrower.Id, null, default, [new(1, Board, "a4")]));
        var snapshot = driver.Slice();

        var thrown = Assert.IsType<PartExceptionThrown>(Assert.Single(driver.Events()));
        Assert.Equal(("test", TestParts.Thrower.Id, 6), (thrown.ModId, thrown.PartId, thrown.PlacedId));
        Assert.IsType<InvalidOperationException>(thrown.Exception);
        Assert.False(snapshot.IsPowered);
    }

    [Fact]
    public void A_part_placed_while_running_runs_at_once()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();

        driver.Send(id => new PlacePart(id, 2, TestParts.High.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new PlacePart(id, 3, TestParts.Inverter.Id, null, default, [new(1, Board, "a2"), new(2, Board, "b1")]));
        var snapshot = driver.Slice();

        Assert.Equal(NetValue.Strong0, ValueAtPin(snapshot, 3, 2));
    }

    [Fact]
    public void Switched_off_the_build_stays_and_its_nets_read_Z()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        driver.Send(id => new SetPower(id, On: false));
        var off = driver.Slice();

        Assert.False(off.IsPowered);
        Assert.Equal(0, off.AchievedSpeed);
        Assert.Equal(3, off.Topology.Parts.Length);
        Assert.All(off.NetValues.ToArray(), value => Assert.Equal(NetValue.Z, value));
        Assert.Equal(Timeout.InfiniteTimeSpan, driver.Loop.RunSlice());
    }

    private static (ulong Seed, List<NetValue[]> Levels) RunFor(LoopDriver driver, bool replay, int slices)
    {
        driver.Send(id => new SetPower(id, On: true, ReplaySameSeed: replay));
        var levels = new List<NetValue[]>();
        var seed = 0UL;
        for (var i = 0; i < slices; i++)
        {
            var snapshot = driver.Slice();
            seed = snapshot.Seed;
            levels.Add(snapshot.NetValues.ToArray());
        }
        driver.Send(id => new SetPower(id, On: false));
        driver.Slice();
        return (seed, levels);
    }
}
