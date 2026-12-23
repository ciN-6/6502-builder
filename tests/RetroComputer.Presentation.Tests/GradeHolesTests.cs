using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>What is drawn, laid out and previewed of a part follows the holes of the grade it is placed at.</summary>
public sealed class GradeHolesTests
{
    private static readonly GradeData Short = new("short", "test.grade.short", new Money(1));

    private static readonly GradeData Tall = new("tall", "test.grade.tall", new Money(2))
    {
        Holes = [new("a1", 0, 0), new("a2", 100, 0), new("b1", 0, 1000), new("b2", 100, 1000), new("c1", 0, 1100)],
        HoleGroups = [new(["a1", "a2"]), new(["b1", "b2"]) { Level = HoleLevel.FiveVolts }],
    };

    private static readonly PartData Board = new(
        "test.graded-board", "test.part.graded-board", [], new BoardPackage(), new Money(1),
        grades: [Short, Tall],
        holes: [new("a1", 0, 0), new("a2", 100, 0)],
        holeGroups: [new(["a1", "a2"])]);

    private static WorkbenchLayout Layout(string grade)
    {
        var registry = TestParts.Registry();
        registry.Register(Board);
        var career = TestParts.Career();
        career.Inventory.Add(Board.Id, grade, 1);
        var loop = new LogicLoop(registry, career);
        loop.Send(new PlacePart(1, 1, Board.Id, grade, new WorkbenchPoint(0, 0)));
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.False(loop.TryTakeEvent(out var refused), $"Refused: {refused}");
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return WorkbenchLayout.Of(snapshot.Topology);
    }

    [Fact]
    public void The_layout_lays_the_holes_and_groups_of_the_grade()
    {
        var tall = Layout("tall");
        var short_ = Layout("short");

        Assert.Equal(5, tall.Holes.Count);
        Assert.Equal(2, short_.Holes.Count);
        Assert.NotNull(tall.PointOf(CircuitPoint.AtHole(1, "c1")));
        Assert.Null(short_.PointOf(CircuitPoint.AtHole(1, "c1")));
        Assert.Equal(tall.Holes.Single(hole => hole.Name == "b1").Group, tall.Holes.Single(hole => hole.Name == "b2").Group);
        Assert.NotEqual(tall.Holes.Single(hole => hole.Name == "a1").Group, tall.Holes.Single(hole => hole.Name == "b1").Group);
        Assert.True(tall.Part(1)!.Bounds.Height > short_.Part(1)!.Bounds.Height + 900);
    }

    [Fact]
    public void The_board_is_drawn_with_the_holes_of_the_grade_of_the_painter()
    {
        var painter = new RecordingPainter(grade: Tall);

        PackagePainter.Draw(painter, Board);

        Assert.Equal(5, painter.Calls.OfType<RectangleCall>().Count(call => call.Fill == PackagePainter.HoleColour));

        var plain = new RecordingPainter(grade: Short);
        PackagePainter.Draw(plain, Board);

        Assert.Equal(2, plain.Calls.OfType<RectangleCall>().Count(call => call.Fill == PackagePainter.HoleColour));
    }

    [Fact]
    public void The_body_of_a_part_without_a_package_of_its_own_spans_the_holes_of_the_grade()
    {
        var short_ = PackageGeometry.Body(Board, [], "short");
        var tall = PackageGeometry.Body(Board, [], "tall");

        Assert.True(tall.Height > short_.Height + 900);
        Assert.Equal(PackageGeometry.Body(Board, []), short_);
    }
}
