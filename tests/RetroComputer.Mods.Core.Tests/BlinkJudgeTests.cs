using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judge of the Blink validation, reading LEDs the test lights by hand: alternations between <c>$55</c> and
/// <c>$AA</c> count, whichever way along the LEDs are read; an LED that does not turn over, a wrong pattern or another
/// count of LEDs breaks the trial or never opens it.
/// </summary>
public sealed class BlinkJudgeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_alternation_between_55_and_AA_is_a_work_unit_whichever_way_along_the_LEDs_are_read(bool reversed)
    {
        var leds = new Leds(8, reversed);

        leds.Show(0x00);
        leds.Show(0x42);
        leds.Show(0x55);
        leds.Show(0xAA);
        leds.Show(0x55);
        leds.Show(0xAA);

        Assert.Equal(["start", "unit", "unit", "unit"], leds.Said);
    }

    [Fact]
    public void The_first_program_s_42_and_the_port_s_first_00_count_for_nothing()
    {
        var leds = new Leds(8);

        leds.Show(0x42);
        leds.Show(0x00);
        leds.Show(0x42);

        Assert.Empty(leds.Said);
    }

    [Fact]
    public void An_LED_that_does_not_turn_over_breaks_the_trial_and_a_new_one_starts_at_the_next_good_pattern()
    {
        var leds = new Leds(8);
        leds.Show(0x55);
        leds.Show(0xAA);

        leds.Show(0x54);
        leds.Show(0x55);
        leds.Show(0xAA);

        Assert.Equal(["start", "unit", $"break {BlinkJudge.PatternGap} {0x55} {0x54}", "start", "unit"], leds.Said);
    }

    [Fact]
    public void A_wrong_pattern_after_55_breaks_the_trial()
    {
        var leds = new Leds(8);
        leds.Show(0x55);

        leds.Show(0x0F);

        Assert.Equal(["start", $"break {BlinkJudge.PatternGap} {0xAA} {0x0F}"], leds.Said);
    }

    [Fact]
    public void A_wrong_alternation_never_opens_a_trial()
    {
        var leds = new Leds(8);

        for (var round = 0; round < 4; round++)
        {
            leds.Show(0x0F);
            leds.Show(0xF0);
        }

        Assert.Empty(leds.Said);
    }

    [Fact]
    public void An_LED_under_1_mA_is_dark_whatever_its_levels()
    {
        var leds = new Leds(8) { Dim = true };

        leds.Show(0x55);
        leds.Show(0xAA);

        Assert.Empty(leds.Said);
    }

    [Fact]
    public void A_pattern_already_seen_is_ignored_as_the_judge_hears_once_from_each_LED()
    {
        var leds = new Leds(8);

        leds.Show(0x55);
        leds.Observe();
        leds.Observe();
        leds.Show(0xAA);

        Assert.Equal(["start", "unit"], leds.Said);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(1)]
    public void Another_count_of_LEDs_keeps_a_gap_and_never_opens_a_trial(int count)
    {
        var leds = new Leds(count);

        leds.Show(0x55);
        leds.Show(0xAA);
        leds.Show(0x55);

        Assert.Equal([$"break {BlinkJudge.LedCountGap} 8 {count}"], leds.Said);
    }

    /// <summary>LEDs the test lights by hand, each read from its anode and cathode as the judge reads them.</summary>
    private sealed class Leds : IJudgeContext
    {
        private readonly BlinkJudge _judge = new();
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
            // A lit LED has its anode high; a dark one a low anode over the cathode's weak 0.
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
