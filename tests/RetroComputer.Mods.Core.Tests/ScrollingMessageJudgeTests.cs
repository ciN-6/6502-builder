using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judge of the Scrolling message validation, reading an LCD reading written by hand: the first window opens a trial,
/// each shift to the left after 250 ms is a work unit, and anything else breaks it.
/// </summary>
public sealed class ScrollingMessageJudgeTests
{
    private const string Message = "Hello, world!";
    private static readonly string[] Windows = ["Hello, w", "ello, wo", "llo, wor", "lo, worl", "o, world", ", world!"];

    private static IValidation Validation(string message = Message) =>
        ValidationTestBench.Configure(new ScrollingMessageValidation(), ("message", message));

    [Fact]
    public void The_trial_is_the_message_less_the_screen_s_width_and_the_metric_is_work_units_per_second()
    {
        var validation = Validation();

        Assert.Equal(5, validation.TrialLength);
        Assert.Equal(10, Validation("Hello, world! Bye!").TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
        Assert.Equal(Lcd8x1.Data.Id, validation.InterfacePart);
        Assert.False(validation.ReadsEveryCopy);
    }

    [Fact]
    public void The_first_window_on_a_readable_screen_opens_a_trial_and_each_shift_to_the_left_is_a_work_unit_to_the_last_window()
    {
        var screen = new Screen();

        foreach (var window in Windows)
            screen.Show(window);

        Assert.Equal(["start", "unit", "unit", "unit", "unit", "unit"], screen.Said);
    }

    [Fact]
    public void Another_first_window_opens_nothing()
    {
        var screen = new Screen();

        screen.Show("ello, wo");
        screen.Show("llo, wor");
        screen.Show("        ");

        Assert.Empty(screen.Said);
    }

    [Fact]
    public void A_shift_to_the_right_breaks_the_trial()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);
        screen.Show(Windows[1]);

        screen.Show(Windows[0]);

        // The window it left is the first again: the trial breaks, and the first window opens a new one.
        Assert.Equal(["start", "unit", $"break {ScrollingMessageJudge.CharacterGap} {(int)'l'} {(int)'H'}", "start"], screen.Said);
    }

    [Fact]
    public void A_skipped_cell_breaks_the_trial()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);

        screen.Show(Windows[2]);

        Assert.Equal(["start", $"break {ScrollingMessageJudge.CharacterGap} {(int)'e'} {(int)'l'}"], screen.Said);
    }

    [Fact]
    public void Other_content_breaks_the_trial_and_says_the_first_character_that_differs()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);

        screen.Show("ello, xo");

        Assert.Equal(["start", $"break {ScrollingMessageJudge.CharacterGap} {(int)'w'} {(int)'x'}"], screen.Said);
    }

    [Fact]
    public void A_cleared_screen_breaks_the_trial_with_the_space_seen()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);

        screen.Show("        ");

        Assert.Equal(["start", $"break {ScrollingMessageJudge.CharacterGap} {(int)'e'} {(int)' '}"], screen.Said);
    }

    [Fact]
    public void After_a_break_nothing_counts_until_the_first_window_shows_again()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);
        screen.Show("ello, xo");

        screen.Show(Windows[1]);
        screen.Show(Windows[2]);
        screen.Show(Windows[0]);
        screen.Show(Windows[1]);

        Assert.Equal(["start", $"break {ScrollingMessageJudge.CharacterGap} {(int)'w'} {(int)'x'}", "start", "unit"], screen.Said);
    }

    [Fact]
    public void A_window_left_after_249_ms_breaks_the_trial_and_after_250_ms_counts()
    {
        var quick = new Screen();
        quick.Show(Windows[0]);
        quick.Show(Windows[1], afterMilliseconds: 249);

        var slow = new Screen();
        slow.Show(Windows[0]);
        slow.Show(Windows[1], afterMilliseconds: 250);

        Assert.Equal(["start", $"break {ScrollingMessageJudge.DurationGap} 250 249"], quick.Said);
        Assert.Equal(["start", "unit"], slow.Said);
    }

    [Fact]
    public void The_last_window_counts_as_soon_as_it_shows_and_the_trial_is_then_complete()
    {
        var screen = new Screen();
        foreach (var window in Windows)
            screen.Show(window);

        // Whatever follows, even straight away, breaks nothing: the trial is over.
        screen.Show("        ", afterMilliseconds: 1);

        Assert.Equal(["start", "unit", "unit", "unit", "unit", "unit"], screen.Said);
    }

    [Fact]
    public void The_message_loops_back_to_a_new_trial_when_the_first_window_returns()
    {
        var screen = new Screen();
        foreach (var window in Windows)
            screen.Show(window);

        screen.Show(Windows[0]);
        screen.Show(Windows[1]);

        Assert.Equal(["start", "unit", "unit", "unit", "unit", "unit", "start", "unit"], screen.Said);
    }

    [Theory]
    [InlineData(4.1, false)]
    [InlineData(4.2, true)]
    [InlineData(4.4, true)]
    [InlineData(4.6, true)]
    [InlineData(4.7, false)]
    [InlineData(0, false)]
    public void The_screen_is_readable_from_4_2_to_4_6_volts_of_contrast(double contrast, bool readable)
    {
        var screen = new Screen { Contrast = contrast };

        screen.Show(Windows[0]);

        Assert.Equal(readable ? ["start"] : [], screen.Said);
    }

    [Fact]
    public void A_display_that_is_off_is_not_readable()
    {
        var screen = new Screen { On = false };

        screen.Show(Windows[0]);

        Assert.Empty(screen.Said);
    }

    [Theory]
    [InlineData(3.0)]
    [InlineData(5.0)]
    public void Turning_the_screen_out_of_the_readable_range_breaks_the_trial_and_coming_back_does_not_resume_it_in_the_middle(double outOfRange)
    {
        var screen = new Screen();
        screen.Show(Windows[0]);
        screen.Show(Windows[1]);

        screen.Contrast = outOfRange;
        screen.Show(Windows[1]);
        screen.Contrast = 4.4;
        screen.Show(Windows[1]);
        screen.Show(Windows[2]);
        screen.Show(Windows[3]);

        Assert.Equal(["start", "unit", $"break {ScrollingMessageJudge.UnreadableGap} 1 0"], screen.Said);
    }

    [Fact]
    public void Coming_back_in_the_readable_range_on_the_first_window_opens_a_new_trial()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);
        screen.Contrast = 3.0;
        screen.Show(Windows[0]);

        screen.Contrast = 4.4;
        screen.Show(Windows[0]);
        screen.Show(Windows[1]);

        Assert.Equal(["start", $"break {ScrollingMessageJudge.UnreadableGap} 1 0", "start", "unit"], screen.Said);
    }

    [Fact]
    public void The_cursor_and_what_else_the_reading_says_do_not_count()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);

        screen.Reading[Lcd8x1.Reading.Offset("cursor")] = 3;
        screen.Reading[Lcd8x1.Reading.Offset("cursor") + 1] = 1;
        screen.Observe();
        screen.Show(Windows[1]);

        Assert.Equal(["start", "unit"], screen.Said);
    }

    [Fact]
    public void A_new_judge_forgets_the_window_before_it()
    {
        var screen = new Screen();
        screen.Show(Windows[0]);
        screen.Show(Windows[1]);

        screen.Begin();
        screen.Show(Windows[2]);

        Assert.Equal(["start", "unit"], screen.Said);
    }

    [Theory]
    [InlineData("Hello, w", "too short")]
    [InlineData("", "too short")]
    [InlineData("Hello,\nworld!", "cannot show")]
    [InlineData("Hello, wörld!", "cannot show")]
    [InlineData("Hello \\ world", "cannot show")]
    [InlineData("aaaaaaaaaaaa", "would not change")]
    public void A_message_too_short_or_that_the_screen_cannot_show_is_refused(string message, string reason)
    {
        var error = Assert.Throws<ArgumentException>(() => Validation(message));

        Assert.Contains("scrolling-message", error.Message, StringComparison.Ordinal);
        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_message_of_nine_characters_has_one_shift()
    {
        Assert.Equal(1, Validation("Hello, wo").TrialLength);
    }

    [Fact]
    public void The_message_parameter_is_needed_and_no_other_is_known()
    {
        var validation = new ScrollingMessageValidation();

        Assert.Equal(["message"], validation.Parameters);
        Assert.Throws<ArgumentException>(() => ValidationTestBench.Configure(validation));
        Assert.Throws<ArgumentException>(() => ValidationTestBench.Configure(validation, ("message", Message), ("speed", "1")));
    }

    /// <summary>An LCD reading the test writes by hand, at 4.4 V of contrast and on, and the judge reading it.</summary>
    private sealed class Screen : IJudgeContext
    {
        private readonly IJudge _judge = Validation().CreateJudge();

        public Screen() => Begin();

        public List<string> Said { get; } = [];

        public double[] Reading { get; } = new double[Lcd8x1.Reading.Size];

        public double Contrast
        {
            get => Reading[Lcd8x1.Reading.Offset("contrast")];
            set => Reading[Lcd8x1.Reading.Offset("contrast")] = value;
        }

        public bool On
        {
            get => Reading[Lcd8x1.Reading.Offset("on")] == 1;
            set => Reading[Lcd8x1.Reading.Offset("on")] = value ? 1 : 0;
        }

        public long Now { get; private set; }

        ReadOnlySpan<double> IInterfacePart.Reading => Reading;

        public void Begin()
        {
            Contrast = 4.4;
            On = true;
            _judge.Begin(this);
        }

        public NetValue Read(int pin) => NetValue.Z;

        public void StartTrial() => Said.Add("start");

        public void WorkUnit() => Said.Add("unit");

        public void Break(in Gap gap) => Said.Add($"break {gap.Key} {gap.Expected} {gap.Received}");

        public void Show(string window, long afterMilliseconds = 300)
        {
            Now += afterMilliseconds * 1_000_000;
            for (var cell = 0; cell < 8; cell++)
                Reading[Lcd8x1.Reading.Offset("chars") + cell] = window[cell];
            Observe();
        }

        public void Observe() => _judge.Observe(this);
    }
}
