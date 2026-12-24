using RetroComputer.Modding;
using static RetroComputer.Mods.Core.Tests.CpuCycles;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judge of the Subroutines validation, fed cycles written by hand into a reading laid out as the Arduino Mega's, the
/// cycles the real W65C02S makes for each instruction. The stack holds what the cycles say it holds: an <c>rts</c> reads
/// the bytes the test gives it.
/// </summary>
public sealed class SubroutineJudgeTests
{
    private const string Address = "core.subroutines.gap.address", Missed = "core.subroutines.gap.missed";

    private readonly ArduinoBus _bus = new(new SubroutineJudge());

    /// <summary>A call whose return address is that of the byte after its operand, and the <c>rts</c> that reads it back from the stack.</summary>
    private void Call(int at, int s, int target = 0x9000)
    {
        _bus.Cycles(Jsr(at, s, target));
        var returns = at + 2;
        _bus.Cycles(Rts(target, s - 2, returns & 0xFF, returns >> 8));
    }

    [Fact]
    public void Cycles_the_sketch_missed_while_reading_break_the_trial_and_make_it_forget_the_stack()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Miss(99);
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Equal(["start", "break core.subroutines.gap.too-fast 0 99"], _bus.Said);
    }

    [Fact]
    public void The_trial_opens_at_the_first_jsr_which_is_no_work_unit()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));

        Assert.Equal(["start"], _bus.Said);
    }

    [Fact]
    public void An_rts_that_reads_back_the_two_bytes_the_jsr_wrote_is_a_work_unit()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x02, high: 0x80));

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void Eight_calls_and_their_returns_make_eight_work_units()
    {
        for (var call = 0; call < 8; call++)
            Call(at: 0x8000 + 3 * call, s: 0xFF);

        Assert.Equal(8, _bus.Said.Count(said => said == "unit"));
        Assert.Equal(8, new SubroutineValidation().TrialLength);
    }

    [Theory]
    [InlineData(0xFF)]
    [InlineData(0xF0)]
    [InlineData(0x80)]
    [InlineData(0x01)]
    [InlineData(0x00)]
    public void Any_depth_of_the_stack_counts_and_01FF_is_not_asked_for(int s)
    {
        Call(at: 0x8000, s);

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void A_call_that_goes_round_the_stack_counts_too()
    {
        Call(at: 0x8000, s: 0x00);

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void Nested_calls_each_return_to_their_own_address()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Jsr(at: 0x9000, s: 0xFD));
        _bus.Cycles(Jsr(at: 0x9100, s: 0xFB));
        _bus.Cycles(Rts(at: 0x9200, s: 0xF9, low: 0x02, high: 0x91));
        _bus.Cycles(Rts(at: 0x9102, s: 0xFB, low: 0x02, high: 0x90));
        _bus.Cycles(Rts(at: 0x9002, s: 0xFD, low: 0x02, high: 0x80));

        Assert.Equal(["start", "unit", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void An_rts_that_reads_another_return_address_breaks_the_trial_with_the_address_expected_and_the_one_seen()
    {
        _bus.Cycles(Jsr(at: 0x800C, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x8D, high: 0x8D));

        Assert.Equal(["start", $"break {Address} {0x800E} {0x8D8D}"], _bus.Said);
    }

    [Fact]
    public void After_a_wrong_return_the_next_jsr_opens_the_trial_again()
    {
        _bus.Cycles(Jsr(at: 0x800C, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x8D, high: 0x8D));
        Call(at: 0x8010, s: 0xFF);

        Assert.Equal(["start", $"break {Address} {0x800E} {0x8D8D}", "start", "unit"], _bus.Said);
    }

    [Fact]
    public void An_rts_on_addresses_no_jsr_wrote_is_ignored_with_no_unit_and_no_gap()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0x80, low: 0x12, high: 0x34));

        Assert.Equal(["start"], _bus.Said);
    }

    [Fact]
    public void An_rts_with_no_jsr_at_all_counts_for_nothing_and_says_nothing()
    {
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Empty(_bus.Said);
    }

    [Fact]
    public void An_rts_that_reads_one_address_a_jsr_wrote_and_one_none_did_is_ignored()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        // The rts at S = $FE reads $01FF (the high byte the call wrote) and $0100, which nothing wrote.
        _bus.Cycles(Rts(at: 0x9000, s: 0xFE, low: 0x80, high: 0x55));

        Assert.Equal(["start"], _bus.Said);
    }

    [Fact]
    public void The_judge_keeps_the_last_byte_written_at_each_address()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x02, high: 0x80));
        _bus.Cycles(Jsr(at: 0x8100, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x02, high: 0x81));

        Assert.Equal(["start", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void A_pha_that_writes_an_address_of_the_stack_changes_what_the_judge_expects_there()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        // A pha at S = $FE writes $01FE: the return address is now $8042 ... then the rts reads what the pha left.
        _bus.Cycles(Pha(at: 0x9000, s: 0xFE, value: 0x42));
        _bus.Cycles(Rts(at: 0x9001, s: 0xFD, low: 0x42, high: 0x80));
        Assert.Equal(["start", "unit"], _bus.Said);

        _bus.Cycles(Jsr(at: 0x8100, s: 0xFF));
        _bus.Cycles(Pha(at: 0x9000, s: 0xFE, value: 0x42));
        _bus.Cycles(Rts(at: 0x9001, s: 0xFD, low: 0x02, high: 0x81));

        Assert.Equal(["start", "unit", $"break {Address} {0x8142} {0x8102}"], _bus.Said);
    }

    [Fact]
    public void An_interrupt_that_writes_the_stack_changes_what_the_judge_expects_there()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        // An interrupt taken at $9000 pushes $9000 at $01FD and $01FC, then the status at $01FB.
        _bus.Cycles(Irq(at: 0x9000, s: 0xFD));
        _bus.Cycles(Rts(at: 0x9100, s: 0xFB, low: 0x24, high: 0x00));
        // The rts at S = $FB pulls $01FC and $01FD: the low and high bytes of $9000.
        Assert.Equal(["start", $"break {Address} {0x9000} {0x0024}"], _bus.Said);
    }

    [Fact]
    public void A_pla_a_brk_and_an_interrupt_do_not_pass_for_a_call_or_a_return()
    {
        _bus.Cycles(Pla(at: 0x8000, s: 0xFD));
        _bus.Cycles(Irq(at: 0x8001, s: 0xFF));
        _bus.Cycles(Brk(at: 0x8002, s: 0xFF));

        Assert.Empty(_bus.Said);
    }

    [Fact]
    public void A_reset_keeps_the_work_units_counted_and_the_trial_open_and_forgets_the_calls_waiting()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Reset(s: 0xFD));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x12, high: 0x34));

        Assert.Equal(["start"], _bus.Said);

        Call(at: 0x8100, s: 0xFF);
        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void A_program_with_fewer_calls_than_a_trial_finishes_it_after_another_reset()
    {
        var context = new ArduinoBus(new SubroutineJudge());
        for (var run = 0; run < 2; run++)
        {
            for (var call = 0; call < 4; call++)
            {
                context.Cycles(Jsr(at: 0x8000 + 3 * call, s: 0xFF));
                context.Cycles(Rts(at: 0x9000, s: 0xFD, low: (0x8000 + 3 * call + 2) & 0xFF, high: 0x80));
            }
            context.Cycles(Reset(s: 0xFD));
        }

        Assert.Equal(1, context.Said.Count(said => said == "start"));
        Assert.Equal(8, context.Said.Count(said => said == "unit"));
        Assert.DoesNotContain(context.Said, said => said.StartsWith("break"));
    }

    [Fact]
    public void Without_RAM_a_jsr_with_two_equal_bytes_in_its_return_address_counts_as_right_the_accepted_limit()
    {
        // The 65C22 holds the last byte of the bus, so with no RAM the rts reads the same byte twice: $8D8D is accepted.
        _bus.Cycles(Jsr(at: 0x8D8B, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x8D, high: 0x8D));

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void Without_RAM_an_ordinary_return_address_gives_the_gap_with_the_byte_held_twice()
    {
        _bus.Cycles(Jsr(at: 0x800C, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x8D, high: 0x8D));

        Assert.Equal(["start", $"break {Address} {0x800E} {0x8D8D}"], _bus.Said);
    }

    [Fact]
    public void Cycles_logged_faster_than_the_judge_reads_them_break_the_trial_and_forget_the_calls()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));

        _bus.Cycles(Enumerable.Repeat((0x9000, 0xEA, Read), 2 * ArduinoMega.RingLength), observeEach: false);

        Assert.Equal(["start", $"break {Missed} {ArduinoMega.RingLength} {2 * ArduinoMega.RingLength}"], _bus.Said);
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x02, high: 0x80));
        Assert.Equal(2, _bus.Said.Count);
    }

    [Fact]
    public void A_pattern_that_the_ring_holds_when_the_judge_is_called_late_is_still_recognised()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF), observeEach: false);
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x02, high: 0x80), observeEach: false);

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void The_Arduino_starting_again_from_nothing_forgets_the_calls()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));

        _bus.PowerCycle();
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low: 0x02, high: 0x80));

        Assert.Equal(["start"], _bus.Said);
    }

    [Fact]
    public void The_validation_watches_the_Arduino_Mega_in_trials_of_eight_and_counts_work_units_per_second()
    {
        var validation = new SubroutineValidation();

        Assert.Equal(("core.subroutines", "core.arduino-mega"), (validation.Id, validation.InterfacePart));
        Assert.Equal("core.validation.subroutines", validation.NameKey);
        Assert.Equal(8, validation.TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
        Assert.Null(((IValidation)validation).CreateGenerator());
        Assert.Empty(((IValidation)validation).Parameters);
    }
}
