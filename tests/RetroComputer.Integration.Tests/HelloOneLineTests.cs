using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>Hello, world! on one line</em>, with the core mod, on its reference build (<c>ReferenceBuilds/hello-one-line</c>):
/// the build of <em>Assembly</em>, LEDs included, with the 8×1 LCD beside the breadboards and the potentiometer that sets
/// its contrast, its EEPROM holding the program the explanation ends on at 10 Hz. The listings are read from the
/// explanation, put together as its steps say, assembled and run, so what the text announces is what happens.
/// </summary>
public sealed class HelloOneLineTests : IDisposable
{
    private const string TechId = "core.hello-one-line", ReferenceCareer = "hello-one-line";
    private const string Text = "Hello, world!", InPlace = "loop:\n  jmp loop\n";

    /// <summary>The explanation's listings, in its order.</summary>
    private const int Symbols = 0, FunctionSet = 1, Character = 2, FirstProgram = 3, Clear = 4, Scroll = 5, ScrollAndWait = 6;

    private readonly LcdTechBench _bench = new(TechId, ReferenceCareer, LcdOnTheBuild.Eight1);

    public void Dispose() => _bench.Dispose();

    private TechData Tech => _bench.Tech;

    private RecordId ScrollingRecord => new(Tech.SuccessConditions[0].ValidationKey, "work-units-per-second");

    private static readonly TechUnlocked TwoLinesUnlocked =
        new("core.hello-two-lines", "core.tech.hello-two-lines", new TechSucceeded(TechId, "core.tech.hello-one-line"));

    [Fact]
    public void It_unlocks_once_Assembly_succeeded_pays_15_and_puts_the_LCD_and_the_potentiometer_on_sale_at_once()
    {
        Assert.Equal([new SucceededTech("core.assembly")], Tech.UnlockConditions);
        Assert.Equal(new Money(1500), Tech.Money);
        Assert.Empty(Tech.Panels);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        var condition = Assert.Single(Tech.SuccessConditions);
        Assert.Equal(("core.scrolling-message", "work-units-per-second", 0d), (condition.ValidationId, condition.Metric, condition.Threshold));
        Assert.Equal("""core.scrolling-message{message="Hello, world!"}""", condition.ValidationKey);
        Assert.Equal([new PartToPlace("core.lcd-8x1", 1), new PartToPlace("core.potentiometer-10k", 1)], Tech.PartsToPlace);
        Assert.Equal(
            [new UnlockedPart("core.lcd-8x1", null, SaleMoment.Unlock), new UnlockedPart("core.potentiometer-10k", null, SaleMoment.Unlock)],
            Tech.UnlockedParts);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.hello-one-line.hint.{hint}"), Tech.Hints);
    }

    [Fact]
    public void The_reference_build_adds_the_parts_to_place_and_15_wires_to_Assembly_s_which_the_money_covers()
    {
        var before = Placed("assembly");
        var after = Placed(ReferenceCareer);

        var added = after.Where(part => !before.ContainsKey(part.Key)).Select(part => part.Value).ToList();

        Assert.Empty(before.Keys.Except(after.Keys));
        Assert.Equal(15, added.Count(part => part == "core.wire"));
        Assert.Equal(["core.lcd-8x1", "core.potentiometer-10k"], added.Where(part => part != "core.wire").Order(StringComparer.Ordinal));
        var cost = Cost(added);
        Assert.Equal(1175, cost);
        Assert.True(cost <= Tech.Money.Cents);
        foreach (var language in new[] { "en", "fr" })
            Assert.Matches("15 (wires|fils)", File.ReadAllText(_bench.ExplanationFile(language)));
    }

    [Fact]
    public void The_explanation_gives_the_same_listings_in_English_and_in_French()
    {
        var english = _bench.Listings("en");
        var french = _bench.Listings("fr");

        Assert.Equal(7, english.Count);
        Assert.Equal(english.Select(WithoutComments), french.Select(WithoutComments));
        // The pieces explained one by one are those of the whole program that follows.
        foreach (var piece in new[] { Symbols, FunctionSet, Character })
            Assert.Contains(english[piece], english[FirstProgram], StringComparison.Ordinal);
    }

    [Fact]
    public void The_reference_build_s_EEPROM_holds_the_program_the_explanation_ends_on_at_10_Hz()
    {
        var build = _bench.Load().MainWorkbench.Build;

        var source = build.Source(Rom);
        Assert.NotNull(source);
        Assert.False(source.IsOutOfDate);
        Assert.Equal(ScrollingProgram(), source.Text);
        Assert.Equal(_bench.Assemble(ScrollingProgram()), build.Content(Rom).ToArray());
    }

    [Fact]
    public void Before_any_program_for_the_LCD_the_knob_brings_dark_rectangles_and_back_from_them_the_contrast_is_readable()
    {
        var career = _bench.Load();
        var readable = career.MainWorkbench.Build.Controls.Single(control => control.Key.PartId == Pot).Value;
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        double ContrastAt(int angle)
        {
            loop.Send(new SetControl(10 + angle, Pot, "angle", angle));
            return LcdOnTheBuild.Eight1.Contrast(Slice(loop, clock));
        }

        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();

        Assert.True(ContrastAt(140) < 3.8);
        Assert.Equal(5.0, ContrastAt(0), 2);
        Assert.InRange(ContrastAt(readable), 4.2, 4.6);
    }

    [Fact]
    public void The_first_program_shows_H_about_12_seconds_after_the_reset_and_HH_after_another_reset()
    {
        var program = _bench.Listings("en")[FirstProgram];
        var screens = _bench.Run(program, seconds: 40, resetAgainAt: 20).Screens;

        Assert.Equal(["", "H", "HH"], screens.Select(screen => screen.Text));
        Assert.InRange(SecondsAfterReset(screens[1]), 11, 12.5);
    }

    [Fact]
    public void With_the_clear_a_reset_shows_a_single_H()
    {
        var screens = _bench.Run(WithClear(_bench.Listings("en")[FirstProgram]), seconds: 40, resetAgainAt: 20).Screens;

        Assert.Equal(["", "H", "", "H"], screens.Select(screen => screen.Text));
        Assert.InRange(SecondsAfterReset(screens[1]), 13, 15);
    }

    [Fact]
    public void The_whole_message_stops_at_Hello_w_and_does_not_succeed()
    {
        var (screens, events, career) = _bench.Run(MessageProgram(), seconds: 60);

        Assert.Equal(["", "H", "He", "Hel", "Hell", "Hello", "Hello,", "Hello, w"], screens.Select(screen => screen.Text));
        Assert.Empty(events.OfType<TechUnlocked>());
        Assert.False(career.RecordsOf(TechId).ContainsKey(ScrollingRecord));
    }

    [Fact]
    public void At_10_Hz_the_reference_build_scrolls_one_cell_every_1_5_seconds_succeeds_at_the_fifth_shift_and_loops_after_90_empty_seconds()
    {
        var (screens, events, career) = _bench.Run(null, seconds: 180);

        // Told with the tech it unlocks.
        Assert.Equal([TwoLinesUnlocked], events.OfType<TechUnlocked>());
        Assert.Empty(events.OfType<TechSucceeded>());
        Assert.True(career.RecordsOf(TechId)[ScrollingRecord] > 0);

        var first = screens.FindIndex(screen => screen.Text == "Hello, w");
        // The first shift comes a block after the last character's; every other one 15 cycles after the one before.
        var windows = screens.Skip(first).Take(13).ToList();
        Assert.Equal(Enumerable.Range(0, 13).Select(shift => Text[shift..Math.Min(shift + 8, Text.Length)].TrimEnd()), windows.Select(screen => screen.Text));
        for (var shift = 2; shift < windows.Count; shift++)
            Assert.Equal(1.5, (windows[shift].Time - windows[shift - 1].Time) / 1e9, 2);
        Assert.InRange(SecondsAfterReset(windows[1]), 44, 46);
        Assert.InRange(SecondsAfterReset(windows[5]), 50, 52);

        var empty = screens[first + 13];
        var back = screens[first + 14];
        Assert.Equal(("", "       H"), (empty.Text, back.Text));
        Assert.Equal(90, (back.Time - empty.Time) / 1e9, 1);
    }

    [Fact]
    public void At_500_Hz_the_loop_without_a_wait_shifts_every_30_ms_and_the_judge_breaks_on_the_time_the_window_stayed()
    {
        var (screens, events, career) = _bench.Run(null, seconds: 20, fastClock: true, ask: true);

        var first = screens.FindIndex(screen => screen.Text == "Hello, w");
        Assert.InRange((screens[first + 1].Time - screens[0].Time) / 1e9, 0.7, 1.7);
        Assert.InRange((screens[first + 5].Time - screens[first + 1].Time) / 1e6 / 4, 28, 32);
        Assert.Empty(events.OfType<TechUnlocked>());
        Assert.False(career.RecordsOf(TechId).ContainsKey(ScrollingRecord));
        var seen = Assert.Single(Assert.Single(events.OfType<HintGiven>()).Seen);
        Assert.Equal(new Gap("core.scrolling-message.gap.duration", 250, 30), seen.LastGap);
    }

    [Fact]
    public void At_500_Hz_the_loop_with_a_wait_keeps_each_window_about_half_a_second_and_succeeds()
    {
        var program = ScrollingProgram().Replace(Loop(_bench.Listings("en")[Scroll]), _bench.Listings("en")[ScrollAndWait], StringComparison.Ordinal);
        Assert.Contains("ldx #50", program, StringComparison.Ordinal);

        var (screens, events, career) = _bench.Run(program, seconds: 10, fastClock: true);

        Assert.Equal([TwoLinesUnlocked], events.OfType<TechUnlocked>());
        Assert.True(career.RecordsOf(TechId)[ScrollingRecord] > 0);
        var first = screens.FindIndex(screen => screen.Text == "Hello, w");
        for (var shift = 2; shift < 13; shift++)
            Assert.InRange((screens[first + shift].Time - screens[first + shift - 1].Time) / 1e6, 525, 540);
    }

    // The programs of the explanation, put together as its steps say.

    /// <summary>Step 9: the clear, right after the entry mode, which is right before the first character.</summary>
    private string WithClear(string program)
    {
        var listings = _bench.Listings("en");
        return Replaced(program, listings[Character], listings[Clear] + "\n" + listings[Character]);
    }

    /// <summary>Step 10: the block that sends <c>"H"</c>, copied for each character, only the character changed.</summary>
    private string MessageProgram()
    {
        var block = _bench.Listings("en")[Character];
        return Replaced(WithClear(_bench.Listings("en")[FirstProgram]), block,
            string.Join("\n", Text.Select(character => Replaced(block, "\"H\"", $"\"{character}\""))));
    }

    /// <summary>Step 12: the loop in place replaced by the one that scrolls.</summary>
    private string ScrollingProgram() => Replaced(MessageProgram(), InPlace, _bench.Listings("en")[Scroll]);

    /// <summary>The loop of a listing, from its label.</summary>
    private static string Loop(string listing) => listing[listing.IndexOf("scroll:", StringComparison.Ordinal)..];
}
