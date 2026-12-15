using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Arduino Mega on the workbench: an instrument lying off the breadboard, wired by its headers.</summary>
public sealed class InstrumentWorkbenchTests
{
    private const int BoardId = 1;
    private readonly LoopChannels _channels;
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    public InstrumentWorkbenchTests()
    {
        var career = TestParts.Career();
        career.Inventory.Add(ArduinoMega.Data.Id);
        _channels = new LoopChannels(TestParts.Registry(), career);
        var localizer = new Localizer();
        localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), localizer, _refusals.Add);
        Frame();
    }

    private void Frame()
    {
        _workbench.RequestSnapshot();
        _workbench.TryTakeSnapshot(out _);
        _workbench.TakeEvents();
    }

    private void PlaceBoard()
    {
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    [Fact]
    public void An_Arduino_dropped_over_a_breadboard_lies_loose_and_a_drag_from_a_hole_to_one_of_its_header_pins_wires_it()
    {
        PlaceBoard();
        var board = Assert.IsType<HeaderPackage>(ArduinoMega.Data.Package);

        // Dropped by the middle of its board, right over the holes.
        _workbench.DropPart(ArduinoMega.Data.Id, Hole("a20"));
        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Empty(place.PlantedPins ?? []);
        Frame();
        var arduino = _workbench.Layout.Part(place.PlacedId)!;
        Assert.Equal(arduino.Origin + board.PinOffset(22), arduino.Pins[22 - 1]);
        Assert.Equal(new PaintRectangle(arduino.Origin.X, arduino.Origin.Y, 4000, 2100), arduino.Bounds);

        // Moved off the board so that its header pins are not under a hole.
        _workbench.RemoveAt(arduino.Origin + new PaintPoint(1000, 1000));
        _workbench.DropPart(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        Frame();
        var placed = _workbench.Layout.Parts.Single(part => part.Part.Data.Id == ArduinoMega.Data.Id);
        _workbench.ConnectHoles(Hole("a25"), placed.Pins[22 - 1] + new PaintPoint(15, -10));

        var wire = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal((CircuitPoint.AtHole(BoardId, "a25"), CircuitPoint.AtPin(placed.Part.Part.Id, 22)), (wire.From, wire.To));
        Frame();
        Assert.Empty(_refusals);
        Assert.Single(_workbench.Layout.Wires);
    }

}
