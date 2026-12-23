using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>A part's holes are read at the grade it is placed at, and a hole group a grade holds at a level is held while the workbench is on.</summary>
public sealed class HeldRailTests
{
    private static NetValue ValueAt(Snapshot snapshot, int placedId, string hole)
    {
        var net = snapshot.Topology.NetOf(CircuitPoint.AtHole(placedId, hole));
        return net < 0 || net >= snapshot.NetValues.Length ? NetValue.Z : snapshot.NetValues[net];
    }

    [Fact]
    public void A_rail_is_held_while_the_workbench_is_on_and_by_no_level_when_it_is_off()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 1, TestParts.PoweredBoard.Id, "powered", new WorkbenchPoint(0, 0)));
        driver.Send(id => new SetPower(id, On: true));
        var on = driver.Slice();
        driver.Send(id => new SetPower(id, On: false));
        var off = driver.Slice();

        Assert.Equal(NetValue.Strong1, ValueAt(on, 1, "p2"));
        Assert.Equal(NetValue.Strong0, ValueAt(on, 1, "n1"));
        Assert.Equal(NetValue.Z, ValueAt(on, 1, "a1"));
        Assert.Equal(NetValue.Z, ValueAt(off, 1, "p1"));
        Assert.Equal(NetValue.Z, ValueAt(off, 1, "n1"));
    }

    [Fact]
    public void A_hole_only_the_grade_has_exists_at_that_grade_and_not_at_the_other()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 1, TestParts.PoweredBoard.Id, "powered", new WorkbenchPoint(0, 0)));
        driver.Send(id => new PlacePart(id, 2, TestParts.PoweredBoard.Id, "standard", new WorkbenchPoint(1000, 0)));
        driver.Send(id => new PlacePart(id, 3, TestParts.High.Id, null, default, [new(1, 1, "p1"), new(2, 1, "n1")]));
        driver.Send(id => new PlacePart(id, 4, TestParts.High.Id, null, default, [new(1, 2, "p1"), new(2, 2, "a1")]));
        driver.Slice();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events()));

        Assert.Equal(RejectionKeys.NoSuchHole, rejected.MessageKey);
        Assert.Equal("p1", rejected.Argument("hole")?.Text);
    }

    [Fact]
    public void A_plus_rail_wired_to_a_minus_rail_is_a_short_circuit_naming_the_hole()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 1, TestParts.PoweredBoard.Id, "powered", new WorkbenchPoint(0, 0)));
        driver.Send(id => new AddWire(id, 5, TestParts.Wire.Id, null, CircuitPoint.AtHole(1, "p1"), CircuitPoint.AtHole(1, "n2")));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        driver.Slice();

        var shortCircuit = Assert.Single(driver.Events().OfType<ShortCircuit>());

        Assert.Equal(1, shortCircuit.PlacedId);
        Assert.Equal(0, shortCircuit.Pin);
        Assert.Equal("p1", shortCircuit.Hole);
    }

    [Fact]
    public void The_fingerprint_follows_the_grade_only_when_the_grade_replaces_the_holes()
    {
        var standard = ShapeFingerprint.Of(TestParts.PoweredBoard, "standard");

        Assert.Equal(ShapeFingerprint.Of(TestParts.PoweredBoard), standard);
        Assert.NotEqual(standard, ShapeFingerprint.Of(TestParts.PoweredBoard, "powered"));
        Assert.Equal(ShapeFingerprint.Of(TestParts.Board), ShapeFingerprint.Of(TestParts.Board, "standard"));
    }

    [Fact]
    public void A_part_that_names_no_grade_is_placed_at_its_grade_called_standard_when_it_declares_one()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 1, TestParts.PoweredBoard.Id, null, new WorkbenchPoint(0, 0)));
        var snapshot = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal("standard", Assert.Single(snapshot.Topology.Parts).Part.Grade);
    }

    [Fact]
    public void A_part_with_other_grades_and_none_called_standard_still_needs_a_grade()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 1, TestParts.Knob.Id, null, new WorkbenchPoint(0, 0)));
        driver.Slice();

        Assert.Equal(RejectionKeys.GradeNeeded, Assert.IsType<Rejected>(Assert.Single(driver.Events())).MessageKey);
    }
}
