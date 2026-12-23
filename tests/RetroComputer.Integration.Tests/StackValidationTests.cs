using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The Stack validation on the real processor and the Arduino Mega, with no RAM: the reference build of <em>Hello, world!
/// on two lines</em> (the EEPROM, the 65C22, the Arduino), a program in the EEPROM, and a tech of the test that waits for
/// the validation. Every run takes its Seed from the test, so each is the same on every machine.
/// </summary>
public sealed class StackValidationTests : IDisposable
{
    private const string TechId = "test.stack", StackValidationId = "core.stack";
    private const int SecondsToRun = 3;

    private static readonly RecordId StackRecord = new(StackValidationId, "work-units-per-second");

    /// <summary>A tech of the test, unlocked from the start, that the Stack validation can meet at any rate.</summary>
    private static readonly TechData Stack = new(
        TechId, "test.tech.stack", [], successConditions: [new SuccessCondition(StackValidationId, "work-units-per-second", 0)]);

    private readonly LcdTechBench _bench = new("core.hello-two-lines", "hello-two-lines", LcdOnTheBuild.Eight2);

    public void Dispose() => _bench.Dispose();

    /// <summary>A subroutine that returns, called with the stack pointer set to $FF first, or not.</summary>
    private static string Program(bool setStack) => $$"""
          .org $8000
        reset:
        {{(setStack ? "  ldx #$ff\n  txs" : "")}}
          jsr sub
        stuck:
          jmp stuck
        sub:
          rts

          .org $fffc
          .word reset
          .word $0000
        """;

    private static TechTree Techs() =>
        new([.. CoreMod.Loaded.Techs.Techs, Stack], CoreMod.Loaded.Parts, CoreMod.Loaded.Techs.Validations.Select(instance => instance.Validation));

    private (Career Career, List<GameEvent> Events) Run(string program, ulong seed)
    {
        var career = _bench.Load(program, fastClock: true);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, Techs());
        var (_, events) = Watch(loop, clock, LcdOnTheBuild.Eight2, SecondsToRun);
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
    public void With_ldx_and_txs_a_jsr_and_its_rts_complete_a_trial_without_RAM_whatever_the_Seed(ulong seed)
    {
        var (career, events) = Run(Program(setStack: true), seed);

        Assert.True(career.RecordsOf(TechId).ContainsKey(StackRecord), "No trial completed.");
        Assert.Empty(events.OfType<PartExceptionThrown>());
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    [InlineData(1234UL)]
    [InlineData(987654321UL)]
    public void Without_them_the_stack_pointer_is_not_FF_and_the_judge_keeps_the_gap_with_the_address_it_saw(ulong seed)
    {
        var (career, events) = Run(Program(setStack: false), seed);

        Assert.False(career.RecordsOf(TechId).ContainsKey(StackRecord));
        var seen = Assert.Single(Assert.Single(events.OfType<HintGiven>()).Seen);
        Assert.Equal(StackValidationId, seen.ValidationId);
        Assert.NotNull(seen.LastGap);
        Assert.Equal("core.stack.gap.address", seen.LastGap!.Value.Key);
        Assert.Equal(0x01FF, seen.LastGap.Value.Expected);
        Assert.NotEqual(0x01FF, seen.LastGap.Value.Received);
        Assert.Equal(0x01, seen.LastGap.Value.Received >> 8);
    }

    [Fact]
    public void The_same_Seed_gives_the_same_gap_every_time()
    {
        var first = Run(Program(setStack: false), seed: 7).Events.OfType<HintGiven>().Single().Seen;
        var again = Run(Program(setStack: false), seed: 7).Events.OfType<HintGiven>().Single().Seen;

        Assert.Equal(first, again);
    }
}
