using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>What the workbench does with an undo asked during a gesture: it cancels the gesture like Escape and sends nothing.</summary>
public sealed class UndoGestureTests
{
    private static readonly PaintPoint ChipMiddle = new(300, -150);

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), TestParts.Career());
    private readonly WorkbenchViewModel _workbench;

    public UndoGestureTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _ => { });
        Frame();
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
        _workbench.DropPart(TestParts.Chip.Id, Hole("f10") + ChipMiddle);
        Frame();
    }

    private LaidPart Chip => _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == TestParts.Chip.Id);

    [Fact]
    public void Undo_while_a_part_is_dragged_puts_it_back_like_Escape_and_sends_nothing()
    {
        var sent = _channels.Sent.Count;
        var from = Chip.Bounds.Centre;
        Assert.True(_workbench.GrabPart(from));
        _workbench.MoveGrabbedTo(from + new PaintPoint(500, 0));
        Assert.NotNull(_workbench.Preview);

        _workbench.Undo();

        Assert.False(_workbench.IsMoving);
        Assert.Null(_workbench.Preview);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void Undo_while_a_bend_is_dragged_leaves_the_wire_as_it_was_and_sends_nothing()
    {
        _workbench.ConnectHoles(Hole("a5"), Hole("a15"));
        Frame();
        var wire = _workbench.Layout.Wires.Single();
        var onCurve = wire.Curve.Samples[wire.Curve.Samples.Count / 2].At;
        _workbench.Select(onCurve);
        var sent = _channels.Sent.Count;
        Assert.True(_workbench.GrabWire(onCurve));
        _workbench.DragBendTo(onCurve + new PaintPoint(0, 400));

        _workbench.Undo();

        Assert.False(_workbench.IsBending);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void Undo_with_a_wire_started_empties_the_hand_like_Escape_and_sends_nothing()
    {
        Take(TestParts.Resistor.Id);
        _workbench.PlaceInHand(Hole("a30"));
        Assert.True(_workbench.IsFirstEndPlanted);
        var sent = _channels.Sent.Count;

        _workbench.Undo();

        Assert.False(_workbench.IsFirstEndPlanted);
        Assert.Null(_workbench.Inventory.InHand);
        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void Undo_with_a_part_in_hand_and_no_drag_sends_Undo_and_the_hand_stays_full()
    {
        Take(TestParts.Chip.Id);
        var sent = _channels.Sent.Count;

        _workbench.Undo();

        Assert.IsType<Undo>(Assert.Single(_channels.Sent.Skip(sent)));
        Assert.Equal(TestParts.Chip.Id, _workbench.Inventory.InHand?.PartId);
    }

    [Fact]
    public void Undo_with_no_gesture_sends_Undo()
    {
        var sent = _channels.Sent.Count;

        _workbench.Undo();

        Assert.IsType<Undo>(Assert.Single(_channels.Sent.Skip(sent)));
    }

    private void Take(string partId) =>
        _workbench.Inventory.TakeCommand.Execute(_workbench.Inventory.Items.Single(item => item.PartId == partId));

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
