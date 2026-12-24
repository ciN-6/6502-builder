using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;
using static RetroComputer.Integration.Tests.ReferenceBuildRecipes;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>A message in memory</em>, with the core mod, on its reference build (<c>ReferenceBuilds/message-in-memory</c>,
/// <see cref="ReferenceBuildRecipes.MessageInMemory"/>). The programs and screens the explanation and the Hints announce
/// are run and read on it. Every run takes its Seed from the test and its time from a hand clock: the reset from 44 to
/// 48 ms, after the LCD has started, and the send over within 40 ms.
/// </summary>
public sealed class MessageInMemoryTests : IDisposable
{
    private const string TechId = "core.message-in-memory";

    private static readonly TechSucceeded Succeeded = new(TechId, "core.tech.message-in-memory");

    private readonly LcdTechBench _bench = new(TechId, "message-in-memory", LcdOnTheBuild.Eight2);

    public void Dispose() => _bench.Dispose();

    private TechData Tech => _bench.Tech;

    // The data.

    [Fact]
    public void It_unlocks_once_Waiting_on_the_LCD_succeeds_pays_10_sells_nothing_and_asks_for_6502_then_Builder()
    {
        Assert.Equal([new SucceededTech("core.waiting-on-lcd")], Tech.UnlockConditions);
        Assert.Equal(new Money(1000), Tech.Money);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        Assert.Equal(
            [("core.whole-message", "work-units-per-second", 0d, "core.whole-message{message=\"6502\\nBuilder\"}")],
            Tech.SuccessConditions.Select(condition => (condition.ValidationId, condition.Metric, condition.Threshold, condition.ValidationKey)));
        Assert.Empty(Tech.UnlockedParts);
        Assert.Empty(Tech.PartsToPlace);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.message-in-memory.hint.{hint}"), Tech.Hints);
    }

    // The reference build.

    [Fact]
    public void The_reference_build_is_what_its_recipe_makes_of_the_one_of_Waiting_on_the_LCD()
    {
        MessageInMemory.WriteIfAsked();
        var (career, workbench) = MessageInMemory.Derive();

        Assert.True(JsonNode.DeepEquals(career, ReferenceBuildRecipe.Read("message-in-memory", "career.json")), "career.json is not what the recipe gives.");
        Assert.True(JsonNode.DeepEquals(workbench, ReferenceBuildRecipe.Read("message-in-memory", "workbenches", "main.json")), "main.json is not what the recipe gives.");
        Assert.Equal(Placed("waiting-on-lcd"), Placed("message-in-memory"));
    }

    // The success condition, and what falls short of it.

    [Fact]
    public void The_reference_build_shows_6502_then_Builder_and_the_tech_succeeds()
    {
        var run = Run(program: null);

        Assert.Equal("6502\nBuilder", run.Screen);
        Assert.Equal([Succeeded], run.Events.OfType<TechSucceeded>());
        Assert.True(run.Career.HasSucceeded(Tech));
    }

    [Fact]
    public void The_program_of_Waiting_on_the_LCD_does_not_succeed()
    {
        var run = Run(PreviousProgram);

        Assert.Equal("Hello,\nworld!", run.Screen);
        Assert.False(run.Career.HasSucceeded(Tech));
    }

    [Fact]
    public void The_message_written_with_no_loop_succeeds_too()
    {
        var program = PreviousProgram;
        program = Replaced(program, Sends("Hello, "), Sends("6502"));
        program = Replaced(program, Sends("world!"), Sends("Builder"));

        var run = Run(program);

        Assert.Equal("6502\nBuilder", run.Screen);
        Assert.Equal([Succeeded], run.Events.OfType<TechSucceeded>());

        static string Sends(string text) => string.Join("\n", text.Select(character => $"  lda #\"{character}\"\n  jsr print_char\n"));
    }

    // What the explanation and the Hints announce.

    [Theory]
    [InlineData(0, "6502Buil\n")]
    [InlineData(35, "6502\nuilder")]
    [InlineData(36, "6502\nBuilder")]
    [InlineData(37, "6502\n Builder")]
    public void The_41st_character_of_the_text_starts_the_second_line(int spaces, string screen)
    {
        var run = Run(PrintingFromMemory(PreviousProgram, "6502" + new string(' ', spaces) + "Builder"));

        Assert.Equal(screen, run.Screen);
        Assert.Equal(spaces == 36, run.Career.HasSucceeded(Tech));
    }

    [Fact]
    public void Without_the_beq_the_loop_does_not_stop_at_the_zero_and_the_screen_does_not_keep_the_message()
    {
        var loop = Replaced(PrintLoop.ReplaceLineEndings("\n"), "  beq loop\n", "");

        var run = Run(PrintingFromMemory(PreviousProgram, PaddedMessage, loop));

        Assert.NotEqual("6502\nBuilder", run.Screen);
        // Still writing at the end of the run, where the finished program leaves the LCD's E alone.
        Assert.NotEqual(Run(PrintingFromMemory(PreviousProgram, PaddedMessage, loop), milliseconds: 100).Screen, run.Screen);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_listings_of_the_explanation_are_the_ones_the_runs_take(string language)
    {
        Assert.Equal(
            [PrintLoop.ReplaceLineEndings("\n").TrimEnd('\n') + "\n", Asciiz("6502Builder"), Asciiz(PaddedMessage)],
            _bench.Listings(language));
        var source = (string)ReferenceBuildRecipe.Read("message-in-memory", "workbenches", "main.json")["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!["source"]!;
        Assert.Equal(PrintingFromMemory(PreviousProgram, PaddedMessage), source);
    }

    private static string PreviousProgram =>
        ((string)ReferenceBuildRecipe.Read("waiting-on-lcd", "workbenches", "main.json")["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!["source"]!)
        .ReplaceLineEndings("\n");

    private sealed record Result(string? Screen, List<GameEvent> Events, Career Career);

    /// <summary>Switches the build on, its program changed as given, presses the reset and runs on.</summary>
    private Result Run(string? program, int milliseconds = 88)
    {
        var career = _bench.Load(program);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        var events = new List<GameEvent>();
        Snapshot snapshot = null!;
        for (var slice = 0; slice < milliseconds / 4; slice++)
        {
            if (slice == 11) loop.Send(new SetControl(2, Button, "press", 1));
            if (slice == 12) loop.Send(new SetControl(3, Button, "press", 0));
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
        return new Result(shown, events, career);
    }
}
