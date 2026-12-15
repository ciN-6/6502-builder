using RetroComputer.Game.Logic;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>An instrument's reading reaches the view in the snapshot, at the offset the topology gives it.</summary>
public sealed class ReadingTests
{
    private const int Meter = 3;

    [Fact]
    public void The_snapshot_carries_what_an_instrument_wrote_in_its_reading_and_zeros_while_switched_off()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, 2, TestParts.Low.Id, null, default));
        driver.Send(id => new PlacePart(id, Meter, TestParts.Meter.Id, null, new WorkbenchPoint(1000, 0)));
        var off = driver.Slice();
        var offset = off.Topology.Parts.Single(part => part.Part.Id == Meter).ReadingOffset;
        Assert.Equal(0, offset);
        Assert.Equal([0.0, 0.0], off.Readings.ToArray());

        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        var on = driver.Slice();

        Assert.Equal(7, on.Readings[offset]);
        Assert.Equal(on.SimulatedTime / 1000, on.Readings[offset + 1]);
        Assert.True(on.Readings[offset + 1] > 0);
    }
}
