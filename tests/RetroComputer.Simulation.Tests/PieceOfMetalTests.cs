using RetroComputer.Modding;

namespace RetroComputer.Simulation.Tests;

/// <summary>What an observer of a part learns of the pieces of metal its pins are planted on (<see cref="IInterfacePart.SharesPieceOfMetal"/>).</summary>
public sealed class PieceOfMetalTests
{
    [Fact]
    public void Two_pins_planted_in_one_strip_share_its_metal_and_a_wire_to_another_does_not_count()
    {
        var builder = new CircuitBuilder();
        var board = builder.AddBreadboard();
        var probed = builder.AddPlanted(TestParts.ClockData, new Clock(), board, ["a1"]);
        var counter = builder.AddPlanted(TestParts.EdgeCounterData, new EdgeCounter(), board, ["c5"]);
        builder.Wire(CircuitPoint.AtHole(board, "e1"), CircuitPoint.AtHole(board, "a10"));
        var near = builder.AddPlanted(TestParts.ProbeData, new Probe(), board, ["e5"]);
        var wired = builder.AddPlanted(TestParts.ProbeData, new Probe(), board, ["b10"]);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(builder.Build());

        var (atCounter, atWire) = (engine.Observe(near, null)!, engine.Observe(wired, null)!);

        Assert.True(atCounter.SharesPieceOfMetal(1, TestParts.EdgeCounterData.Id, 1));
        // The clock's pin is on the same net, through the wire, but not on the same strip.
        Assert.False(atWire.SharesPieceOfMetal(1, TestParts.ClockData.Id, 1));
        Assert.False(atCounter.SharesPieceOfMetal(1, "test.nowhere", 1));
        Assert.False(atCounter.SharesPieceOfMetal(1, TestParts.EdgeCounterData.Id, 99));
        Assert.NotEqual(probed, counter);
    }

    [Fact]
    public void A_copy_that_is_not_powered_on_does_not_count()
    {
        var builder = new CircuitBuilder();
        var board = builder.AddBreadboard();
        builder.AddDip(TestParts.InverterData, new Inverter(), board, column: 10);
        var probe = builder.AddPlanted(TestParts.ProbeData, new Probe(), board, ["j10"]);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(builder.Build());

        Assert.False(engine.Observe(probe, null)!.SharesPieceOfMetal(1, TestParts.InverterData.Id, 1));

        var power = builder.AddPowerModule();
        builder.Wire(CircuitBuilder.Pin(power, 1), CircuitBuilder.Hole(board, "a10"));
        builder.Wire(CircuitBuilder.Pin(power, 2), CircuitBuilder.Hole(board, "j11"));
        engine = new SimulationEngine(seed: 1);
        engine.Load(builder.Build());

        Assert.True(engine.Observe(probe, null)!.SharesPieceOfMetal(1, TestParts.InverterData.Id, 1));
    }
}
