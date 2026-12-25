using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;
using static RetroComputer.Integration.Tests.ReferenceBuildRecipes;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>Waiting on the LCD</em>, with the core mod, on its reference build (<c>ReferenceBuilds/waiting-on-lcd</c>,
/// <see cref="ReferenceBuildRecipes.WaitingOnLcd"/>). The programs, screens and figures the explanation announces are run and
/// read on it. Every run takes its Seed from the test and its time from a hand clock. At 1 MHz a run is kept to what it
/// shows: the reset from 44 to 48 ms, after the LCD has started, and the whole send over 30 ms later at most.
/// </summary>
public sealed class WaitingOnLcdTests : IDisposable
{
    private const string TechId = "core.waiting-on-lcd", OscilloscopePart = "core.oscilloscope";
    private const string Message = "Hello,\nworld!";

    /// <summary>A division of the oscilloscope's screen, in columns.</summary>
    private const int Division = Columns / 10, Columns = 500;

    private static readonly TechSucceeded Succeeded = new(TechId, "core.tech.waiting-on-lcd");

    /// <summary>The tech is no longer the last one: its success is announced by the unlocking of <em>A message in memory</em>.</summary>
    private static readonly TechUnlocked Announced = new("core.message-in-memory", "core.tech.message-in-memory", Succeeded);

    private readonly LcdTechBench _bench = new(TechId, "waiting-on-lcd", LcdOnTheBuild.Eight2);

    public void Dispose() => _bench.Dispose();

    private TechData Tech => _bench.Tech;

    // The data.

    [Fact]
    public void It_unlocks_once_the_clean_clock_succeeds_pays_10_sells_nothing_and_asks_for_the_message_at_2000_characters_a_second()
    {
        Assert.Equal([new SucceededTech("core.clean-clock")], Tech.UnlockConditions);
        Assert.Equal(new Money(1000), Tech.Money);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        Assert.Equal(
            [("core.whole-message", "work-units-per-second", 2000d, "core.whole-message{message=\"Hello, \\nworld!\"}")],
            Tech.SuccessConditions.Select(condition => (condition.ValidationId, condition.Metric, condition.Threshold, condition.ValidationKey)));
        Assert.Empty(Tech.UnlockedParts);
        Assert.Empty(Tech.PartsToPlace);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.waiting-on-lcd.hint.{hint}"), Tech.Hints);
    }

    // The reference build.

    [Fact]
    public void The_reference_build_is_what_its_recipe_makes_of_the_one_of_A_clean_1_MHz_clock()
    {
        WaitingOnLcd.WriteIfAsked();
        var (career, workbench) = WaitingOnLcd.Derive();

        Assert.True(JsonNode.DeepEquals(career, ReferenceBuildRecipe.Read("waiting-on-lcd", "career.json")), "career.json is not what the recipe gives.");
        Assert.True(JsonNode.DeepEquals(workbench, ReferenceBuildRecipe.Read("waiting-on-lcd", "workbenches", "main.json")), "main.json is not what the recipe gives.");
        Assert.Equal(Placed("clean-clock"), Placed("waiting-on-lcd"));
    }

    // The success condition, and what falls short of it.

    [Fact]
    public void Waiting_for_the_Busy_flag_sends_the_message_at_4028_characters_a_second_and_the_tech_succeeds()
    {
        var run = Run(program: null);

        Assert.Equal(Message, run.Screen);
        Assert.Equal([Announced], run.Events.OfType<TechUnlocked>());
        Assert.True(run.Career.HasSucceeded(Tech));
        Assert.Equal(4028, Rate(run.Career), 1.0);
    }

    [Fact]
    public void With_750_nop_the_message_shows_at_488_characters_a_second_and_the_tech_does_not_succeed()
    {
        var program = WithNops(750);

        var run = Run(program);
        Assert.Equal(Message, run.Screen);
        Assert.Empty(run.Events.OfType<TechSucceeded>());
        Assert.Empty(run.Events.OfType<TechUnlocked>());
        Assert.False(run.Career.HasSucceeded(Tech));

        // The rate is kept only when it meets the threshold: read it with none.
        Assert.Equal(488, Rate(Run(program, anyRate: true).Career), 1.0);
    }

    [Fact]
    public void With_740_nop_the_H_is_missing()
    {
        Assert.Equal("ello,\nworld!", Run(WithNops(740)).Screen);
    }

    [Fact]
    public void With_100_nop_world_shows_alone_on_the_second_line()
    {
        Assert.Equal("\nworld!", Run(WithNops(100)).Screen);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    public void With_10_or_20_nop_the_display_comes_on_with_its_cursor_and_no_character(int nops)
    {
        var run = Run(WithNops(nops));

        Assert.Equal("\n", run.Screen);
        // The cell of the cursor, and the underline on.
        Assert.Equal([0, 1], Reading(run.Snapshot, 700, "core.lcd-8x2", "cursor", 2));
    }

    [Fact]
    public void Without_a_wait_the_display_does_not_even_come_on()
    {
        Assert.Null(Run(WithoutFullBlock(CleanClockProgram)).Screen);
    }

    [Fact]
    public void With_the_full_block_left_in_the_Busy_flag_shows_it_and_the_tech_does_not_succeed()
    {
        var run = Run(WaitingForTheBusyFlag(CleanClockProgram));

        Assert.Equal("\u00FFHello,\nworld!", run.Screen);
        Assert.False(run.Career.HasSucceeded(Tech));
    }

    // What the explanation announces.

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_listings_of_the_explanation_are_the_ones_the_runs_take(string language)
    {
        Assert.Equal(
            [Nops(10), WithoutComments(LcdWait.ReplaceLineEndings("\n")), "  jsr lcd_wait\n"],
            _bench.Listings(language).Select(WithoutComments));
        var source = (string)ReferenceBuildRecipe.Read("waiting-on-lcd", "workbenches", "main.json")["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!["source"]!;
        Assert.Equal(WaitingForTheBusyFlag(WithoutFullBlock(CleanClockProgram)), source);

        // The cycles from one pulse on E to the next add up.
        var rows = _bench.Tables(language).Single().Select(row => int.TryParse(row[1], out var cycles) ? cycles : 0).ToArray();
        Assert.Equal(rows[^1], rows[..^1].Sum());
        Assert.Equal(36, rows[^1]);
    }

    /// <summary>36 µs from one pulse on E to the next, and 2 more for each nop.</summary>
    [Theory]
    [InlineData(0, 36)]
    [InlineData(10, 56)]
    [InlineData(100, 236)]
    [InlineData(750, 1536)]
    public void From_one_pulse_on_E_to_the_next_go_36_us_and_2_more_for_each_nop(int nops, int microseconds)
    {
        var run = Run(WithNops(nops), armed: true, milliseconds: 100);

        Assert.Equal(1e6 / microseconds, Measured(run.Snapshot, "ch1-frequency"), 0.01);
    }

    [Fact]
    public void Armed_on_E_750_nop_show_18_pulses_over_5_divisions_and_the_Busy_flag_a_crowd_under_a_division()
    {
        var slow = High(Run(WithNops(750), armed: true, milliseconds: 100).Snapshot);
        var starts = slow.Where((column, index) => index == 0 || slow[index - 1] != column - 1).ToArray();
        Assert.Equal(18, starts.Length);
        Assert.InRange(slow[^1] - slow[0], 5 * Division, 6 * Division);

        var busy = High(Run(program: null, armed: true, milliseconds: 100).Snapshot);
        Assert.InRange(busy[^1] - busy[0], 1, Division - 1);
        // No gap: every column of it has E high.
        Assert.Equal(busy[^1] - busy[0] + 1, busy.Length);
    }

    private static string CleanClockProgram =>
        ((string)ReferenceBuildRecipe.Read("clean-clock", "workbenches", "main.json")["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!["source"]!)
        .ReplaceLineEndings("\n");

    private static string Nops(int count) => string.Concat(Enumerable.Repeat("  nop\n", count));

    private static string WithNops(int count) => AtTheStartOfEachSubroutine(WithoutFullBlock(CleanClockProgram), Nops(count));

    private sealed record Result(string? Screen, List<GameEvent> Events, Career Career, Snapshot Snapshot);

    /// <summary>
    /// Switches the build on, its program changed as given, presses the reset and runs on. <paramref name="armed"/> presses the
    /// oscilloscope's ARM first, as the explanation has it; <paramref name="anyRate"/> takes the tech with no threshold.
    /// </summary>
    private Result Run(string? program, bool armed = false, bool anyRate = false, int milliseconds = 88)
    {
        var career = _bench.Load(program);
        var techs = CoreMod.Loaded.Techs;
        if (anyRate)
        {
            var free = new TechData(TechId, Tech.NameKey, Tech.UnlockConditions, successConditions: [Tech.SuccessConditions[0] with { Threshold = 0 }]);
            techs = new TechTree([.. techs.Techs.Select(tech => tech.Id == TechId ? free : tech)], CoreMod.Loaded.Parts, CoreMod.Validations);
        }
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, techs);
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        var events = new List<GameEvent>();
        Snapshot snapshot = null!;
        for (var slice = 0; slice < milliseconds / 4; slice++)
        {
            if (armed && slice == 9) loop.Send(new SetControl(2, OscilloscopeId, "arm", 1));
            if (armed && slice == 10) loop.Send(new SetControl(3, OscilloscopeId, "arm", 0));
            if (slice == 11) loop.Send(new SetControl(4, Button, "press", 1));
            if (slice == 12) loop.Send(new SetControl(5, Button, "press", 0));
            snapshot = Slice(loop, clock);
            while (loop.TryTakeEvent(out var gameEvent))
            {
                Assert.IsNotType<Rejected>(gameEvent);
                Assert.IsNotType<PartExceptionThrown>(gameEvent);
                Assert.IsNotType<PartBurntOut>(gameEvent);
                // Before the reset the processor holds noise, and may fight over the data bus.
                if (gameEvent is ShortCircuit shortCircuit) Assert.True(shortCircuit.Time < 48 * Millisecond, "a short circuit after the reset");
                events.Add(gameEvent);
            }
        }
        var shown = LcdOnTheBuild.Eight2.IsOn(snapshot) ? LcdOnTheBuild.Eight2.Shown(snapshot) : null;
        return new Result(shown, events, career, snapshot);
    }

    private const int OscilloscopeId = ReferenceBuildRecipes.OscilloscopeId;

    private double Rate(Career career) =>
        career.RecordsOf(TechId)[new RecordId(Tech.SuccessConditions[0].ValidationKey, "work-units-per-second")];

    private static double[] Reading(Snapshot snapshot, int placed, string partId, string field, int length)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet(partId, out var registered));
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == placed);
        return snapshot.Readings.Slice(part.ReadingOffset + registered.Data.Reading!.Offset(field), length).ToArray();
    }

    private static double Measured(Snapshot snapshot, string field) => Reading(snapshot, OscilloscopeId, OscilloscopePart, field, 1)[0];

    /// <summary>The columns of CH1's capture where E went high.</summary>
    private static int[] High(Snapshot snapshot) =>
        Reading(snapshot, OscilloscopeId, OscilloscopePart, "ch1-max", Columns).Select((volts, column) => (volts, column))
            .Where(each => each.volts > 2.5).Select(each => each.column).ToArray();
}
