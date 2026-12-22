using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>The core cables, drawn on a breadboard of the core mod through the three channels on the real logic thread.</summary>
public sealed class CableTests
{
    private const int Board = 1, Supply = 2;

    private static WireEnd Row(string row, int firstColumn, int plugs) =>
        new([.. Enumerable.Range(firstColumn, plugs).Select(column => CircuitPoint.AtHole(Board, $"{row}{column}"))]);

    /// <summary>The power module's two pins take the 2-conductor cable; four pins in a row are on a header of the Arduino Mega.</summary>
    [Theory]
    [InlineData("core.cable-2", "core.power-module", new[] { 1, 2 })]
    [InlineData("core.cable-4", "core.arduino-mega", new[] { 7, 6, 5, 4 })]
    public void A_core_cable_from_a_row_of_pins_to_a_row_of_a_breadboard_carries_each_conductor_in_a_net_of_its_own(string part, string supply, int[] pinRow)
    {
        var conductors = pinRow.Length;
        var career = new Career();
        career.Inventory.Add(part, 1);
        career.Inventory.Add("core.breadboard", 1);
        career.Inventory.Add(supply, 1);
        using var client = new FakeClient(CoreMod.Loaded, career);
        client.WaitFor(_ => true);

        var pins = new WireEnd([.. pinRow.Select(pin => CircuitPoint.AtPin(Supply, pin))]);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", null, default));
        client.Send(id => new PlacePart(id, Supply, supply, null, new WorkbenchPoint(0, -3000)));
        client.Send(id => new AddWire(id, 3, part, null, pins, Row("a", 5, conductors)));
        var drawn = client.WaitForAllCommands();

        Assert.Empty(client.Events.OfType<Rejected>());
        var cable = Assert.Single(drawn.Topology.Wires);
        Assert.Equal(conductors, cable.Wire.Conductors);
        Assert.Equal(conductors, cable.Nets.Distinct().Count());
        for (var i = 0; i < conductors; i++)
            Assert.Equal(drawn.Topology.NetOf(CircuitPoint.AtPin(Supply, pinRow[i])), drawn.Topology.NetOf(CircuitPoint.AtHole(Board, $"e{5 + i}")));
    }

    [Fact]
    public void A_core_cable_of_eight_conductors_takes_eight_holes_at_each_end()
    {
        var career = new Career();
        career.Inventory.Add("core.cable-8", 1);
        career.Inventory.Add("core.wire", 1);
        career.Inventory.Add("core.breadboard", 1);
        using var client = new FakeClient(CoreMod.Loaded, career);
        client.WaitFor(_ => true);

        client.Send(id => new PlacePart(id, Board, "core.breadboard", null, default));
        client.Send(id => new AddWire(id, 2, "core.cable-8", null, Row("a", 5, 8), Row("j", 20, 8)));
        var drawn = client.WaitForAllCommands();

        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Equal(8, Assert.Single(drawn.Topology.Wires).Wire.Conductors);
        client.Send(id => new AddWire(id, 3, "core.wire", null, CircuitPoint.AtHole(Board, "a12"), CircuitPoint.AtHole(Board, "a30")));
        client.WaitForAllCommands();
        Assert.Equal(RejectionKeys.HoleOccupied, Assert.Single(client.Events.OfType<Rejected>()).MessageKey);
    }

    [Fact]
    public void A_core_cable_laid_along_one_strip_is_allowed_and_shorts_its_conductors()
    {
        var career = new Career();
        career.Inventory.Add("core.cable-2", 1);
        career.Inventory.Add("core.breadboard", 1);
        career.Inventory.Add("core.power-module", 1);
        using var client = new FakeClient(CoreMod.Loaded, career);
        client.WaitFor(_ => true);

        var column = new WireEnd([CircuitPoint.AtHole(Board, "a5"), CircuitPoint.AtHole(Board, "b5")], Orientation.Quarter);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", null, default));
        client.Send(id => new PlacePart(id, Supply, "core.power-module", null, new WorkbenchPoint(0, -2000)));
        client.Send(id => new AddWire(id, 3, "core.cable-2", null, column, new WireEnd([CircuitPoint.AtPin(Supply, 1), CircuitPoint.AtPin(Supply, 2)])));
        var drawn = client.WaitForAllCommands();

        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Equal(drawn.Topology.NetOf(CircuitPoint.AtPin(Supply, 1)), drawn.Topology.NetOf(CircuitPoint.AtPin(Supply, 2)));
    }

    [Theory]
    [InlineData("core.cable-2", 2)]
    [InlineData("core.cable-4", 4)]
    [InlineData("core.cable-8", 8)]
    public void An_end_of_a_core_cable_moved_takes_its_conductors_with_it(string part, int conductors)
    {
        var career = new Career();
        career.Inventory.Add(part, 1);
        career.Inventory.Add("core.breadboard", 1);
        using var client = new FakeClient(CoreMod.Loaded, career);
        client.WaitFor(_ => true);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", null, default));
        client.Send(id => new AddWire(id, 2, part, null, Row("a", 5, conductors), Row("j", 20, conductors)));

        client.Send(id => new MoveWireEnd(id, 2, WireEndSide.From, Row("a", 6, conductors)));
        var moved = client.WaitForAllCommands();

        Assert.Empty(client.Events.OfType<Rejected>());
        var cable = Assert.Single(moved.Topology.Wires);
        Assert.Equal(Row("a", 6, conductors), cable.Wire.From);
        for (var i = 0; i < conductors; i++)
            Assert.Equal(moved.Topology.NetOf(CircuitPoint.AtHole(Board, $"j{20 + i}")), moved.Topology.NetOf(CircuitPoint.AtHole(Board, $"e{6 + i}")));
    }
}
