using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>The ends of an instrument's probes: placed, moved with what holds them, saved and undone.</summary>
public sealed class ProbeCommandTests : IDisposable
{
    private const int Low = 2, Scope = 3, Board2 = 9;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static CircuitPoint Hole(string hole, int holder = Board) => CircuitPoint.AtHole(holder, hole);

    /// <summary>The board, the analyser and nothing planted.</summary>
    private static LoopDriver WithScope(DataFolder? data = null, int scope = Scope, int board = Board)
    {
        var driver = new LoopDriver(data: data);
        driver.Send(id => new PlacePart(id, board, TestParts.Board.Id, null, new WorkbenchPoint(0, 0)));
        driver.Send(id => new PlacePart(id, scope, TestParts.Analyser.Id, null, new WorkbenchPoint(2000, 0)));
        return driver;
    }

    private static List<(int Pin, int Holder, string Hole)> Pins(LoopDriver driver, int placedId = Scope) =>
        [.. driver.Slice().Topology.Parts.Single(part => part.Part.Id == placedId).Part.PlantedPins.Select(pin => (pin.Pin, pin.HolderId, pin.Hole))];

    private static string Refusal(LoopDriver driver)
    {
        driver.Slice();
        return Assert.IsType<Rejected>(Assert.Single(driver.Events())).MessageKey;
    }

    [Fact]
    public void A_probe_is_planted_end_by_end_moved_and_unplugged()
    {
        var driver = WithScope();

        driver.Send(id => new PlaceProbe(id, Scope, 0, Hole("a1"), null));
        Assert.Equal([(1, Board, "a1")], Pins(driver));
        driver.Send(id => new PlaceProbe(id, Scope, 0, Hole("a1"), Hole("b1")));
        driver.Send(id => new PlaceProbe(id, Scope, 1, Hole("a2"), Hole("b2")));
        driver.Send(id => new PlaceProbe(id, Scope, 0, Hole("a3"), Hole("b1")));
        Assert.Equal([(1, Board, "a3"), (2, Board, "b1"), (3, Board, "a2"), (4, Board, "b2")], Pins(driver));
        driver.Send(id => new PlaceProbe(id, Scope, 1, null, null));
        Assert.Equal([(1, Board, "a3"), (2, Board, "b1")], Pins(driver));
        Assert.Empty(driver.Events());
    }

    [Theory]
    [InlineData(0, "a2", "b1", RejectionKeys.HoleOccupied)]    // taken by the other probe
    [InlineData(0, "a1", "a1", RejectionKeys.HoleOccupied)]
    [InlineData(0, "z9", "b1", RejectionKeys.NoSuchHole)]
    [InlineData(2, "a1", "b1", RejectionKeys.NoSuchProbe)]
    public void A_probe_goes_into_free_holes_or_nothing_changes(int probe, string tip, string ground, string key)
    {
        var driver = WithScope();
        driver.Send(id => new PlaceProbe(id, Scope, 1, Hole("a2"), null));
        driver.Slice();

        driver.Send(id => new PlaceProbe(id, Scope, probe, Hole(tip), Hole(ground)));

        Assert.Equal(key, Refusal(driver));
        Assert.Equal([(3, Board, "a2")], Pins(driver));
    }

    [Fact]
    public void A_probe_takes_no_wire_goes_into_no_pin_and_is_planted_by_no_placing()
    {
        var driver = WithScope();

        driver.Send(id => new AddWire(id, 20, TestParts.Wire.Id, null, CircuitPoint.AtPin(Scope, 1), Hole("a1")));
        Assert.Equal(RejectionKeys.ProbePin, Refusal(driver));
        driver.Send(id => new PlaceProbe(id, Scope, 0, CircuitPoint.AtPin(Scope, 3), null));
        Assert.Equal(RejectionKeys.ProbeNotInHole, Refusal(driver));
        driver.Send(id => new RemovePart(id, Scope));
        driver.Send(id => new PlacePart(id, 30, TestParts.Analyser.Id, null, default, [new(1, Board, "a1")]));
        Assert.Equal(RejectionKeys.ProbePin, Refusal(driver));
    }

    [Fact]
    public void Moving_the_instrument_leaves_its_probes_in_their_holes_and_moving_the_board_takes_them_with_their_holes()
    {
        var driver = WithScope();
        driver.Send(id => new PlacePart(id, Low, TestParts.Low.Id, null, default, [new(1, Board, "c1")]));
        driver.Send(id => new PlaceProbe(id, Scope, 0, Hole("a1"), Hole("b1")));

        driver.Send(id => new MovePart(id, Scope, new WorkbenchPoint(3000, 500)));
        var moved = driver.Slice().Topology.Parts.Single(part => part.Part.Id == Scope).Part;
        Assert.Equal((new WorkbenchPoint(3000, 500), 2), (moved.Position, moved.PlantedPins.Count));

        driver.Send(id => new MovePart(id, Board, new WorkbenchPoint(400, 400)));
        var after = driver.Slice().Topology.Parts;
        Assert.Empty(driver.Events());
        Assert.Equal(new WorkbenchPoint(3000, 500), after.Single(part => part.Part.Id == Scope).Part.Position);
        Assert.Equal([(1, Board, "a1"), (2, Board, "b1")], Pins(driver));
    }

    [Fact]
    public void A_probe_placed_is_undone_and_removing_the_instrument_takes_its_probes_which_an_undo_puts_back()
    {
        var driver = WithScope();
        driver.Send(id => new PlaceProbe(id, Scope, 0, Hole("a1"), Hole("b1")));
        driver.Send(id => new Undo(id));
        Assert.Empty(Pins(driver));
        Assert.Equal(UndoKeys.PlaceProbe, Assert.IsType<Undone>(Assert.Single(driver.Events())).Step.Key);
        driver.Send(id => new Redo(id));
        driver.Slice();
        driver.Events();

        driver.Send(id => new RemovePart(id, Board));
        Assert.Equal(RejectionKeys.PartNotFree, Refusal(driver));
        driver.Send(id => new RemovePart(id, Scope));
        driver.Send(id => new PlaceProbe(id, Scope, 0, Hole("a1"), null));
        Assert.Equal(RejectionKeys.NoSuchPart, Refusal(driver));
        driver.Send(id => new RemovePart(id, Board));
        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));

        Assert.Equal([(1, Board, "a1"), (2, Board, "b1")], Pins(driver));
    }

    [Fact]
    public void Probes_and_settings_are_saved_even_in_an_instrument_placed_before_the_board_that_holds_them()
    {
        var data = new DataFolder(_folder.Path);
        var driver = WithScope(data, scope: Scope, board: Board2);
        driver.Send(id => new PlaceProbe(id, Scope, 0, Hole("a1", Board2), Hole("b1", Board2)));
        driver.Slice();
        driver.Loop.Quit();

        var build = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(build.TryGetPart(Scope, out var scope));
        Assert.Equal([new PlantedPin(1, Board2, "a1"), new PlantedPin(2, Board2, "b1")], scope.PlantedPins);
    }
}
