using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>The 1 MHz crystal oscillator on the workbench: a DIP-14 of which only the four corner legs exist.</summary>
public sealed class OscillatorCanTests
{
    private const int BoardId = 1;
    private static readonly int[] Legs = [1, 7, 8, 14];

    private readonly LoopChannels _channels = new(Registry(), Career());
    private readonly WorkbenchViewModel _workbench;

    public OscillatorCanTests()
    {
        _workbench = new WorkbenchViewModel(_channels, Registry(), new Localizer(), _ => { });
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
        var body = PackageGeometry.Body(CrystalOscillator.Data, PackageGeometry.PinOffsets(CrystalOscillator.Data));
        _workbench.DropPart(CrystalOscillator.Data.Id, Hole("f10") + body.Centre);
        Frame();
    }

    private LaidPart Can => _workbench.Layout.Parts.Single(part => part.Part.Data.Id == CrystalOscillator.Data.Id);

    [Fact]
    public void It_is_planted_across_the_groove_with_its_four_legs_and_leaves_the_holes_between_them_free()
    {
        Assert.Equal(
            [(1, "f10"), (7, "f16"), (8, "e16"), (14, "e10")],
            Can.Part.Part.PlantedPins.Select(pin => (pin.Pin, pin.Hole)).Order());
        Assert.False(_workbench.Layout.IsTaken(BoardId, "f11"));
        Assert.False(_workbench.Layout.IsTaken(BoardId, "e13"));
    }

    [Fact]
    public void Where_a_leg_is_missing_no_pin_is_named_and_no_wire_plugs_in()
    {
        // Where pin 3 of a whole DIP-14 would be.
        var missing = Can.Pins[2];

        Assert.Equal("8 · OUT", _workbench.Layout.PinTagAt(Can.Pins[7])!.Text);
        Assert.Null(_workbench.Layout.PinTagAt(missing));
        Assert.Equal(Hole("f12"), _workbench.Layout.ConnectionAt(missing)!.Value.At);
        Assert.All(Enumerable.Range(1, 14), pin => Assert.Equal(Legs.Contains(pin), Can.Part.Data.HasLeg(pin)));
    }

    [Fact]
    public void It_draws_as_a_metal_can_on_four_legs_with_its_marking_and_the_names_of_its_four_pins()
    {
        var pins = PackageGeometry.PinOffsets(CrystalOscillator.Data);
        var painter = new RecordingPainter(pins);

        PackagePainter.Draw(painter, CrystalOscillator.Data, marked: false);
        var legs = painter.Calls.OfType<RectangleCall>().Where(call => call.Fill == PackagePainter.Metal).Select(call => call.Rectangle.Centre.X);
        Assert.Equal([pins[0].X, pins[6].X, pins[7].X, pins[13].X], legs);

        CrystalOscillator.Data.Drawing!.Draw(painter);
        Assert.Contains(painter.Calls.OfType<TextCall>(), call => call.Text.Text == CrystalOscillatorDrawing.Marking);

        var labels = new RecordingPainter();
        PinLabels.Draw(labels, CrystalOscillator.Data, default, pins, Orientation.None, zoom: 10);
        Assert.Equal(["NC", "GND", "OUT", "VCC"], labels.Calls.OfType<TextCall>().Select(call => call.Text.Text));
    }

    [Fact]
    public void Its_datasheet_lists_its_four_pins_only()
    {
        var localizer = new Localizer();
        var generated = DatasheetGenerated.Of(CrystalOscillator.Data, ExplanationFixture.Context(localizer));

        Assert.Equal([1, 7, 8, 14], generated.Pins.Select(pin => pin.Number));
    }

    private void Frame()
    {
        _workbench.RequestSnapshot();
        _workbench.TryTakeSnapshot(out _);
        _workbench.TakeEvents();
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private static PartRegistry Registry()
    {
        var registry = TestParts.Registry();
        registry.Register(CrystalOscillator.Data, () => new CrystalOscillator());
        return registry;
    }

    private static Career Career()
    {
        var career = TestParts.Career();
        career.Inventory.Add(CrystalOscillator.Data.Id);
        return career;
    }
}
