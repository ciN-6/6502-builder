using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The Subroutines validation on the real processor and the Arduino Mega: the reference build of <em>Subroutines and the
/// stack</em> with the AS6C62256 (<c>ram-for-stack-74hc00</c>) and the same build without it, a program in the EEPROM, and a tech
/// of the test that waits for the validation. Every run takes its Seed from the test and its time from a hand clock.
/// </summary>
public sealed class SubroutinesValidationTests : IDisposable
{
    private const string TechId = "test.subroutines", ValidationId = "core.subroutines";
    private const int SecondsToRun = 3;

    private static readonly RecordId SubroutinesRecord = new(ValidationId, "work-units-per-second");

    /// <summary>A tech of the test, unlocked from the start, that the Subroutines validation can meet at any rate.</summary>
    private static readonly TechData Subroutines = new(
        TechId, "test.tech.subroutines", [], successConditions: [new SuccessCondition(ValidationId, "work-units-per-second", 0)]);

    private readonly LcdTechBench _withRam = new("core.subroutines-and-stack", "ram-for-stack-74hc00", LcdOnTheBuild.Eight2);
    private readonly LcdTechBench _withoutRam = new("core.subroutines-and-stack", "subroutines-and-stack", LcdOnTheBuild.Eight2);

    public void Dispose()
    {
        _withRam.Dispose();
        _withoutRam.Dispose();
    }

    /// <summary>The stack pointer set, then <paramref name="calls"/> calls of a subroutine that returns at once.</summary>
    private static string Program(int calls) => $$"""
          .org $8000
        reset:
          ldx #$ff
          txs
        {{string.Concat(Enumerable.Repeat("  jsr sub\n", calls))}}
        stuck:
          jmp stuck
        sub:
          rts

          .org $fffc
          .word reset
          .word $0000
        """;

    private static TechTree Techs() =>
        new([.. CoreMod.Loaded.Techs.Techs, Subroutines], CoreMod.Loaded.Parts, CoreMod.Loaded.Techs.Validations.Select(instance => instance.Validation));

    private static (Career Career, List<GameEvent> Events) Run(LcdTechBench bench, string program, ulong seed, int resetAgainAt = -1)
    {
        var career = bench.Load(program, fastClock: true);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, Techs());
        var (_, events) = Watch(loop, clock, LcdOnTheBuild.Eight2, SecondsToRun, resetAgainAt);
        loop.Send(new AskHint(10, TechId));
        Slice(loop, clock);
        while (loop.TryTakeEvent(out var gameEvent))
            events.Add(gameEvent);
        return (career, events);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    [InlineData(1234UL)]
    [InlineData(987654321UL)]
    public void With_the_RAM_eight_calls_complete_a_trial_whatever_the_Seed(ulong seed)
    {
        var (career, events) = Run(_withRam, Program(calls: 8), seed);

        Assert.True(career.RecordsOf(TechId).ContainsKey(SubroutinesRecord), "No trial completed.");
        Assert.Empty(events.OfType<PartExceptionThrown>());
    }

    [Fact]
    public void With_the_RAM_a_program_of_fewer_than_eight_calls_finishes_the_trial_after_another_reset()
    {
        var (before, _) = Run(_withRam, Program(calls: 5), seed: 42);
        Assert.False(before.RecordsOf(TechId).ContainsKey(SubroutinesRecord));

        var (career, events) = Run(_withRam, Program(calls: 5), seed: 42, resetAgainAt: 1);

        Assert.True(career.RecordsOf(TechId).ContainsKey(SubroutinesRecord), "No trial completed.");
        Assert.Empty(events.OfType<PartExceptionThrown>());
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    [InlineData(1234UL)]
    [InlineData(987654321UL)]
    public void The_same_build_without_the_RAM_counts_nothing_and_the_judge_keeps_the_gap(ulong seed)
    {
        var (career, events) = Run(_withoutRam, Program(calls: 8), seed);

        Assert.False(career.RecordsOf(TechId).ContainsKey(SubroutinesRecord));
        var seen = Assert.Single(Assert.Single(events.OfType<HintGiven>()).Seen);
        Assert.Equal(ValidationId, seen.ValidationId);
        Assert.NotNull(seen.LastGap);
        Assert.Equal("core.subroutines.gap.address", seen.LastGap!.Value.Key);
        // The first call returns to $8005 (the program starts with ldx and txs, then the first jsr).
        Assert.Equal(0x8005, seen.LastGap.Value.Expected);
        Assert.NotEqual(0x8005, seen.LastGap.Value.Received);
    }

    [Fact]
    public void The_same_Seed_gives_the_same_gap_every_time()
    {
        var first = Run(_withoutRam, Program(calls: 8), seed: 7).Events.OfType<HintGiven>().Single().Seen;
        var again = Run(_withoutRam, Program(calls: 8), seed: 7).Events.OfType<HintGiven>().Single().Seen;

        Assert.Equal(first, again);
    }
}
