using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>Moving a part placed: grabbed by its body, previewed where it would land, then one <see cref="MovePart"/>.</summary>
public sealed class MoveTests
{
    private const int BoardId = 1;

    /// <summary>From the hole of pin 1 to the middle of the 14-pin DIP's body.</summary>
    private static readonly PaintPoint ChipMiddle = new(300, -150);

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), TestParts.Career());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    public MoveTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
        _workbench.DropPart(TestParts.Chip.Id, Hole("f10") + ChipMiddle);
        Frame();
        Assert.Empty(_refusals);
    }

    private LaidPart Chip => _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Chip.Id);

    private LaidPart Board => _workbench.Layout.Parts.Single(part => part.Part.Part.Id == BoardId);

    [Fact]
    public void Dragging_a_part_previews_it_where_it_would_land_and_letting_go_sends_one_move()
    {
        var sent = _channels.Sent.Count;
        var from = Chip.Bounds.Centre;
        var to = from + (Hole("f20") - Hole("f10")) + new PaintPoint(15, -10);

        Assert.True(_workbench.GrabPart(from));
        Assert.Null(_workbench.Preview);
        _workbench.MoveGrabbedTo(to);

        var preview = Assert.IsType<PlacementPreview>(_workbench.Preview);
        Assert.Equal(TestParts.Chip, preview.Data);
        Assert.Equal(Hole("f20"), preview.Pins[0]);
        Assert.False(preview.IsBlocked);
        Assert.Equal(sent, _channels.Sent.Count);

        _workbench.DropGrabbed(to);
        Frame();

        var move = Assert.IsType<MovePart>(Assert.Single(_channels.Sent.Skip(sent)));
        Assert.Equal(Chip.Part.Part.Id, move.PlacedId);
        Assert.Equal(new PlantedPin(1, BoardId, "f20"), move.PlantedPins![0]);
        Assert.Null(_workbench.Preview);
        Assert.Equal(Hole("f20"), Chip.Pins[0]);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void Escape_a_right_click_and_letting_go_where_it_was_send_nothing()
    {
        var sent = _channels.Sent.Count;
        var from = Chip.Bounds.Centre;
        var away = from + new PaintPoint(1000, 0);

        _workbench.GrabPart(from);
        _workbench.MoveGrabbedTo(away);
        _workbench.Cancel();
        Assert.Null(_workbench.Preview);
        Assert.False(_workbench.IsMoving);
        _workbench.DropGrabbed(away);

        _workbench.GrabPart(from);
        _workbench.MoveGrabbedTo(away);
        _workbench.CancelMove();
        _workbench.DropGrabbed(away);

        _workbench.GrabPart(from);
        _workbench.MoveGrabbedTo(away);
        _workbench.MoveGrabbedTo(from + new PaintPoint(10, 10));
        _workbench.DropGrabbed(from + new PaintPoint(10, 10));

        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void A_breadboard_is_grabbed_by_its_edge_and_a_hole_still_draws_a_wire()
    {
        var edge = new PaintPoint(Board.Bounds.X + 30, Board.Bounds.Y + 30);
        Assert.Null(_workbench.Layout.ConnectionAt(edge));

        Assert.False(_workbench.GrabPart(Hole("a1")));
        Assert.True(_workbench.GrabPart(edge));
    }

    [Fact]
    public void A_breadboard_moved_is_previewed_with_what_it_carries_and_moves_once_let_go()
    {
        var edge = new PaintPoint(Board.Bounds.X + 30, Board.Bounds.Y + 30);
        var chipPin = Chip.Pins[0];

        _workbench.GrabPart(edge);
        _workbench.MoveGrabbedTo(edge + new PaintPoint(0, 2000));

        var preview = Assert.IsType<PlacementPreview>(_workbench.Preview);
        Assert.Equal(Breadboard.Data, preview.Data);
        var carried = Assert.Single(preview.CarriedParts);
        Assert.Equal(TestParts.Chip, carried.Data);
        Assert.Equal(chipPin + new PaintPoint(0, 2000), carried.Pins[0]);

        _workbench.DropGrabbed(edge + new PaintPoint(0, 2000));
        Frame();

        Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Empty(_refusals);
        Assert.Equal(chipPin + new PaintPoint(0, 2000), Chip.Pins[0]);
    }

    [Fact]
    public void A_part_with_two_leads_dragged_away_from_holes_is_previewed_red_and_does_not_move()
    {
        _workbench.Inventory.TakeCommand.Execute(_workbench.Inventory.Items.Single(item => item.PartId == TestParts.Resistor.Id));
        _workbench.PlaceInHand(Hole("a30"));
        _workbench.PlaceInHand(Hole("a34"));
        Frame();
        var resistor = _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Resistor.Id);
        var sent = _channels.Sent.Count;
        // Between four holes, out of their reach.
        var middle = new PaintPoint((resistor.Pins[0].X + resistor.Pins[1].X) / 2 + 50, resistor.Pins[0].Y + 50);
        Assert.Null(_workbench.Layout.ConnectionAt(middle));

        Assert.True(_workbench.GrabPart(middle));
        _workbench.MoveGrabbedTo(middle + new PaintPoint(0, -5000));
        Assert.True(_workbench.Preview?.IsBlocked);
        _workbench.DropGrabbed(middle + new PaintPoint(0, -5000));

        Assert.Equal(sent, _channels.Sent.Count);

        _workbench.GrabPart(middle);
        _workbench.MoveGrabbedTo(middle + (Hole("b30") - Hole("a30")));
        Assert.False(_workbench.Preview?.IsBlocked);
        _workbench.DropGrabbed(middle + (Hole("b30") - Hole("a30")));
        Frame();

        var move = Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Equal([new PlantedPin(1, BoardId, "b30"), new PlantedPin(2, BoardId, "b34")], move.PlantedPins);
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
