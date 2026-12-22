using System.Text;
using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>Hello, world! on one line</em>, with the core mod, on its reference build (<c>ReferenceBuilds/hello-one-line</c>):
/// the build of <em>Assembly</em>, LEDs included, with the 8×1 LCD beside the breadboards and the potentiometer that sets
/// its contrast, its EEPROM holding the program the explanation ends on at 10 Hz. The listings are read from the
/// explanation, put together as its steps say, assembled and run, so what the text announces is what happens.
/// </summary>
public sealed class HelloOneLineTests : IDisposable
{
    private const string TechId = "core.hello-one-line", ReferenceCareer = "hello-one-line", Changed = "changed", Assembler = "assembler";
    private const int Button = 6, Clock = 4, Rom = 90, Lcd = 600, Pot = 601;
    private const long Millisecond = 1_000_000, ReleasedAt = 500 * Millisecond;
    private const string Text = "Hello, world!", InPlace = "loop:\n  jmp loop\n";

    /// <summary>The explanation's listings, in its order.</summary>
    private const int Symbols = 0, FunctionSet = 1, Character = 2, FirstProgram = 3, Clear = 4, Scroll = 5, ScrollAndWait = 6;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly DataFolder _data;

    public HelloOneLineTests() => _data = new DataFolder(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private static TechData Tech => CoreMod.Loaded.Techs.Techs.Single(tech => tech.Id == TechId);

    private static RecordId ScrollingRecord => new(Tech.SuccessConditions[0].ValidationKey, "work-units-per-second");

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
        var cost = added.Sum(part => CoreMod.Loaded.Parts.TryGet(part, out var registered) ? registered.Data.Price.Cents : throw new InvalidOperationException(part));
        Assert.Equal(1175, cost);
        Assert.True(cost <= Tech.Money.Cents);
        foreach (var language in new[] { "en", "fr" })
            Assert.Matches("15 (wires|fils)", File.ReadAllText(ExplanationFile(language)));
    }

    [Fact]
    public void The_explanation_gives_the_same_listings_in_English_and_in_French()
    {
        var english = Listings("en");
        var french = Listings("fr");

        Assert.Equal(7, english.Count);
        Assert.Equal(english.Select(WithoutComments), french.Select(WithoutComments));
        // The pieces explained one by one are those of the whole program that follows.
        foreach (var piece in new[] { Symbols, FunctionSet, Character })
            Assert.Contains(english[piece], english[FirstProgram], StringComparison.Ordinal);
    }

    [Fact]
    public void The_reference_build_s_EEPROM_holds_the_program_the_explanation_ends_on_at_10_Hz()
    {
        CopyReference(Changed);
        var build = _data.LoadCareer(Changed, CoreMod.Loaded.Parts).MainWorkbench.Build;

        var source = build.Source(Rom);
        Assert.NotNull(source);
        Assert.False(source.IsOutOfDate);
        Assert.Equal(ScrollingProgram(), source.Text);
        Assert.Equal(Assemble(ScrollingProgram()), build.Content(Rom).ToArray());
    }

    [Fact]
    public void Before_any_program_for_the_LCD_the_knob_brings_dark_rectangles_and_back_from_them_the_contrast_is_readable()
    {
        CopyReference(Changed);
        var career = _data.LoadCareer(Changed, CoreMod.Loaded.Parts);
        var readable = career.MainWorkbench.Build.Controls.Single(control => control.Key.PartId == Pot).Value;
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        double ContrastAt(int angle)
        {
            loop.Send(new SetControl(10 + angle, Pot, "angle", angle));
            return Contrast(Slice(loop, clock));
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
        var program = Listings("en")[FirstProgram];
        var screens = Run(program, seconds: 40, resetAgainAt: 20).Screens;

        Assert.Equal(["", "H", "HH"], screens.Select(screen => screen.Text));
        Assert.InRange(SecondsAfterReset(screens[1]), 11, 12.5);
    }

    [Fact]
    public void With_the_clear_a_reset_shows_a_single_H()
    {
        var screens = Run(WithClear(Listings("en")[FirstProgram]), seconds: 40, resetAgainAt: 20).Screens;

        Assert.Equal(["", "H", "", "H"], screens.Select(screen => screen.Text));
        Assert.InRange(SecondsAfterReset(screens[1]), 13, 15);
    }

    [Fact]
    public void The_whole_message_stops_at_Hello_w_and_does_not_succeed()
    {
        var (screens, events, career) = Run(MessageProgram(), seconds: 60);

        Assert.Equal(["", "H", "He", "Hel", "Hell", "Hello", "Hello,", "Hello, w"], screens.Select(screen => screen.Text));
        Assert.Empty(events.OfType<TechSucceeded>());
        Assert.False(career.RecordsOf(TechId).ContainsKey(ScrollingRecord));
    }

    [Fact]
    public void At_10_Hz_the_reference_build_scrolls_one_cell_every_1_5_seconds_succeeds_at_the_fifth_shift_and_loops_after_90_empty_seconds()
    {
        var (screens, events, career) = Run(null, seconds: 180);

        var succeeded = Assert.Single(events.OfType<TechSucceeded>());
        Assert.Equal(new TechSucceeded(TechId, "core.tech.hello-one-line"), succeeded);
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
        var (screens, events, career) = Run(null, seconds: 20, fastClock: true, ask: true);

        var first = screens.FindIndex(screen => screen.Text == "Hello, w");
        Assert.InRange((screens[first + 1].Time - screens[0].Time) / 1e9, 0.7, 1.7);
        Assert.InRange((screens[first + 5].Time - screens[first + 1].Time) / 1e6 / 4, 28, 32);
        Assert.Empty(events.OfType<TechSucceeded>());
        Assert.False(career.RecordsOf(TechId).ContainsKey(ScrollingRecord));
        var seen = Assert.Single(Assert.Single(events.OfType<HintGiven>()).Seen);
        Assert.Equal(new Gap("core.scrolling-message.gap.duration", 250, 30), seen.LastGap);
    }

    [Fact]
    public void At_500_Hz_the_loop_with_a_wait_keeps_each_window_about_half_a_second_and_succeeds()
    {
        var program = ScrollingProgram().Replace(Loop(Listings("en")[Scroll]), Listings("en")[ScrollAndWait], StringComparison.Ordinal);
        Assert.Contains("ldx #50", program, StringComparison.Ordinal);

        var (screens, events, career) = Run(program, seconds: 10, fastClock: true);

        Assert.Equal(TechId, Assert.Single(events.OfType<TechSucceeded>()).TechId);
        Assert.True(career.RecordsOf(TechId)[ScrollingRecord] > 0);
        var first = screens.FindIndex(screen => screen.Text == "Hello, w");
        for (var shift = 2; shift < 13; shift++)
            Assert.InRange((screens[first + shift].Time - screens[first + shift - 1].Time) / 1e6, 525, 540);
    }

    // The programs of the explanation, put together as its steps say.

    /// <summary>Step 9: the clear, right after the entry mode, which is right before the first character.</summary>
    private static string WithClear(string program)
    {
        var listings = Listings("en");
        return Replaced(program, listings[Character], listings[Clear] + "\n" + listings[Character]);
    }

    /// <summary>Step 10: the block that sends <c>"H"</c>, copied for each character, only the character changed.</summary>
    private static string MessageProgram()
    {
        var block = Listings("en")[Character];
        return Replaced(WithClear(Listings("en")[FirstProgram]), block,
            string.Join("\n", Text.Select(character => Replaced(block, "\"H\"", $"\"{character}\""))));
    }

    /// <summary>Step 12: the loop in place replaced by the one that scrolls.</summary>
    private static string ScrollingProgram() => Replaced(MessageProgram(), InPlace, Listings("en")[Scroll]);

    /// <summary>The loop of a listing, from its label.</summary>
    private static string Loop(string listing) => listing[listing.IndexOf("scroll:", StringComparison.Ordinal)..];

    private static string Replaced(string text, string old, string with)
    {
        Assert.Equal(2, text.Split(old).Length);
        return text.Replace(old, with, StringComparison.Ordinal);
    }

    private static string WithoutComments(string listing) =>
        string.Join("\n", listing.Split('\n').Select(line => line.Split(';')[0].TrimEnd()));

    private static string ExplanationFile(string language) =>
        Path.Combine(CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder, "lang", language, "techs", TechId + ".md");

    /// <summary>The code of the explanation in a language, each listing ending with a line feed.</summary>
    private static List<string> Listings(string language)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder);
        localizer.Language = language;
        var document = TechExplanations.Load(CoreMod.Loaded, localizer).Document(TechId)!;
        return [.. document.Blocks.OfType<CodeListing>().Select(listing => listing.Code.ReplaceLineEndings("\n").TrimEnd('\n') + "\n")];
    }

    /// <summary>The image the Editor assembles a source into, for the processor of the reference build.</summary>
    private byte[] Assemble(string source)
    {
        CopyReference(Assembler);
        var career = _data.LoadCareer(Assembler, CoreMod.Loaded.Parts);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);
        loop.Send(new SetEditorSource(1, source));
        loop.Send(new AssembleEditorSource(2));
        loop.RunSlice();
        while (loop.TryTakeEvent(out var gameEvent))
        {
            if (gameEvent is SourceAssembled assembled)
            {
                Assert.True(assembled.Succeeded, string.Join("; ", assembled.Errors.Select(error => $"{error.Line}:{error.Column} {error.Key}")));
                return career.Editor.Bytes.ToArray();
            }
        }
        throw new InvalidOperationException("The assembler gave no answer.");
    }

    // The build, run.

    /// <summary>What the screen came to show, trailing spaces left out, and when, in simulated nanoseconds.</summary>
    private sealed record Screen(string Text, long Time);

    private static double SecondsAfterReset(Screen screen) => (screen.Time - ReleasedAt) / 1e9;

    /// <summary>
    /// Runs the reference build, its EEPROM holding the program given, or its own: power on with the seed 42, the reset
    /// pressed from 200 to 500 ms, and again for 300 ms at the second given. Gives each screen the display showed once
    /// readable, the events and the career.
    /// </summary>
    private (List<Screen> Screens, List<GameEvent> Events, Career Career) Run(
        string? program, int seconds, int resetAgainAt = -1, bool fastClock = false, bool ask = false)
    {
        CopyReference(Changed, program, fastClock);
        var career = _data.LoadCareer(Changed, CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        var screens = new List<Screen>();
        var events = new List<GameEvent>();
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        long simulated = 0;
        while (simulated < seconds * 1000 * Millisecond)
        {
            var pressed = simulated - (resetAgainAt > 0 && simulated >= resetAgainAt * 1000 * Millisecond ? resetAgainAt * 1000 * Millisecond : 0);
            if (pressed == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (pressed == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            var snapshot = Slice(loop, clock);
            simulated = snapshot.SimulatedTime;
            if (IsOn(snapshot) && (screens.Count == 0 || screens[^1].Text != Shown(snapshot)))
                screens.Add(new Screen(Shown(snapshot), simulated));
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }
        if (ask)
        {
            loop.Send(new AskHint(10, TechId));
            Slice(loop, clock);
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }

        Assert.Empty(events.OfType<Rejected>());
        // Before the reset the processor and the 65C22 hold noise, and may well fight over the data bus.
        Assert.DoesNotContain(events.OfType<ShortCircuit>(), shortCircuit => shortCircuit.Time >= ReleasedAt);
        Assert.Empty(events.OfType<PartBurntOut>());
        Assert.Empty(events.OfType<PartExceptionThrown>());
        return (screens, events, career);
    }

    private static Snapshot Slice(LogicLoop loop, HandClock clock)
    {
        clock.Advance(TimeSpan.FromMilliseconds(4));
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return snapshot;
    }

    private static ReadOnlySpan<double> Reading(Snapshot snapshot, string field, int length)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.lcd-8x1", out var lcd));
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Lcd);
        return snapshot.Readings.Slice(part.ReadingOffset + lcd.Data.Reading!.Offset(field), length);
    }

    private static string Shown(Snapshot snapshot)
    {
        var text = new StringBuilder();
        foreach (var code in Reading(snapshot, "chars", 8))
            text.Append((char)code);
        return text.ToString().TrimEnd();
    }

    private static bool IsOn(Snapshot snapshot) => Reading(snapshot, "on", 1)[0] >= 1;

    private static double Contrast(Snapshot snapshot) => Reading(snapshot, "contrast", 1)[0];

    private static string Reference(string career, params string[] file) =>
        Path.Combine([AppContext.BaseDirectory, "ReferenceBuilds", career, .. file]);

    /// <summary>The parts and wires of a reference build, by id.</summary>
    private static Dictionary<int, string> Placed(string career)
    {
        var workbench = JsonNode.Parse(File.ReadAllText(Reference(career, "workbenches", "main.json")))!;
        return workbench["parts"]!.AsArray().Concat(workbench["wires"]!.AsArray()).ToDictionary(part => (int)part!["id"]!, part => (string)part!["part"]!);
    }

    /// <summary>Copies the reference build into the data folder under an id, its EEPROM's program and its clock module's grade changed as given.</summary>
    private void CopyReference(string careerId, string? program = null, bool fastClock = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_data.WorkbenchFile(careerId, "main"))!);
        File.Copy(Reference(ReferenceCareer, "career.json"), _data.CareerFile(careerId), overwrite: true);
        var workbench = JsonNode.Parse(File.ReadAllText(Reference(ReferenceCareer, "workbenches", "main.json")))!.AsObject();
        JsonNode Part(int id) => workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == id)!;
        if (program is not null)
        {
            Part(Rom)["content"] = Convert.ToBase64String(Assemble(program));
            Part(Rom)["source"] = program;
        }
        if (fastClock)
        {
            Part(Clock)["grade"] = "fast";
            workbench["controls"]!.AsArray().Single(control => (int)control!["part"]! == Clock && (string)control["control"]! == "frequency")!["value"] = 8;
        }
        File.WriteAllText(_data.WorkbenchFile(careerId, "main"), workbench.ToJsonString());
    }

    /// <summary>A real clock moved by hand.</summary>
    private sealed class HandClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_ticks);

        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }
}
