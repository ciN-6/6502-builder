using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// What the player sees of a damaged chip: a crack across its body that grows at each step, drawn with no code from the part,
/// with no text and no tooltip; the burn mark replaces it once the chip burnt out.
/// </summary>
public sealed class ChipCrackTests
{
    private const int Board = 1, Chip = 2;

    private static readonly PartData Dip = new(
        "test.dip", "test.part.dip", [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(1));

    private static (RecordingPainter Painter, PaintRectangle Body) Draw(int step, bool burnt = false)
    {
        var registry = new PartRegistry();
        registry.Register(Breadboard.Data);
        registry.Register(Dip);
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Breadboard.Data.Id);
        career.Inventory.Add(Dip.Id);
        var loop = new LogicLoop(registry, career);
        loop.Send(new PlacePart(1, Board, Breadboard.Data.Id, null, new WorkbenchPoint(0, 0)));
        loop.Send(new PlacePart(2, Chip, Dip.Id, null, new WorkbenchPoint(0, 1000), [new PlantedPin(1, Board, "f10"), new PlantedPin(2, Board, "e10")]));
        loop.RequestSnapshot();
        loop.RunSlice();
        loop.DamageChip(Chip, step);
        if (burnt)
            loop.BurnWhole(Chip);
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        var layout = WorkbenchLayout.Of(snapshot.Topology);
        var painter = new RecordingPainter();
        new BuildPainter(new ViewLog()).Draw(painter, layout);
        return (painter, layout.Part(Chip)!.Bounds);
    }

    /// <summary>The strokes of the crack: lines inside the chip's body, whatever else is drawn.</summary>
    private static List<LineCall> CrackOf(RecordingPainter painter, PaintRectangle body) =>
        [.. painter.Calls.OfType<LineCall>().Where(line => body.Inflate(1).Contains(line.From) && body.Inflate(1).Contains(line.To)
            && line.Stroke.Colour == ChipCrackPainter.Colour)];

    private static double Length(List<LineCall> lines) =>
        lines.Sum(line => Math.Sqrt(Math.Pow(line.To.X - line.From.X, 2) + Math.Pow(line.To.Y - line.From.Y, 2)));

    [Fact]
    public void A_healthy_chip_has_no_crack()
    {
        var (painter, body) = Draw(step: 0);

        Assert.Empty(CrackOf(painter, body));
    }

    [Fact]
    public void The_crack_grows_at_each_step_and_stays_over_the_chip_body()
    {
        var first = Draw(1);
        var second = Draw(2);
        var third = Draw(3);

        var lengths = new[] { Length(CrackOf(first.Painter, first.Body)), Length(CrackOf(second.Painter, second.Body)), Length(CrackOf(third.Painter, third.Body)) };
        Assert.True(lengths[0] > 0);
        Assert.True(lengths[1] > lengths[0] * 1.3, $"{string.Join(", ", lengths)}");
        Assert.True(lengths[2] > lengths[1] * 1.3, $"{string.Join(", ", lengths)}");
        Assert.True(CrackOf(third.Painter, third.Body).Count > CrackOf(first.Painter, first.Body).Count);
    }

    [Fact]
    public void The_crack_says_nothing_in_words()
    {
        var (painter, body) = Draw(3);
        var (healthy, _) = Draw(0);

        // The same text calls with the crack as without it.
        Assert.Equal(healthy.Calls.OfType<TextCall>().Count(), painter.Calls.OfType<TextCall>().Count());
        Assert.NotEmpty(CrackOf(painter, body));
    }

    [Fact]
    public void The_burn_mark_replaces_the_crack_once_the_chip_burnt_out()
    {
        var (painter, body) = Draw(3, burnt: true);

        Assert.Empty(CrackOf(painter, body));
        Assert.Single(painter.Calls.OfType<EllipseCall>(), call => call.Fill is { A: 0x55 });
    }
}
