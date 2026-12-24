using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>A DIP with legs missing in the rules layer: the pin keeps its number, but nothing plants it or plugs onto it.</summary>
public sealed class MissingLegTests
{
    private const int Board = LoopDriver.Board;

    private static readonly PartData Can = new(
        "test.can", "test.part.can",
        [new(1, "A", PinKind.NotConnected), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow) { Legs = [1] },
        new Money(10));

    [Fact]
    public void A_pin_with_no_leg_is_neither_planted_nor_wired_onto()
    {
        var registry = TestParts.Registry();
        registry.Register(Can);
        var career = TestParts.Career();
        career.Inventory.Add(Can.Id, 2);
        var clock = new ManualClock();
        var loop = new LogicLoop(registry, career, clock);
        loop.Send(new PlacePart(1, Board, TestParts.Board.Id, null, default));
        loop.Send(new PlacePart(2, 20, Can.Id, null, default, [new(1, Board, "a4"), new(2, Board, "b4")]));
        loop.Send(new PlacePart(3, 21, Can.Id, null, default, [new(1, Board, "a4")]));
        loop.Send(new AddWire(4, 30, TestParts.Wire.Id, null, CircuitPoint.AtPin(21, 2), CircuitPoint.AtHole(Board, "b1")));
        loop.RunSlice();

        var rejected = new List<(long, string)>();
        while (loop.TryTakeEvent(out var gameEvent))
        {
            if (gameEvent is Rejected refusal)
                rejected.Add((refusal.CommandId, refusal.MessageKey));
        }
        Assert.Equal([(2L, RejectionKeys.NoSuchPin), (4L, RejectionKeys.NoSuchPin)], rejected);
    }
}
