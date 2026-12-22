using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judge of the Rotation validation, reading LEDs the test lights by hand: from <c>$50</c>, each step of a
/// <c>ror</c> through the carry is a work unit, the carry a hidden ninth position fixed at the first step, whichever way
/// along the LEDs are read; a step skipped, a step the other way or a wrong pattern breaks the trial.
/// </summary>
public sealed class RotationJudgeTests
{
    /// <summary>One turn from <c>$50</c> with the carry clear: nine steps, two LEDs lit and the carry dark between them.</summary>
    private static readonly int[] TurnCarryClear = [0x28, 0x14, 0x0A, 0x05, 0x02, 0x81, 0x40, 0xA0, 0x50];

    /// <summary>One turn from <c>$50</c> with the carry set: the carry is a third lit position.</summary>
    private static readonly int[] TurnCarrySet = [0xA8, 0x54, 0x2A, 0x15, 0x0A, 0x85, 0x42, 0xA1, 0x50];

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Each_step_of_two_full_turns_from_50_is_a_work_unit_whatever_the_carry_and_whichever_way_along_the_LEDs_are_read(
        bool carrySet, bool reversed)
    {
        var leds = new Leds(8, reversed);
        var turn = carrySet ? TurnCarrySet : TurnCarryClear;

        leds.Show(0x00);
        leds.Show(0x50);
        foreach (var pattern in turn.Concat(turn))
            leds.Show(pattern);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 18)], leds.Said);
    }

    [Fact]
    public void Patterns_before_50_count_for_nothing()
    {
        var leds = new Leds(8);

        leds.Show(0x00);
        leds.Show(0x28);
        leds.Show(0x14);
        leds.Show(0x55);

        Assert.Empty(leds.Said);
    }

    [Fact]
    public void A_step_skipped_breaks_the_trial()
    {
        var leds = new Leds(8);
        leds.Show(0x50);
        leds.Show(0x28);

        // $14 and $0A skipped.
        leds.Show(0x05);

        Assert.Equal(["start", "unit", $"break {RotationJudge.PatternGap} {0x14} {0x05}"], leds.Said);
    }

    [Fact]
    public void A_step_the_other_way_breaks_the_trial()
    {
        var leds = new Leds(8);
        leds.Show(0x50);
        leds.Show(0xA8);
        leds.Show(0x54);

        // A rol from $54, carry clear: $A8, the way back.
        leds.Show(0xA8);

        Assert.Equal(["start", "unit", "unit", $"break {RotationJudge.PatternGap} {0x2A} {0xA8}"], leds.Said);
    }

    [Fact]
    public void Read_the_other_way_along_the_reflection_of_a_ror_is_a_rol_and_counts_the_same()
    {
        // Wired the other way, the judge reads $0A for $50 and each ror as a rol.
        var leds = new Leds(8);
        leds.Show(0x0A);
        leds.Show(0x14);
        leds.Show(0x28);

        Assert.Equal(["start", "unit", "unit"], leds.Said);
    }

    [Fact]
    public void A_wrong_pattern_breaks_the_trial_and_a_new_one_starts_at_the_next_50()
    {
        var leds = new Leds(8);
        leds.Show(0x50);
        leds.Show(0x28);

        leds.Show(0xFF);
        leds.Show(0x50);
        leds.Show(0xA8);

        Assert.Equal(["start", "unit", $"break {RotationJudge.PatternGap} {0x14} {0xFF}", "start", "unit"], leds.Said);
    }

    [Fact]
    public void The_first_step_from_50_must_shift_it_right_whatever_comes_into_bit_7()
    {
        var leds = new Leds(8);
        leds.Show(0x50);

        leds.Show(0xA0);

        Assert.Equal(["start", $"break {RotationJudge.PatternGap} {0x28} {0xA0}"], leds.Said);
    }

    [Fact]
    public void A_pattern_already_seen_is_ignored_as_the_judge_hears_once_from_each_LED()
    {
        var leds = new Leds(8);

        leds.Show(0x50);
        leds.Observe();
        leds.Show(0x28);
        leds.Observe();
        leds.Show(0x14);

        Assert.Equal(["start", "unit", "unit"], leds.Said);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(9)]
    public void Another_count_of_LEDs_keeps_a_gap_and_never_opens_a_trial(int count)
    {
        var leds = new Leds(count);

        leds.Show(0x50);
        leds.Show(0x28);

        Assert.Equal([$"break {RotationJudge.LedCountGap} 8 {count}"], leds.Said);
    }

    [Fact]
    public void An_LED_under_1_mA_is_dark_whatever_its_levels()
    {
        var leds = new Leds(8) { Dim = true };

        leds.Show(0x50);

        Assert.Empty(leds.Said);
    }

    /// <summary>LEDs the test lights by hand, each read from its anode and cathode as the judge reads them.</summary>
    private sealed class Leds : IJudgeContext
    {
        private readonly RotationJudge _judge = new();
        private readonly bool _reversed;
        private readonly int _count;
        private int _pattern;

        public Leds(int count, bool reversed = false)
        {
            _count = count;
            _reversed = reversed;
            _judge.Begin(this);
        }

        public List<string> Said { get; } = [];

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => [];

        public int Copies => _count;

        public NetValue Read(int pin) => ReadCopy(0, pin);

        public NetValue ReadCopy(int copy, int pin)
        {
            var bit = _reversed ? _count - 1 - copy : copy;
            var lit = bit < 8 && (_pattern >> bit & 1) == 1;
            return pin == Led.Anode ? (lit ? NetValue.Strong1 : NetValue.Strong0) : NetValue.Weak0;
        }

        public double CurrentOfCopy(int copy, int element)
        {
            var bit = _reversed ? _count - 1 - copy : copy;
            var lit = bit < 8 && (_pattern >> bit & 1) == 1;
            return lit ? (Dim ? 0.0005 : 0.013) : 0;
        }

        /// <summary>Lit LEDs carry only 0.5 mA: too little to count as lit.</summary>
        public bool Dim { get; set; }

        public void StartTrial() => Said.Add("start");

        public void WorkUnit() => Said.Add("unit");

        public void Break(in Gap gap) => Said.Add($"break {gap.Key} {gap.Expected} {gap.Received}");

        public void Show(int pattern)
        {
            _pattern = pattern;
            Observe();
        }

        public void Observe()
        {
            Now += 1_000_000;
            _judge.Observe(this);
        }
    }
}
