using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>The hand and the placement preview, against a real logic loop run by hand.</summary>
public sealed class HandTests
{
    private const int BoardId = 1;

    /// <summary>From the hole of pin 1 to the middle of the 14-pin DIP's body.</summary>
    private static readonly PaintPoint ChipMiddle = new(300, -150);

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithAShortResistor());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    public HandTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
    }

    private static Career CareerWithAShortResistor()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.ShortResistor.Id);
        return career;
    }

    private InventoryItemViewModel? InHand => _workbench.Inventory.InHand;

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

    private static PlantedPin On(int pin, string hole) => new(pin, BoardId, hole);

    private void Take(string partId) =>
        _workbench.Inventory.TakeCommand.Execute(_workbench.Inventory.Items.Single(item => item.PartId == partId));

    [Fact]
    public void The_part_in_hand_is_previewed_only_while_the_pointer_is_over_the_workbench()
    {
        Take(TestParts.Chip.Id);
        Assert.Null(_workbench.Preview);

        _workbench.PointHandAt(new PaintPoint(1000, 5000));
        Assert.Equal(TestParts.Chip, _workbench.Preview?.Data);

        _workbench.PointHandAt(null);
        Assert.Null(_workbench.Preview);
        Assert.Equal(TestParts.Chip.Id, InHand?.PartId);
    }

    [Fact]
    public void Near_holes_the_preview_snaps_to_where_the_part_would_be_planted()
    {
        Take(TestParts.Chip.Id);

        _workbench.PointHandAt(Hole("f10") + ChipMiddle + new PaintPoint(20, 30));

        var preview = _workbench.Preview!;
        Assert.Equal(Hole("f10"), preview.Origin);
        Assert.Equal(Hole("e10"), preview.Pins[13]);
        Assert.Equal(14, preview.Holes.Count);
        Assert.False(preview.IsBlocked);
    }

    [Fact]
    public void Away_from_holes_the_preview_follows_the_grid_and_marks_no_hole()
    {
        Take(TestParts.Chip.Id);

        _workbench.PointHandAt(new PaintPoint(1320, 4870));

        Assert.Equal(new PaintPoint(1000, 5000), _workbench.Preview!.Origin);
        Assert.Empty(_workbench.Preview.Holes);
        Assert.False(_workbench.Preview.IsBlocked);
    }

    [Fact]
    public void Placing_the_part_in_hand_sends_it_where_the_preview_shows_it_and_empties_the_hand()
    {
        Take(TestParts.Chip.Id);

        _workbench.PlaceInHand(Hole("f10") + ChipMiddle);

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(On(1, "f10"), place.PlantedPins![0]);
        Assert.Null(InHand);
        Assert.Null(_workbench.Preview);
        Frame();
        Assert.Empty(_refusals);
    }

    [Fact]
    public void Placing_another_keeps_a_copy_in_hand_until_none_is_left()
    {
        Take(TestParts.Chip.Id);

        foreach (var hole in (string[])["f1", "f10"])
        {
            _workbench.PlaceInHand(Hole(hole) + ChipMiddle, another: true);
            Frame();
            Assert.Equal(TestParts.Chip.Id, InHand?.PartId);
        }
        _workbench.PlaceInHand(Hole("f20") + ChipMiddle, another: true);
        Frame();

        Assert.Null(InHand);
        Assert.Null(_workbench.Preview);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void Over_a_taken_hole_the_preview_is_blocked_and_a_refusal_leaves_the_part_in_hand()
    {
        _workbench.ConnectHoles(Hole("f12"), Hole("a40"));
        Frame();
        Take(TestParts.Chip.Id);
        var at = Hole("f10") + ChipMiddle;

        _workbench.PointHandAt(at);

        Assert.True(_workbench.Preview!.IsBlocked);
        Assert.Equal([Hole("f12")], _workbench.Preview.TakenHoles);
        Assert.Equal(Hole("f10"), _workbench.Preview.Origin);

        _workbench.PlaceInHand(at);
        Frame();

        Assert.Equal("Hole f12 is already taken.", _localizer.Format(Assert.Single(_refusals)));
        Assert.Equal(TestParts.Chip.Id, InHand?.PartId);
        Assert.NotNull(_workbench.Preview);
    }

    [Fact]
    public void The_preview_follows_a_change_of_the_build_under_it()
    {
        Take(TestParts.Chip.Id);
        _workbench.PointHandAt(Hole("f10") + ChipMiddle);

        _workbench.ConnectHoles(Hole("f12"), Hole("a40"));
        Frame();

        Assert.True(_workbench.Preview!.IsBlocked);
    }

    [Fact]
    public void A_part_with_two_leads_takes_a_click_for_each_first_lead_first()
    {
        Take(TestParts.Resistor.Id);

        _workbench.PlaceInHand(Hole("c30") + new PaintPoint(10, 10));
        Assert.Single(_channels.Sent);
        _workbench.PointHandAt(Hole("c34") + new PaintPoint(-10, 10));
        Assert.Equal([Hole("c30"), Hole("c34")], _workbench.Preview!.Pins);
        _workbench.PlaceInHand(Hole("c34"));

        var place = Assert.IsType<PlacePart>(_channels.Sent[^1]);
        Assert.Equal(new WorkbenchPoint(2900, 500), place.Position);
        Assert.Equal([On(1, "c30"), On(2, "c34")], place.PlantedPins);
        Assert.Null(InHand);
    }

    [Fact]
    public void A_wire_takes_a_click_for_each_end()
    {
        Take(TestParts.Wire.Id);

        _workbench.PlaceInHand(Hole("a5"));
        _workbench.PlaceInHand(Hole("tp3"));

        var wire = Assert.IsType<AddWire>(_channels.Sent[^1]);
        Assert.Equal(CircuitPoint.AtHole(BoardId, "a5"), wire.From);
        Assert.Equal(CircuitPoint.AtHole(BoardId, "tp3"), wire.To);
        Assert.Null(InHand);
    }

    [Fact]
    public void A_click_away_from_holes_with_a_two_lead_part_does_nothing()
    {
        Take(TestParts.Resistor.Id);

        _workbench.PlaceInHand(new PaintPoint(1000, 5000));

        Assert.False(_workbench.IsFirstEndPlanted);
        Assert.Equal(TestParts.Resistor.Id, InHand?.PartId);
        Assert.Single(_channels.Sent);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void A_first_lead_in_a_taken_hole_is_refused_with_the_same_message()
    {
        _workbench.ConnectHoles(Hole("c30"), Hole("a40"));
        Frame();
        Take(TestParts.Resistor.Id);

        _workbench.PlaceInHand(Hole("c30"));

        Assert.True(_workbench.Preview!.IsBlocked);
        Assert.False(_workbench.IsFirstEndPlanted);
        Assert.Equal("Hole c30 is already taken.", _localizer.Format(Assert.Single(_refusals)));
        Assert.Equal(TestParts.Resistor.Id, InHand?.PartId);
    }

    [Fact]
    public void Leads_further_apart_than_the_part_allows_are_blocked()
    {
        Take(TestParts.ShortResistor.Id);
        _workbench.PlaceInHand(Hole("c30"));

        _workbench.PointHandAt(Hole("c36"));
        Assert.False(_workbench.Preview!.IsBlocked);
        _workbench.PointHandAt(Hole("c37"));
        Assert.True(_workbench.Preview.IsBlocked);

        _workbench.PlaceInHand(Hole("c37"));
        Frame();
        Assert.Equal(RejectionKeys.LeadsTooFar, Assert.Single(_refusals).Key);
        Assert.True(_workbench.IsFirstEndPlanted);
    }

    [Fact]
    public void Emptying_the_hand_after_the_first_lead_places_nothing()
    {
        Take(TestParts.Resistor.Id);
        _workbench.PlaceInHand(Hole("c30"));

        _workbench.Cancel();

        Assert.Null(InHand);
        Assert.Null(_workbench.Preview);
        Assert.False(_workbench.IsFirstEndPlanted);
        Assert.Single(_channels.Sent);
    }

    [Fact]
    public void Taking_the_same_line_again_puts_the_part_back_and_another_line_swaps()
    {
        Take(TestParts.Chip.Id);
        Take(TestParts.Resistor.Id);
        Assert.Equal(TestParts.Resistor.Id, InHand?.PartId);
        Assert.True(InHand!.IsInHand);

        Take(TestParts.Resistor.Id);
        Assert.Null(InHand);
    }
}
