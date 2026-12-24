using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// What the player sees of a short circuit: a red flash on each pin in conflict, for as long as the game says, however brief the
/// conflict and whatever the frame rate, and nothing left once it is over.
/// </summary>
public sealed class ShortCircuitFlashTests
{
    private const int Board = 1, Driver = 2, Opponent = 3, Bystander = 4;

    /// <summary>Drives a strong 1 on pin 1 from 500 ns for <paramref name="length"/> ns.</summary>
    private sealed class Pulse(long length) : IChip
    {
        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            if (eventId == 0)
            {
                context.Drive(1, NetValue.Strong1);
                context.Schedule(length, 1);
            }
            else
                context.Drive(1, NetValue.Z);
        }
    }

    private sealed class Hold(NetValue level) : IChip
    {
        public void OnPowerOn(IChipContext context) => context.Drive(1, level);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private static readonly PartData TwoPins = new(
        "test.two-pins", "test.part.two-pins", [new(1, "A", PinKind.PushPull), new(2, "B", PinKind.PushPull)],
        new TwoLeadPackage(), new Money(1));

    /// <summary>
    /// A loop with the board and three parts, the first driven by <paramref name="first"/> on pin 1, the second by <paramref name="second"/>,
    /// both on one strip, the third never driving; switched on, and the snapshot of its second slice.
    /// </summary>
    private static (WorkbenchLayout Layout, Snapshot After) Build(IChip first, IChip second, bool powered = true)
    {
        var registry = new PartRegistry();
        registry.Register(Breadboard.Data);
        var chips = new Queue<IChip>([first, second, new Hold(NetValue.Z)]);
        registry.Register(TwoPins, chips.Dequeue);
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Breadboard.Data.Id);
        career.Inventory.Add(TwoPins.Id, 3);
        var loop = new LogicLoop(registry, career);
        loop.Send(new PlacePart(1, Board, Breadboard.Data.Id, null, new WorkbenchPoint(0, 0)));
        loop.Send(new PlacePart(2, Driver, TwoPins.Id, null, new WorkbenchPoint(0, 1000), [new PlantedPin(1, Board, "f10"), new PlantedPin(2, Board, "f20")]));
        loop.Send(new PlacePart(3, Opponent, TwoPins.Id, null, new WorkbenchPoint(0, 2000), [new PlantedPin(1, Board, "g10"), new PlantedPin(2, Board, "g30")]));
        loop.Send(new PlacePart(4, Bystander, TwoPins.Id, null, new WorkbenchPoint(0, 3000), [new PlantedPin(1, Board, "f40"), new PlantedPin(2, Board, "f50")]));
        if (powered)
            loop.Send(new SetPower(5, On: true));
        loop.RunSlice();
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return (WorkbenchLayout.Of(snapshot.Topology), snapshot);
    }

    /// <summary>The first part drives a 1 for ever and the second a 0 for ever.</summary>
    private static (WorkbenchLayout Layout, Snapshot After) BuildWithHold(bool powered = true) =>
        Build(new Hold(NetValue.Strong1), new Hold(NetValue.Strong0), powered);

    /// <summary>The first part drives a 1 for a microsecond against the second's 0, long before the snapshot.</summary>
    private static (WorkbenchLayout Layout, Snapshot After) BuildBrief() =>
        Build(new Pulse(1_000), new Hold(NetValue.Strong0));

    private static List<EllipseCall> Flashes(ShortCircuitFlashes flashes, double seconds)
    {
        var painter = new RecordingPainter();
        flashes.Draw(painter, seconds);
        return [.. painter.Calls.OfType<EllipseCall>()];
    }

    [Fact]
    public void Each_pin_in_conflict_flashes_red_on_both_sides_and_no_other_pin_does()
    {
        var (layout, snapshot) = BuildWithHold();
        var flashes = new ShortCircuitFlashes();

        flashes.Take(snapshot, layout, seconds: 10);
        var drawn = Flashes(flashes, 10);

        var at = drawn.Select(call => call.Centre).ToHashSet();
        Assert.Equal(2, at.Count);
        Assert.Contains(layout.Part(Driver)!.Pins[0], at);
        Assert.Contains(layout.Part(Opponent)!.Pins[0], at);
        Assert.All(drawn, call => Assert.True(call.Fill is { R: > 0xC0, G: < 0x60, B: < 0x60 }));
        Assert.True(flashes.IsAnimated);
    }

    [Fact]
    public void The_flash_gives_way_after_the_game_s_duration_and_nothing_is_left()
    {
        var (layout, snapshot) = BuildWithHold();
        var flashes = new ShortCircuitFlashes();
        flashes.Take(snapshot, layout, seconds: 10);

        Assert.NotEmpty(Flashes(flashes, 10 + ShortCircuitFlashes.FlashSeconds - 0.01));
        Assert.Empty(Flashes(flashes, 10 + ShortCircuitFlashes.FlashSeconds + 0.01));
        Assert.False(flashes.IsAnimated);
    }

    [Fact]
    public void A_conflict_that_goes_on_keeps_flashing_and_one_that_ended_lets_the_flash_run_out()
    {
        var (layout, snapshot) = BuildWithHold();
        var (_, calm) = Build(new Hold(NetValue.Strong1), new Hold(NetValue.Z));
        var flashes = new ShortCircuitFlashes();

        flashes.Take(snapshot, layout, seconds: 10);
        flashes.Take(snapshot, layout, seconds: 10.3);
        flashes.Take(snapshot, layout, seconds: 10.6);
        Assert.NotEmpty(Flashes(flashes, 10.6 + ShortCircuitFlashes.FlashSeconds - 0.01));

        flashes.Take(calm, layout, seconds: 10.7);
        Assert.NotEmpty(Flashes(flashes, 10.6 + ShortCircuitFlashes.FlashSeconds - 0.01));
        Assert.Empty(Flashes(flashes, 10.6 + ShortCircuitFlashes.FlashSeconds + 0.01));
    }

    [Fact]
    public void A_conflict_a_microsecond_long_is_seen_though_it_is_over_before_the_snapshot()
    {
        var (layout, snapshot) = BuildBrief();
        var net = snapshot.Topology.Parts.Single(part => part.Part.Id == Driver).NetOfPin[0];
        // Over: the second part's low is alone on its strip again.
        Assert.Equal(NetValue.Strong0, snapshot.NetValues[net]);
        var flashes = new ShortCircuitFlashes();

        flashes.Take(snapshot, layout, seconds: 5);

        Assert.Equal(2, Flashes(flashes, 5.05).Select(call => call.Centre).Distinct().Count());
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void The_flash_lasts_the_same_time_at_30_and_at_144_frames_a_second(int framesPerSecond)
    {
        var (layout, snapshot) = BuildBrief();
        var flashes = new ShortCircuitFlashes();
        flashes.Take(snapshot, layout, seconds: 10);

        double? last = null;
        var frame = 0;
        for (var seconds = 10.0; seconds < 12; seconds = 10.0 + ++frame / (double)framesPerSecond)
        {
            if (Flashes(flashes, seconds).Count > 0)
                last = seconds - 10;
        }

        Assert.NotNull(last);
        Assert.InRange(last.Value, ShortCircuitFlashes.FlashSeconds - 1.5 / framesPerSecond, ShortCircuitFlashes.FlashSeconds);
    }

    [Fact]
    public void Nothing_flashes_while_switched_off_and_switching_off_clears_the_flashes()
    {
        var (layout, snapshot) = BuildWithHold();
        var (offLayout, off) = BuildWithHold(powered: false);
        var flashes = new ShortCircuitFlashes();
        flashes.Take(snapshot, layout, seconds: 1);
        Assert.True(flashes.IsAnimated);

        flashes.Take(off, offLayout, seconds: 1.1);

        Assert.False(flashes.IsAnimated);
        Assert.Empty(Flashes(flashes, 1.1));
    }

    [Fact]
    public void A_flash_draws_text_nowhere()
    {
        var (layout, snapshot) = BuildWithHold();
        var flashes = new ShortCircuitFlashes();
        flashes.Take(snapshot, layout, seconds: 1);
        var painter = new RecordingPainter();

        flashes.Draw(painter, 1);

        Assert.DoesNotContain(painter.Calls, call => call is TextCall);
    }
}
