using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>The ends of an instrument's probes: placed, moved with what holds them, saved and undone.</summary>
public sealed class ProbeCommandTests : IDisposable
{
    private const int Low = 2, OscilloscopeId = 3, Board2 = 9;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static CircuitPoint Hole(string hole, int holder = Board) => CircuitPoint.AtHole(holder, hole);

    /// <summary>The board, the analyser and nothing planted.</summary>
    private static LoopDriver WithOscilloscope(DataFolder? data = null, int oscilloscope = OscilloscopeId, int board = Board)
    {
        var driver = new LoopDriver(data: data);
        driver.Send(id => new PlacePart(id, board, TestParts.Board.Id, null, new WorkbenchPoint(0, 0)));
        driver.Send(id => new PlacePart(id, oscilloscope, TestParts.Analyser.Id, null, new WorkbenchPoint(2000, 0)));
        return driver;
    }

    private static List<(int Pin, int Holder, string Hole)> Pins(LoopDriver driver, int placedId = OscilloscopeId) =>
        [.. driver.Slice().Topology.Parts.Single(part => part.Part.Id == placedId).Part.PlantedPins.Select(pin => (pin.Pin, pin.HolderId, pin.Hole))];

    private static string Refusal(LoopDriver driver)
    {
        driver.Slice();
        return Assert.IsType<Rejected>(Assert.Single(driver.Events())).MessageKey;
    }

    [Fact]
    public void A_probe_is_planted_end_by_end_moved_and_unplugged()
    {
        var driver = WithOscilloscope();

        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, Hole("a1"), null));
        Assert.Equal([(1, Board, "a1")], Pins(driver));
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, Hole("a1"), Hole("b1")));
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 1, Hole("a2"), Hole("b2")));
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, Hole("a3"), Hole("b1")));
        Assert.Equal([(1, Board, "a3"), (2, Board, "b1"), (3, Board, "a2"), (4, Board, "b2")], Pins(driver));
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 1, null, null));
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
        var driver = WithOscilloscope();
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 1, Hole("a2"), null));
        driver.Slice();

        driver.Send(id => new PlaceProbe(id, OscilloscopeId, probe, Hole(tip), Hole(ground)));

        Assert.Equal(key, Refusal(driver));
        Assert.Equal([(3, Board, "a2")], Pins(driver));
    }

    [Fact]
    public void A_probe_takes_no_wire_goes_into_no_pin_and_is_planted_by_no_placing()
    {
        var driver = WithOscilloscope();

        driver.Send(id => new AddWire(id, 20, TestParts.Wire.Id, null, CircuitPoint.AtPin(OscilloscopeId, 1), Hole("a1")));
        Assert.Equal(RejectionKeys.ProbePin, Refusal(driver));
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, CircuitPoint.AtPin(OscilloscopeId, 3), null));
        Assert.Equal(RejectionKeys.ProbeNotInHole, Refusal(driver));
        driver.Send(id => new RemovePart(id, OscilloscopeId));
        driver.Send(id => new PlacePart(id, 30, TestParts.Analyser.Id, null, default, [new(1, Board, "a1")]));
        Assert.Equal(RejectionKeys.ProbePin, Refusal(driver));
    }

    [Fact]
    public void Moving_the_instrument_leaves_its_probes_in_their_holes_and_moving_the_board_takes_them_with_their_holes()
    {
        var driver = WithOscilloscope();
        driver.Send(id => new PlacePart(id, Low, TestParts.Low.Id, null, default, [new(1, Board, "c1")]));
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, Hole("a1"), Hole("b1")));

        driver.Send(id => new MovePart(id, OscilloscopeId, new WorkbenchPoint(3000, 500)));
        var moved = driver.Slice().Topology.Parts.Single(part => part.Part.Id == OscilloscopeId).Part;
        Assert.Equal((new WorkbenchPoint(3000, 500), 2), (moved.Position, moved.PlantedPins.Count));

        driver.Send(id => new MovePart(id, Board, new WorkbenchPoint(400, 400)));
        var after = driver.Slice().Topology.Parts;
        Assert.Empty(driver.Events());
        Assert.Equal(new WorkbenchPoint(3000, 500), after.Single(part => part.Part.Id == OscilloscopeId).Part.Position);
        Assert.Equal([(1, Board, "a1"), (2, Board, "b1")], Pins(driver));
    }

    [Fact]
    public void A_probe_placed_is_undone_and_removing_the_instrument_takes_its_probes_which_an_undo_puts_back()
    {
        var driver = WithOscilloscope();
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, Hole("a1"), Hole("b1")));
        driver.Send(id => new Undo(id));
        Assert.Empty(Pins(driver));
        Assert.Equal(UndoKeys.PlaceProbe, Assert.IsType<Undone>(Assert.Single(driver.Events())).Step.Key);
        driver.Send(id => new Redo(id));
        driver.Slice();
        driver.Events();

        driver.Send(id => new RemovePart(id, Board));
        Assert.Equal(RejectionKeys.PartNotFree, Refusal(driver));
        driver.Send(id => new RemovePart(id, OscilloscopeId));
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, Hole("a1"), null));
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
        var driver = WithOscilloscope(data, oscilloscope: OscilloscopeId, board: Board2);
        driver.Send(id => new PlaceProbe(id, OscilloscopeId, 0, Hole("a1", Board2), Hole("b1", Board2)));
        driver.Slice();
        driver.Loop.Quit();

        var build = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(build.TryGetPart(OscilloscopeId, out var oscilloscope));
        Assert.Equal([new PlantedPin(1, Board2, "a1"), new PlantedPin(2, Board2, "b1")], oscilloscope.PlantedPins);
    }
}
