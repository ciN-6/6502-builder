using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>Each copy keeps its grade: the Inventory shows a line per part and grade, and a copy is placed at its own.</summary>
public sealed class InventoryGradeTests
{
    private static readonly PartAtGrade Slow = new(ClockModule.Data.Id, ClockModule.Slow), Fast = new(ClockModule.Data.Id, ClockModule.Fast);

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), CareerWithClocks());
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;

    public InventoryGradeTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _workbench = new WorkbenchViewModel(_channels, TestParts.Registry(), _localizer, _refusals.Add);
        Frame();
    }

    private static Career CareerWithClocks()
    {
        var career = TestParts.Career();
        career.Inventory.Add(ClockModule.Data.Id, ClockModule.Slow);
        career.Inventory.Add(ClockModule.Data.Id, ClockModule.Fast, 2);
        return career;
    }

    [Fact]
    public void The_Inventory_shows_a_line_per_grade_of_a_part_named_after_its_grade()
    {
        var clocks = _workbench.Inventory.Items.Where(item => item.PartId == ClockModule.Data.Id).ToList();

        Assert.Equal([(Slow, 1), (Fast, 2)], clocks.Select(item => (item.Copies, item.Count)));
        Assert.Equal(
            [ClockModule.Data.Grade(ClockModule.Slow)!.NameKey, ClockModule.Data.Grade(ClockModule.Fast)!.NameKey],
            clocks.Select(item => item.Name.Message.Key));
    }

    [Fact]
    public void A_copy_taken_in_hand_is_placed_at_its_grade_and_only_its_line_counts_down()
    {
        _workbench.Inventory.TakeCommand.Execute(_workbench.Inventory.Items.Single(item => item.Copies == Fast));
        _workbench.PointHandAt(new PaintPoint(3000, 6000));
        Assert.Equal(ClockModule.Fast, _workbench.Preview?.Grade?.Id);

        _workbench.PlaceInHand(new PaintPoint(3000, 6000));
        Frame();

        Assert.Empty(_refusals);
        Assert.Equal(ClockModule.Fast, Assert.Single(_workbench.Layout.Parts, part => part.Part.Part.PartId == ClockModule.Data.Id).Part.Part.Grade);
        Assert.Equal(
            [(Slow, 1), (Fast, 1)],
            _workbench.Inventory.Items.Where(item => item.PartId == ClockModule.Data.Id).Select(item => (item.Copies, item.Count)));
    }

    private void Frame()
    {
        _workbench.RequestSnapshot();
        _workbench.TryTakeSnapshot(out _);
        _workbench.TakeEvents();
    }
}
