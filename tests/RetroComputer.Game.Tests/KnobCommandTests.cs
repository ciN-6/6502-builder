using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>A knob: it starts where its part says, takes any of its positions, and no undo or redo of another change moves it.</summary>
public sealed class KnobCommandTests
{
    private const int Trimmer = 5, Other = 6;

    private static LoopDriver WithTrimmer()
    {
        var driver = new LoopDriver(TestParts.Career());
        driver.Send(id => new PlacePart(id, Trimmer, TestParts.Trimmer.Id, null, default));
        driver.Slice();
        return driver;
    }

    private static int[] Values(Snapshot snapshot, int id) => [.. snapshot.Topology.Parts.Single(part => part.Part.Id == id).ControlValues];

    [Fact]
    public void A_part_is_placed_with_its_knob_where_the_part_says_it_starts()
    {
        var driver = WithTrimmer();

        Assert.Equal([40, 0], Values(driver.Slice(), Trimmer));
        Assert.Equal(40, driver.Career.MainWorkbench.Build.ControlValue(Trimmer, "angle"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(77)]
    [InlineData(100)]
    public void A_knob_takes_every_position_between_its_stops(int angle)
    {
        var driver = WithTrimmer();

        driver.Send(id => new SetControl(id, Trimmer, "angle", angle));

        Assert.Equal([angle, 0], Values(driver.Slice(), Trimmer));
        Assert.Empty(driver.Events().OfType<Rejected>());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void A_knob_turned_past_its_stops_is_refused_and_stays_where_it_was(int angle)
    {
        var driver = WithTrimmer();

        var sent = driver.Send(id => new SetControl(id, Trimmer, "angle", angle));
        var snapshot = driver.Slice();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events().OfType<Rejected>()));
        Assert.Equal((sent, RejectionKeys.NoSuchControlValue), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal([40, 0], Values(snapshot, Trimmer));
    }

    [Fact]
    public void Turning_a_knob_is_no_undo_step_and_the_undo_of_another_change_leaves_it_alone()
    {
        var driver = WithTrimmer();
        driver.Send(id => new SetControl(id, Trimmer, "angle", 90));
        driver.Send(id => new PlacePart(id, Other, TestParts.Trimmer.Id, null, new WorkbenchPoint(500, 0)));
        driver.Send(id => new SetControl(id, Other, "angle", 10));
        driver.Slice();
        Assert.Equal(UndoKeys.PlacePart, driver.Slice().Undo.NextUndo!.Key);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.Equal([90, 0], Values(undone, Trimmer));
        Assert.DoesNotContain(undone.Topology.Parts, part => part.Part.Id == Other);

        driver.Send(id => new Redo(id));
        var redone = driver.Slice();
        Assert.Equal([90, 0], Values(redone, Trimmer));
        Assert.Equal(UndoKeys.PlacePart, redone.Undo.NextUndo!.Key);
        Assert.Empty(driver.Events().OfType<Rejected>());
    }

    [Fact]
    public void A_removed_knob_part_comes_back_with_the_knob_where_it_was_turned()
    {
        var driver = WithTrimmer();
        driver.Send(id => new SetControl(id, Trimmer, "angle", 3));
        driver.Send(id => new RemovePart(id, Trimmer));
        driver.Slice();

        driver.Send(id => new Undo(id));

        Assert.Equal([3, 0], Values(driver.Slice(), Trimmer));
    }
}
