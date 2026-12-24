using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judge of the Whole message validation, reading an 8×2 LCD reading written by hand: it opens as soon as the screen is
/// readable and shows nothing false, counts each character in its place, and breaks on a wrong one, an erased one or an
/// unreadable screen.
/// </summary>
public sealed class WholeMessageJudgeTests
{
    private const string Message = "Hello, \nworld!";

    private static IValidation Validation(string message = Message) =>
        ValidationTestBench.Configure(new WholeMessageValidation(), ("message", message));

    private static string Units(int count) => string.Join(',', Enumerable.Repeat("unit", count));

    [Fact]
    public void The_trial_is_the_characters_of_the_message_spaces_excluded_and_the_metric_is_work_units_per_second()
    {
        var validation = Validation();

        Assert.Equal(12, validation.TrialLength);
        Assert.Equal(1, Validation("A").TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
        Assert.Equal(Lcd8x2.Data.Id, validation.InterfacePart);
        Assert.Equal("core.validation.whole-message", validation.NameKey);
        Assert.False(validation.ReadsEveryCopy);
    }

    [Fact]
    public void A_blank_readable_screen_opens_the_trial_and_the_first_letter_is_one_of_twelve()
    {
        var screen = new Screen();

        screen.Set(0, 'H');

        Assert.Equal(["start", "unit"], screen.Said);
    }

    [Fact]
    public void Each_character_in_its_place_is_a_work_unit_in_the_order_the_lines_were_written()
    {
        var screen = new Screen();

        screen.Write("Hello, ", 0);
        screen.Write("world!", 8);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 12)], screen.Said);
    }

    [Fact]
    public void The_characters_count_in_any_order()
    {
        var screen = new Screen();

        foreach (var cell in new[] { 13, 0, 9, 5, 12, 2, 8, 4, 10, 1, 11, 3 })
            screen.Set(cell, Screen.Expected[cell]);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 12)], screen.Said);
    }

    [Fact]
    public void A_full_block_of_the_message_is_the_byte_FF_on_the_screen()
    {
        var screen = new Screen(validation: Validation("\u2588Hi"));

        screen.Set(0, '\u00FF');
        screen.Write("Hi", 1);

        Assert.Equal(["start", "unit", "unit", "unit"], screen.Said);
    }

    [Fact]
    public void A_space_is_not_a_work_unit_and_does_not_break_anything()
    {
        var screen = new Screen();

        screen.Set(6, ' ');
        screen.Set(7, ' ');
        screen.Set(0, 'H');

        Assert.Equal(["start", "unit"], screen.Said);
    }

    [Fact]
    public void A_wrong_character_breaks_the_trial_and_says_the_expected_one_and_the_seen_one()
    {
        var screen = new Screen();
        screen.Set(0, 'H');

        screen.Set(1, 'a');

        Assert.Equal(["start", "unit", $"break {ScrollingMessageJudge.CharacterGap} {(int)'e'} {(int)'a'}"], screen.Said);
    }

    [Fact]
    public void A_character_in_a_cell_that_should_be_empty_breaks_the_trial()
    {
        var screen = new Screen();
        screen.Set(0, 'H');

        screen.Set(7, '!');

        Assert.Equal(["start", "unit", $"break {ScrollingMessageJudge.CharacterGap} {(int)' '} {(int)'!'}"], screen.Said);
    }

    [Fact]
    public void A_character_left_where_the_second_line_should_start_at_cell_8_but_written_at_the_end_of_the_first_breaks_the_trial()
    {
        var screen = new Screen();

        screen.Write("Hello, world!", 0);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 6), $"break {ScrollingMessageJudge.CharacterGap} {(int)' '} {(int)'w'}"], screen.Said);
    }

    [Fact]
    public void A_wrong_character_before_the_trial_opens_keeps_it_closed_until_it_is_gone()
    {
        var screen = new Screen(contrast: 0);
        screen.Set(3, 'x');
        screen.Contrast = 4.4;
        screen.Observe();
        screen.Set(0, 'H');
        Assert.Empty(screen.Said);

        screen.Set(3, ' ');

        Assert.Equal(["start", "unit"], screen.Said);
    }

    [Fact]
    public void A_right_character_that_is_erased_breaks_the_trial_and_a_new_one_opens_on_what_is_left()
    {
        var screen = new Screen();
        screen.Set(0, 'H');
        screen.Set(1, 'e');

        screen.Set(0, ' ');

        Assert.Equal(["start", "unit", "unit", $"break {ScrollingMessageJudge.CharacterGap} {(int)'H'} {(int)' '}", "start", "unit"], screen.Said);
    }

    [Fact]
    public void A_cleared_screen_breaks_the_trial_and_opens_a_new_one_which_the_rewriting_completes()
    {
        var screen = new Screen();
        screen.Write("Hello, ", 0);

        screen.Clear();
        screen.Write("Hello, ", 0);
        screen.Write("world!", 8);

        Assert.Equal(
        [
            "start", .. Enumerable.Repeat("unit", 6), $"break {ScrollingMessageJudge.CharacterGap} {(int)'H'} {(int)' '}",
            "start", .. Enumerable.Repeat("unit", 12),
        ], screen.Said);
    }

    [Fact]
    public void Text_that_scrolls_away_breaks_the_trial()
    {
        var screen = new Screen();
        screen.Write("Hello, ", 0);

        screen.Write("ello, w", 0);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 6), $"break {ScrollingMessageJudge.CharacterGap} {(int)'H'} {(int)'e'}"], screen.Said);
    }

    [Fact]
    public void Once_every_character_shows_the_trial_is_complete_and_nothing_follows_while_the_screen_stays_as_it_is()
    {
        var screen = new Screen();
        screen.Write("Hello, ", 0);
        screen.Write("world!", 8);

        screen.Reading[Lcd8x2.Reading.Offset("cursor")] = 3;
        screen.Observe();
        screen.Contrast = 3.0;
        screen.Observe();
        screen.Contrast = 4.4;
        screen.Observe();

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 12)], screen.Said);
    }

    [Fact]
    public void After_a_complete_trial_the_screen_cleared_and_written_again_is_a_new_one()
    {
        var screen = new Screen();
        screen.Write("Hello, ", 0);
        screen.Write("world!", 8);

        screen.Clear();
        screen.Write("Hello, ", 0);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 12), "start", .. Enumerable.Repeat("unit", 6)], screen.Said);
    }

    [Fact]
    public void The_contrast_set_after_the_writing_opens_the_trial_and_completes_it_at_once()
    {
        var screen = new Screen(contrast: 0);
        screen.Write("Hello, ", 0);
        screen.Write("world!", 8);
        Assert.Empty(screen.Said);

        screen.Contrast = 4.4;
        screen.Observe();

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 12)], screen.Said);
        Assert.Equal(screen.Started, screen.LastUnit);
    }

    [Theory]
    [InlineData(4.1, false)]
    [InlineData(4.2, true)]
    [InlineData(4.6, true)]
    [InlineData(4.7, false)]
    public void The_screen_is_readable_from_4_2_to_4_6_volts_of_contrast(double contrast, bool readable)
    {
        var screen = new Screen(contrast);

        screen.Set(0, 'H');

        Assert.Equal(readable ? ["start", "unit"] : [], screen.Said);
    }

    [Fact]
    public void A_display_that_is_off_is_not_readable()
    {
        var screen = new Screen(on: false);

        screen.Set(0, 'H');

        Assert.Empty(screen.Said);
    }

    [Theory]
    [InlineData(3.0)]
    [InlineData(5.0)]
    public void A_screen_that_stops_being_readable_breaks_the_trial_and_turning_back_opens_a_new_one_with_what_shows(double outOfRange)
    {
        var screen = new Screen();
        screen.Write("Hello", 0);

        screen.Contrast = outOfRange;
        screen.Observe();
        screen.Contrast = 4.4;
        screen.Observe();

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 5), $"break {ScrollingMessageJudge.UnreadableGap} 1 0", "start", .. Enumerable.Repeat("unit", 5)], screen.Said);
    }

    [Fact]
    public void A_display_turned_off_while_the_trial_is_open_breaks_it()
    {
        var screen = new Screen();
        screen.Set(0, 'H');

        screen.On = false;
        screen.Observe();

        Assert.Equal(["start", "unit", $"break {ScrollingMessageJudge.UnreadableGap} 1 0"], screen.Said);
    }

    [Fact]
    public void The_cursor_and_what_else_the_reading_says_do_not_count()
    {
        var screen = new Screen();
        screen.Set(0, 'H');

        screen.Reading[Lcd8x2.Reading.Offset("cursor")] = 3;
        screen.Reading[Lcd8x2.Reading.Offset("cursor") + 1] = 1;
        screen.Observe();

        Assert.Equal(["start", "unit"], screen.Said);
    }

    [Fact]
    public void A_new_judge_forgets_what_it_counted()
    {
        var screen = new Screen();
        screen.Set(0, 'H');

        screen.Begin();

        Assert.Equal(["start", "unit", "start", "unit"], screen.Said);
    }

    [Fact]
    public void A_short_reading_such_as_the_8x1_s_is_ignored()
    {
        var judge = Validation().CreateJudge();
        var context = new ShortContext(new double[Lcd8x1.Reading.Size]);

        judge.Begin(context);
        judge.Observe(context);

        Assert.Empty(context.Said);
    }

    [Fact]
    public void A_message_of_one_line_or_of_a_second_line_alone_is_accepted()
    {
        Assert.Equal(5, Validation("Hello").TrialLength);
        Assert.Equal(3, Validation("\nabc").TrialLength);
        Assert.Equal(16, Validation("12345678\n12345678").TrialLength);
    }

    [Theory]
    [InlineData("a\nb\nc", "3 lines")]
    [InlineData("Hello, wor", "line 1")]
    [InlineData("a\nHello, wor", "line 2")]
    [InlineData("", "no character")]
    [InlineData("   \n  ", "no character")]
    [InlineData("Héllo", "cannot show")]
    [InlineData("a\\b", "cannot show")]
    [InlineData("a\r\nb", "cannot show")]
    public void A_message_of_more_than_two_lines_or_of_a_line_over_eight_characters_or_that_the_screen_cannot_show_is_refused(string message, string reason)
    {
        var error = Assert.Throws<ArgumentException>(() => Validation(message));

        Assert.Contains("whole-message", error.Message, StringComparison.Ordinal);
        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_message_parameter_is_needed_and_no_other_is_known()
    {
        var validation = new WholeMessageValidation();

        Assert.Equal(["message"], validation.Parameters);
        Assert.Throws<ArgumentException>(() => ValidationTestBench.Configure(validation));
        Assert.Throws<ArgumentException>(() => ValidationTestBench.Configure(validation, ("message", Message), ("speed", "1")));
    }

    private sealed class ShortContext(double[] reading) : IJudgeContext
    {
        public List<string> Said { get; } = [];
        public long Now => 0;
        public ReadOnlySpan<double> Reading => reading;
        public NetValue Read(int pin) => NetValue.Z;
        public void StartTrial() => Said.Add("start");
        public void WorkUnit() => Said.Add("unit");
        public void Break(in Gap gap) => Said.Add("break");
    }

    /// <summary>An 8×2 LCD reading the test writes by hand, blank, at 4.4 V of contrast and on, and the judge reading it.</summary>
    private sealed class Screen : IJudgeContext
    {
        /// <summary>The 16 cells the message expects: the first line, then the second.</summary>
        public const string Expected = "Hello,  world!  ";

        private readonly IJudge _judge;

        public Screen(double contrast = 4.4, bool on = true, IValidation? validation = null)
        {
            _judge = (validation ?? Validation()).CreateJudge();
            Begin(contrast, on);
        }

        public List<string> Said { get; } = [];

        public double[] Reading { get; } = new double[Lcd8x2.Reading.Size];

        public long Started { get; private set; }

        public long LastUnit { get; private set; }

        public double Contrast
        {
            get => Reading[Lcd8x2.Reading.Offset("contrast")];
            set => Reading[Lcd8x2.Reading.Offset("contrast")] = value;
        }

        public bool On
        {
            get => Reading[Lcd8x2.Reading.Offset("on")] == 1;
            set => Reading[Lcd8x2.Reading.Offset("on")] = value ? 1 : 0;
        }

        public long Now { get; private set; }

        ReadOnlySpan<double> IInterfacePart.Reading => Reading;

        public void Begin(double contrast = 4.4, bool on = true)
        {
            Contrast = contrast;
            On = on;
            if (!_started)
            {
                for (var cell = 0; cell < 16; cell++)
                    Reading[cell] = ' ';
                _started = true;
            }
            _judge.Begin(this);
        }

        private bool _started;

        public NetValue Read(int pin) => NetValue.Z;

        public void StartTrial()
        {
            Said.Add("start");
            Started = Now;
        }

        public void WorkUnit()
        {
            Said.Add("unit");
            LastUnit = Now;
        }

        public void Break(in Gap gap) => Said.Add($"break {gap.Key} {gap.Expected} {gap.Received}");

        public void Set(int cell, char character)
        {
            Now += 1_000_000;
            Reading[Lcd8x2.Reading.Offset("chars") + cell] = character;
            Observe();
        }

        public void Write(string text, int cell)
        {
            foreach (var character in text)
                Set(cell++, character);
        }

        public void Clear()
        {
            Now += 1_000_000;
            for (var cell = 0; cell < 16; cell++)
                Reading[cell] = ' ';
            Observe();
        }

        public void Observe() => _judge.Observe(this);
    }
}
