using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary><see cref="BendWire"/>: the Bends a wire passes through, given all at once, kept and saved.</summary>
public sealed class BendWireTests : IDisposable
{
    private const int WireId = 5;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Bending_a_wire_keeps_its_id_grade_and_ends_and_changes_the_build()
    {
        var driver = Wired();
        var before = driver.Slice();

        driver.Send(id => new BendWire(id, WireId, [new WorkbenchPoint(150, -200), new WorkbenchPoint(250, -100)]));
        var after = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.True(after.Topology.Version > before.Topology.Version);
        Assert.True(driver.Career.MainWorkbench.Build.TryGetWire(WireId, out var wire));
        Assert.Equal(
            new PlacedWire(WireId, TestParts.Wire.Id, "standard", Hole("a1"), Hole("b4"), []),
            wire with { Bends = [] });
        Assert.Equal([new WorkbenchPoint(150, -200), new WorkbenchPoint(250, -100)], wire.Bends);
        Assert.False(driver.Career.MainWorkbench.Build.IsFree(Board, "a1"));
    }

    [Fact]
    public void Changing_only_the_corner_flag_of_a_bend_is_a_build_change()
    {
        var driver = Wired();
        driver.Send(id => new BendWire(id, WireId, [new WorkbenchPoint(150, -200)]));
        var before = driver.Slice();

        driver.Send(id => new BendWire(id, WireId, [new WorkbenchPoint(150, -200, true)]));
        var after = driver.Slice();

        Assert.True(after.Topology.Version > before.Topology.Version);
        Assert.True(driver.Career.MainWorkbench.Build.TryGetWire(WireId, out var wire));
        Assert.True(wire.Bends[0].Corner);
    }

    [Fact]
    public void The_corners_survive_a_save_and_a_load()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Wired();
        driver.Send(id => new BendWire(id, WireId, [new WorkbenchPoint(150, -200, true), new WorkbenchPoint(250, -100)]));
        driver.Slice();

        data.SaveCareer("career-1", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var loaded = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetWire(WireId, out var wire));
        Assert.Equal([new WorkbenchPoint(150, -200, true), new WorkbenchPoint(250, -100)], wire.Bends);
    }

    [Fact]
    public void An_unknown_wire_is_refused()
    {
        var driver = Wired();

        var refused = driver.Send(id => new BendWire(id, 42, [new WorkbenchPoint(0, 0)]));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.NoSuchWire), (rejected.CommandId, rejected.MessageKey));
    }

    [Fact]
    public void The_bends_survive_a_save_and_a_load()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Wired();
        driver.Send(id => new BendWire(id, WireId, [new WorkbenchPoint(150, -200)]));
        driver.Slice();

        data.SaveCareer("career-1", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var loaded = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetWire(WireId, out var wire));
        Assert.Equal([new WorkbenchPoint(150, -200)], wire.Bends);
    }

    private static LoopDriver Wired()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new AddWire(id, WireId, TestParts.Wire.Id, null, Hole("a1"), Hole("b4")));
        driver.Slice();
        Assert.Empty(driver.Events());
        return driver;
    }
}
