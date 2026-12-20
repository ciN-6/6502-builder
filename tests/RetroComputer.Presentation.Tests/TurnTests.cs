using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary><c>R</c>: the part in hand, the part being moved or the part selected turned, against a real logic loop run by hand.</summary>
public sealed class TurnTests
{
    private const int BoardId = 1;

    /// <summary>From the hole of pin 1 to the middle of the 14-pin DIP's body, unturned.</summary>
    private static readonly PaintPoint ChipMiddle = new(300, -150);

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithAClock());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    public TurnTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
    }

    private static Career CareerWithAClock()
    {
        var career = TestParts.Career();
        career.Inventory.Add(ClockModule.Data.Id);
        career.OwnGrade(ClockModule.Data.Id, ClockModule.Fast);
        return career;
    }

    private LaidPart PartOf(string partId) => _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == partId);

    [Fact]
    public void R_turns_the_part_in_hand_and_it_is_placed_turned_in_the_holes_its_preview_shows()
    {
        Take(TestParts.Chip.Id);
        var at = Hole("f10") + ChipMiddle;
        _workbench.PointHandAt(at);

        _workbench.Turn();
        Assert.Equal(Orientation.Quarter, _workbench.Preview?.Orientation);
        _workbench.Turn();
        _workbench.Turn(clockwise: false);
        _workbench.Turn();

        var preview = Assert.IsType<PlacementPreview>(_workbench.Preview);
        Assert.Equal(Orientation.Half, preview.Orientation);
        // Turned around the middle of its body, still under the pointer: pin 1 top right.
        Assert.Equal(Hole("e16"), preview.Pins[0]);
        Assert.Equal(Hole("f16"), preview.Pins[13]);

        _workbench.PlaceInHand(at);
        Frame();

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(Orientation.Half, place.Orientation);
        Assert.Equal(new PlantedPin(1, BoardId, "e16"), place.PlantedPins![0]);
        Assert.Equal(new PlantedPin(8, BoardId, "f10"), place.PlantedPins[7]);
        Assert.Empty(_refusals);
        Assert.Equal(Hole("e16"), PartOf(TestParts.Chip.Id).Pins[0]);
    }

    [Fact]
    public void Shift_keeps_the_orientation_for_the_next_copy_and_an_empty_hand_forgets_it()
    {
        Take(TestParts.Chip.Id);
        _workbench.Turn();
        _workbench.Turn();
        _workbench.PlaceInHand(Hole("f10") + ChipMiddle, another: true);
        Frame();

        Assert.Equal(Orientation.Half, _workbench.HandOrientation);

        _workbench.Cancel();
        Assert.Equal(Orientation.None, _workbench.HandOrientation);
    }

    [Fact]
    public void R_does_nothing_to_a_part_with_two_leads_in_hand()
    {
        Take(TestParts.Resistor.Id);

        _workbench.Turn();

        Assert.Equal(Orientation.None, _workbench.HandOrientation);
    }

    [Fact]
    public void A_part_turned_while_it_is_moved_sends_one_move_with_its_position_and_orientation()
    {
        PlaceChip("f10");
        var from = PartOf(TestParts.Chip.Id).Bounds.Centre;
        var sent = _channels.Sent.Count;

        _workbench.GrabPart(from);
        _workbench.MoveGrabbedTo(from + new PaintPoint(1000, 0));
        _workbench.Turn();
        _workbench.Turn();
        Assert.Equal(Orientation.Half, _workbench.Preview?.Orientation);
        _workbench.DropGrabbed(from + new PaintPoint(1000, 0));
        Frame();

        var move = Assert.IsType<MovePart>(Assert.Single(_channels.Sent.Skip(sent)));
        Assert.Equal(Orientation.Half, move.Orientation);
        Assert.Equal(new PlantedPin(1, BoardId, "e26"), move.PlantedPins![0]);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void A_dip_across_the_groove_goes_from_none_to_a_half_turn_in_one_R_in_the_same_holes()
    {
        PlaceChip("f10");
        var chip = PartOf(TestParts.Chip.Id);
        _workbench.Select(chip.Bounds.Centre);

        _workbench.Turn();
        Frame();

        var move = Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Equal(Orientation.Half, move.Orientation);
        Assert.Equal(
            chip.Part.Part.PlantedPins.Select(pin => pin.Hole).Order(),
            move.PlantedPins!.Select(pin => pin.Hole).Order());
        Assert.Equal(new PlantedPin(1, BoardId, "e16"), move.PlantedPins![0]);
        Assert.Empty(_refusals);
        Assert.Equal(Orientation.Half, PartOf(TestParts.Chip.Id).Orientation);
    }

    [Fact]
    public void A_part_with_two_leads_whose_quarter_turn_does_not_fit_swaps_its_leads()
    {
        Take(TestParts.Resistor.Id);
        _workbench.PlaceInHand(Hole("a30"));
        _workbench.PlaceInHand(Hole("a33"));
        Frame();
        var resistor = PartOf(TestParts.Resistor.Id);
        _workbench.Select(new PaintPoint(resistor.Pins[0].X + 150 + 50, resistor.Pins[0].Y + 50));
        Assert.Equal(resistor.Part.Part.Id, _workbench.Selected?.PlacedId);

        _workbench.Turn();
        Frame();

        var move = Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Equal([new PlantedPin(1, BoardId, "a33"), new PlantedPin(2, BoardId, "a30")], move.PlantedPins);
        Assert.Equal(Orientation.None, move.Orientation);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void A_part_that_fits_no_orientation_sends_nothing_and_says_so()
    {
        // Planted by hand where its package does not put its pins, along row j, its origin far below: no turn of it falls on holes.
        _channels.Send(new PlacePart(_workbench.LastCommandId + 1, 50, TestParts.Chip.Id, null, new WorkbenchPoint(0, 6000),
            [.. Enumerable.Range(1, 14).Select(pin => new PlantedPin(pin, BoardId, $"j{pin}"))]));
        Frame();
        Assert.Empty(_refusals);
        var chip = _workbench.Layout.Part(50)!;
        _workbench.Select(chip.Bounds.Centre);
        Assert.Equal(50, _workbench.Selected?.PlacedId);
        var sent = _channels.Sent.Count;

        _workbench.Turn();

        Assert.Equal(sent, _channels.Sent.Count);
        var message = Assert.Single(_refusals);
        Assert.Equal(WorkbenchViewModel.CannotTurnKey, message.Key);
    }

    [Theory]
    [InlineData(Orientation.None, 100, 0)]
    [InlineData(Orientation.Quarter, 0, 100)]
    [InlineData(Orientation.Half, -100, 0)]
    [InlineData(Orientation.ThreeQuarters, 0, -100)]
    public void Pins_lie_where_the_orientation_turns_them_and_a_control_stays_under_its_drawing(Orientation orientation, double x, double y)
    {
        _workbench.DropPart(ClockModule.Data.Id, new PaintPoint(3000, 6000), orientation);
        Frame();

        var clock = PartOf(ClockModule.Data.Id);
        Assert.Equal(orientation, clock.Orientation);
        Assert.Equal(clock.Origin + new PaintPoint(x, y), clock.Pins[1]);
        var knob = ClockModule.Data.Controls[0];
        var laid = _workbench.Layout.ControlAt(clock.Origin + orientation.Rotate(knob.Bounds!.Value.Centre));
        Assert.Equal(knob.Id, laid?.Control.Id);
        Assert.True(clock.Bounds.Contains(clock.Origin + orientation.Rotate(knob.Bounds!.Value.Centre)));
    }

    [Fact]
    public void Four_quarter_turns_bring_a_part_lying_loose_back_exactly()
    {
        _workbench.DropPart(ClockModule.Data.Id, new PaintPoint(3000, 6000));
        Frame();
        var before = PartOf(ClockModule.Data.Id).Part.Part;
        _workbench.Select(PartOf(ClockModule.Data.Id).Pins[0] + new PaintPoint(0, -150));
        Assert.Equal(before.Id, _workbench.Selected?.PlacedId);

        for (var turn = 0; turn < 4; turn++)
        {
            _workbench.Turn();
            Frame();
            Assert.Empty(_refusals);
        }

        var after = PartOf(ClockModule.Data.Id).Part.Part;
        Assert.Equal((before.Position, Orientation.None), (after.Position, after.Orientation));
        Assert.Equal(4, _channels.Sent.OfType<MovePart>().Count());
    }

    private void Take(string partId) =>
        _workbench.Inventory.TakeCommand.Execute(_workbench.Inventory.Items.Single(item => item.PartId == partId));

    private void PlaceChip(string pin1)
    {
        _workbench.DropPart(TestParts.Chip.Id, Hole(pin1) + ChipMiddle);
        Frame();
        Assert.Empty(_refusals);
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
}
