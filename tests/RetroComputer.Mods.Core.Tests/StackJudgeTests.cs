using RetroComputer.Modding;
using static RetroComputer.Mods.Core.Tests.CpuCycles;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judge of the Stack validation, fed cycles written by hand into a reading laid out as the Arduino Mega's, the cycles
/// the real W65C02S makes for each instruction.
/// </summary>
public sealed class StackJudgeTests
{
    private const string Address = "core.stack.gap.address", Unreturned = "core.stack.gap.unreturned", Missed = "core.stack.gap.missed";

    private readonly ArduinoBus _bus = new(new StackJudge());

    [Fact]
    public void Cycles_the_sketch_missed_while_reading_break_the_trial_and_drop_the_call_waiting()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Miss(99);
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Equal(["start", "unit", "break core.stack.gap.too-fast 0 99"], _bus.Said);
    }

    [Fact]
    public void A_jsr_writing_at_01FF_and_01FE_opens_the_trial_with_its_first_work_unit()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void Nothing_counts_until_the_whole_run_of_cycles_of_the_jsr_has_gone_by()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF)[..5]);

        Assert.Empty(_bus.Said);
    }

    [Fact]
    public void The_rts_that_reads_01FE_and_01FF_is_the_second_work_unit_and_completes_the_trial()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Equal(["start", "unit", "unit"], _bus.Said);
        Assert.Equal(2, new StackValidation().TrialLength);
    }

    [Theory]
    [InlineData(0x00, 0x00)]
    [InlineData(0x00, 0x80)]
    [InlineData(0x12, 0x34)]
    [InlineData(0xFF, 0xFF)]
    public void The_rts_counts_whatever_it_reads_there(int low, int high)
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD, low, high));

        Assert.Equal(["start", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void A_subroutine_with_instructions_between_the_jsr_and_the_rts_is_no_matter()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles([(0x9000, 0xEA, Read), (0x9001, 0xEA, Read), (0x9001, 0xEA, Read), (0x9002, 0xEA, Read)]);
        _bus.Cycles(Rts(at: 0x9003, s: 0xFD));

        Assert.Equal(["start", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void Each_trial_after_the_first_starts_at_the_next_jsr_at_01FF_and_nothing_breaks_between()
    {
        for (var n = 0; n < 3; n++)
        {
            _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
            _bus.Cycles(Rts(at: 0x9000, s: 0xFD));
        }

        Assert.Equal(["start", "unit", "unit", "start", "unit", "unit", "start", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void An_rts_with_no_call_waiting_counts_for_nothing()
    {
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Empty(_bus.Said);
    }

    [Theory]
    [InlineData(0xFD, 0x01FD)]
    [InlineData(0x80, 0x0180)]
    [InlineData(0x00, 0x0100)]
    public void A_jsr_writing_elsewhere_when_no_call_waits_is_a_gap_which_expected_01FF_and_saw_the_address(int s, int written)
    {
        _bus.Cycles(Jsr(at: 0x8000, s));

        Assert.Equal([$"break {Address} {0x01FF} {written}"], _bus.Said);
    }

    [Fact]
    public void After_a_gap_the_first_jsr_at_01FF_opens_a_trial_and_the_gap_is_not_lost_on_the_way()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFD));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFB));
        _bus.Cycles(Jsr(at: 0x8003, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Equal([$"break {Address} {0x01FF} {0x01FD}", "start", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void A_nested_call_while_one_at_01FF_waits_is_ignored_with_its_rts()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Jsr(at: 0x9000, s: 0xFD));
        _bus.Cycles(Jsr(at: 0x9100, s: 0xFB));
        _bus.Cycles(Rts(at: 0x9200, s: 0xF9));
        _bus.Cycles(Rts(at: 0x9101, s: 0xFB));
        Assert.Equal(["start", "unit"], _bus.Said);

        _bus.Cycles(Rts(at: 0x9003, s: 0xFD));

        Assert.Equal(["start", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void A_nested_call_that_goes_round_the_stack_is_ignored_too()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Jsr(at: 0x9000, s: 0x00));
        _bus.Cycles(Rts(at: 0x9100, s: 0xFE));

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void An_rts_of_a_nested_call_is_not_the_return_of_the_call_at_01FF()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Jsr(at: 0x9000, s: 0xFD));
        _bus.Cycles(Rts(at: 0x9100, s: 0xFB));

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void A_new_jsr_at_01FF_while_a_call_waits_starts_the_trial_again()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Jsr(at: 0x8003, s: 0xFF));

        Assert.Equal(["start", "unit", $"break {Unreturned} {0x01FF} 0", "start", "unit"], _bus.Said);

        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Equal("unit", _bus.Said[^1]);
        Assert.Equal(6, _bus.Said.Count);
    }

    [Fact]
    public void A_reset_while_a_call_waits_forgets_the_call_and_the_rts_that_comes_later_counts_for_nothing()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));

        _bus.Cycles(Reset(s: 0xFF));
        Assert.Equal(["start", "unit", $"break {Unreturned} {0x01FF} 0"], _bus.Said);

        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));
        Assert.Equal(3, _bus.Said.Count);

        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));
        Assert.Equal(["start", "unit", "unit"], _bus.Said[3..]);
    }

    [Fact]
    public void A_reset_with_no_call_waiting_says_nothing()
    {
        _bus.Cycles(Reset(s: 0xFF));
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));
        _bus.Cycles(Reset(s: 0xFD));

        Assert.Equal(["start", "unit", "unit"], _bus.Said);
    }

    [Fact]
    public void A_jsr_after_a_reset_that_starts_at_a_wrong_stack_pointer_is_a_gap()
    {
        _bus.Cycles(Reset(s: 0xA0));
        _bus.Cycles(Jsr(at: 0x8000, s: 0x9D));

        Assert.Equal([$"break {Address} {0x01FF} {0x019D}"], _bus.Said);
    }

    [Fact]
    public void An_interrupt_does_not_pass_for_a_jsr()
    {
        _bus.Cycles(Irq(at: 0x8000, s: 0xFF));

        Assert.Empty(_bus.Said);
    }

    [Fact]
    public void A_brk_does_not_pass_for_a_jsr()
    {
        _bus.Cycles(Brk(at: 0x8000, s: 0xFF));

        Assert.Empty(_bus.Said);
    }

    [Fact]
    public void A_pha_does_not_pass_for_a_jsr_and_a_pla_does_not_pass_for_an_rts()
    {
        _bus.Cycles(Pha(at: 0x8000, s: 0xFF));
        _bus.Cycles(Pha(at: 0x8001, s: 0xFE));
        Assert.Empty(_bus.Said);

        _bus.Cycles(Jsr(at: 0x8002, s: 0xFF));
        _bus.Cycles(Pla(at: 0x9000, s: 0xFD));
        _bus.Cycles(Pla(at: 0x9001, s: 0xFE));
        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void An_interrupt_and_its_brk_taken_while_a_call_waits_do_not_return_it()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));
        _bus.Cycles(Irq(at: 0x9000, s: 0xFD));
        _bus.Cycles(Brk(at: 0x9100, s: 0xFA));

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void Cycles_logged_faster_than_the_judge_reads_them_break_the_trial_and_forget_the_call()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));

        _bus.Cycles(Enumerable.Repeat((0x9000, 0xEA, Read), 2 * ArduinoMega.RingLength), observeEach: false);

        Assert.Equal(["start", "unit", $"break {Missed} {ArduinoMega.RingLength} {2 * ArduinoMega.RingLength}"], _bus.Said);
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));
        Assert.Equal(3, _bus.Said.Count);
    }

    [Fact]
    public void A_pattern_cut_by_cycles_the_judge_missed_is_not_recognised()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF)[..3]);
        _bus.Cycles(Enumerable.Repeat((0x9000, 0xEA, Read), 2 * ArduinoMega.RingLength), observeEach: false);
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF)[3..]);

        Assert.Equal([$"break {Missed} {ArduinoMega.RingLength} {2 * ArduinoMega.RingLength}"], _bus.Said);
    }

    [Fact]
    public void A_pattern_that_the_ring_holds_when_the_judge_is_called_late_is_still_recognised()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF), observeEach: false);

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void The_Arduino_starting_again_from_nothing_forgets_the_call()
    {
        _bus.Cycles(Jsr(at: 0x8000, s: 0xFF));

        _bus.PowerCycle();
        _bus.Cycles(Rts(at: 0x9000, s: 0xFD));

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void The_validation_watches_the_Arduino_Mega_in_trials_of_two_and_counts_work_units_per_second()
    {
        var validation = new StackValidation();

        Assert.Equal(("core.stack", "core.arduino-mega"), (validation.Id, validation.InterfacePart));
        Assert.Equal("core.validation.stack", validation.NameKey);
        Assert.Equal(2, validation.TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
        Assert.Equal(2, validation.Metrics[0].Measure(new TrialMeasure(2, 1_000_000_000, 2_000_000_000)), 9);
        Assert.Null(((IValidation)validation).CreateGenerator());
        Assert.Empty(((IValidation)validation).Parameters);
    }
}
