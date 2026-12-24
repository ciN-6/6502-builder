using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// What the player sees of a chip that heats (<see cref="Snapshot.Heats"/>): it reddens as its Heat rises, no more once it cools,
/// burns out or is switched off, with no text and no tooltip, and with no code from the part. The Heat is read from a real loop
/// stepped by simulated time.
/// </summary>
public sealed class ChipRednessTests
{
    private const int Board = 1, Hot = 2, Opponent = 3, Bystander = 4;

    private sealed class Hold(NetValue level) : IChip
    {
        public void OnPowerOn(IChipContext context) => context.Drive(1, level);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private static readonly PartData Dip = new(
        "test.dip", "test.part.dip", [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(1));

    /// <summary>Two chips driving one strip against each other, and a third alone; the loop is powered on.</summary>
    private static LogicLoop Shorted()
    {
        var registry = new PartRegistry();
        registry.Register(Breadboard.Data);
        var chips = new Queue<IChip>([new Hold(NetValue.Strong1), new Hold(NetValue.Strong0), new Hold(NetValue.Z)]);
        registry.Register(Dip, chips.Dequeue);
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Breadboard.Data.Id);
        career.Inventory.Add(Dip.Id, 3);
        var loop = new LogicLoop(registry, career);
        loop.Send(new PlacePart(1, Board, Breadboard.Data.Id, null, new WorkbenchPoint(0, 0)));
        loop.Send(new PlacePart(2, Hot, Dip.Id, null, new WorkbenchPoint(0, 1000), [new PlantedPin(1, Board, "f10"), new PlantedPin(2, Board, "e10")]));
        loop.Send(new PlacePart(3, Opponent, Dip.Id, null, new WorkbenchPoint(0, 2000), [new PlantedPin(1, Board, "g10"), new PlantedPin(2, Board, "d10")]));
        loop.Send(new PlacePart(4, Bystander, Dip.Id, null, new WorkbenchPoint(0, 3000), [new PlantedPin(1, Board, "f30"), new PlantedPin(2, Board, "e30")]));
        loop.Send(new SetPower(5, On: true));
        return loop;
    }

    private static Snapshot Take(LogicLoop loop)
    {
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return snapshot;
    }

    /// <summary>Runs slices until the Heat of <see cref="Hot"/> is at least <paramref name="heat"/>.</summary>
    private static Snapshot Until(LogicLoop loop, float heat)
    {
        while (true)
        {
            var snapshot = Take(loop);
            Assert.True(snapshot.SimulatedTime < 60_000_000_000, "The chip never heated.");
            var at = Array.FindIndex(snapshot.Topology.Parts.ToArray(), part => part.Part.Id == Hot);
            if (snapshot.Heats[at] >= heat)
                return snapshot;
        }
    }

    private static List<RectangleCall> Reds(Snapshot snapshot, double seconds = 1)
    {
        var layout = WorkbenchLayout.Of(snapshot.Topology);
        var visuals = new VisualsPainter(new ViewLog());
        visuals.Take(snapshot, layout);
        var painter = new RecordingPainter();
        visuals.Draw(painter, seconds);
        return [.. painter.Calls.OfType<RectangleCall>().Where(call => call.Fill is { R: > 0xC0, G: < 0x60, B: < 0x60 })];
    }

    [Fact]
    public void A_chip_in_conflict_reddens_over_its_body_more_as_its_heat_rises_and_a_chip_alone_does_not()
    {
        var loop = Shorted();
        // A snapshot is read before the next is taken: the loop reuses it.
        var before = Reds(Until(loop, 0.2f));
        var late = Until(loop, 0.7f);
        var layout = WorkbenchLayout.Of(late.Topology);
        var after = Reds(late);

        // The two chips in conflict, over their bodies; the one alone, nothing.
        Assert.Equal(2, before.Count);
        Assert.Equal(2, after.Count);
        Assert.Contains(after, call => call.Rectangle == layout.Part(Hot)!.Bounds);
        Assert.Contains(after, call => call.Rectangle == layout.Part(Opponent)!.Bounds);
        Assert.DoesNotContain(after, call => call.Rectangle == layout.Part(Bystander)!.Bounds);
        Assert.True(after[0].Fill!.Value.A > before[0].Fill!.Value.A);
    }

    [Fact]
    public void Redness_follows_the_heat_with_no_text_and_nothing_else_drawn()
    {
        var loop = Shorted();
        var snapshot = Until(loop, 0.5f);
        var layout = WorkbenchLayout.Of(snapshot.Topology);
        var visuals = new VisualsPainter(new ViewLog());
        visuals.Take(snapshot, layout);
        var painter = new RecordingPainter();

        visuals.Draw(painter, 1);

        Assert.All(painter.Calls, call => Assert.IsType<RectangleCall>(call));
        Assert.False(visuals.IsAnimated);
    }

    [Fact]
    public void Switching_the_power_off_takes_the_redness_away()
    {
        var loop = Shorted();
        Assert.NotEmpty(Reds(Until(loop, 0.3f)));

        loop.Send(new SetPower(6, On: false));

        Assert.Empty(Reds(Take(loop)));
    }

    [Fact]
    public void A_chip_that_burnt_out_is_no_longer_red()
    {
        var loop = Shorted();
        Snapshot snapshot;
        do snapshot = Take(loop);
        while (!snapshot.Topology.Parts.Any(part => part.IsWholeBurnt) && snapshot.SimulatedTime < 60_000_000_000);

        Assert.Contains(snapshot.Topology.Parts, part => part.IsWholeBurnt);
        var layout = WorkbenchLayout.Of(snapshot.Topology);
        var burnt = snapshot.Topology.Parts.Single(part => part.IsWholeBurnt).Part.Id;
        Assert.DoesNotContain(Reds(snapshot), call => call.Rectangle == layout.Part(burnt)!.Bounds);
    }

    [Fact]
    public void A_chip_that_burnt_out_keeps_the_mark_of_a_burnt_part_and_a_chip_that_did_not_has_none()
    {
        var loop = Shorted();
        Snapshot snapshot;
        do snapshot = Take(loop);
        while (!snapshot.Topology.Parts.Any(part => part.IsWholeBurnt) && snapshot.SimulatedTime < 60_000_000_000);
        var painter = new RecordingPainter();

        new BuildPainter(new ViewLog()).Draw(painter, WorkbenchLayout.Of(snapshot.Topology));

        // The scorch stain: one burnt chip, one mark.
        Assert.Single(painter.Calls.OfType<EllipseCall>(), call => call.Fill is { A: 0x55 });
    }
}
