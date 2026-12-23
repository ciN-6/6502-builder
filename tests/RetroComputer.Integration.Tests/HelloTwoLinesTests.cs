using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>Hello, world! on two lines</em>, with the core mod, on its reference build (<c>ReferenceBuilds/hello-two-lines</c>): the
/// build of <em>Hello, world! on one line</em>, LEDs included, the 8×2 LCD on the wires of the 8×1 and its backlight behind
/// 15 Ω. The program is the first tech's, changed as the steps of the explanation say with the listings read from it.
/// </summary>
public sealed class HelloTwoLinesTests : IDisposable
{
    private const string TechId = "core.hello-two-lines", ReferenceCareer = "hello-two-lines", OneLine = "hello-one-line", OneLineTech = "core.hello-one-line";
    private const int Board = 93, Programmer = 800, Resistor = 701, ToAnode = 702, FromCathode = 703;

    /// <summary>The explanation's listings, in its order.</summary>
    private const int FunctionSet = 0, SecondLine = 1, InPlace = 2;

    private readonly LcdTechBench _bench = new(TechId, ReferenceCareer, LcdOnTheBuild.Eight2);
    private readonly LcdTechBench _oneLine = new(OneLineTech, OneLine, LcdOnTheBuild.Eight1);

    public void Dispose()
    {
        _bench.Dispose();
        _oneLine.Dispose();
    }

    private TechData Tech => _bench.Tech;

    private RecordId WholeRecord => new(Tech.SuccessConditions[0].ValidationKey, "work-units-per-second");

    private static readonly TechSucceeded Succeeded = new(TechId, "core.tech.hello-two-lines");

    /// <summary>The tech is no longer the last one: its success is announced by the unlocking of <em>Subroutines and the stack</em>.</summary>
    private static readonly TechUnlocked Announced = new("core.subroutines-and-stack", "core.tech.subroutines-and-stack", Succeeded);

    [Fact]
    public void It_unlocks_once_the_message_scrolled_on_one_line_pays_10_and_puts_the_LCD_and_the_resistor_on_sale_at_once()
    {
        Assert.Equal([new SucceededTech(OneLineTech)], Tech.UnlockConditions);
        Assert.Equal(new Money(1000), Tech.Money);
        Assert.Empty(Tech.Panels);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        var condition = Assert.Single(Tech.SuccessConditions);
        Assert.Equal(("core.whole-message", "work-units-per-second", 0d), (condition.ValidationId, condition.Metric, condition.Threshold));
        Assert.Equal("""core.whole-message{message="Hello, \nworld!"}""", condition.ValidationKey);
        Assert.Equal([new PartToPlace("core.lcd-8x2", 1), new PartToPlace("core.resistor-15", 1)], Tech.PartsToPlace);
        Assert.Equal(
            [new UnlockedPart("core.lcd-8x2", null, SaleMoment.Unlock), new UnlockedPart("core.resistor-15", null, SaleMoment.Unlock)],
            Tech.UnlockedParts);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.hello-two-lines.hint.{hint}"), Tech.Hints);
    }

    [Fact]
    public void The_reference_build_swaps_the_LCDs_and_adds_the_resistor_and_2_wires_which_the_money_covers()
    {
        var before = Placed(OneLine);
        var after = Placed(ReferenceCareer);

        var added = after.Where(part => !before.ContainsKey(part.Key)).Select(part => part.Value).ToList();

        Assert.Equal([LcdOnTheBuild.Eight1.PlacedId], before.Keys.Except(after.Keys));
        Assert.Equal(["core.lcd-8x2", "core.resistor-15", "core.wire", "core.wire"], added.Order(StringComparer.Ordinal));
        Assert.Equal(820, Cost(added));
        Assert.True(Cost(added) <= Tech.Money.Cents);
        foreach (var language in new[] { "en", "fr" })
            Assert.Matches("2 (more wires|fils de plus)", File.ReadAllText(_bench.ExplanationFile(language)));
    }

    [Fact]
    public void The_explanation_gives_the_same_listings_in_English_and_in_French()
    {
        var english = _bench.Listings("en");
        var french = _bench.Listings("fr");

        Assert.Equal(3, english.Count);
        Assert.Equal(english.Select(WithoutComments), french.Select(WithoutComments));
    }

    [Fact]
    public void The_reference_build_s_EEPROM_holds_the_program_the_explanation_ends_on()
    {
        var build = _bench.Load().MainWorkbench.Build;

        var source = build.Source(Rom);
        Assert.NotNull(source);
        Assert.False(source.IsOutOfDate);
        Assert.Equal(TwoLinesProgram(), source.Text);
        Assert.Equal(_bench.Assemble(TwoLinesProgram()), build.Content(Rom).ToArray());
    }

    [Fact]
    public void The_old_program_scrolls_on_the_first_row_alone_and_does_not_succeed()
    {
        var (screens, events, career) = _bench.Run(ScrollingProgram(), seconds: 65);

        Assert.All(screens, screen => Assert.EndsWith("\n", screen.Text, StringComparison.Ordinal));
        var first = screens.FindIndex(screen => screen.Text == "Hello, w\n");
        Assert.Equal(["ello, wo\n", "llo, wor\n", "lo, worl\n"], screens.Skip(first + 1).Take(3).Select(screen => screen.Text));
        Assert.InRange(SecondsAfterReset(screens[first + 1]), 44, 46);
        Assert.Empty(events.OfType<TechUnlocked>());
        Assert.False(career.RecordsOf(TechId).ContainsKey(WholeRecord));
    }

    [Fact]
    public void With_two_lines_asked_for_and_the_second_one_never_reached_only_the_w_of_world_fits_on_the_screen()
    {
        var program = Replaced(WithTwoLines(ScrollingProgram()), Scrolling(), _bench.Listings("en")[InPlace]);

        var screens = _bench.Run(program, seconds: 60).Screens;

        Assert.Equal("Hello, w\n", screens[^1].Text);
    }

    [Fact]
    public void The_reference_build_shows_both_lines_succeeds_at_the_exclamation_mark_and_keeps_its_backlight()
    {
        var (screens, events, career) = _bench.Run(null, seconds: 120);

        Assert.Equal(
            ["\n", "H\n", "He\n", "Hel\n", "Hell\n", "Hello\n", "Hello,\n", "Hello,\nw", "Hello,\nwo", "Hello,\nwor", "Hello,\nworl", "Hello,\nworld", "Hello,\nworld!"],
            screens.Select(screen => screen.Text));
        Assert.InRange(SecondsAfterReset(screens[^1]), 44, 46);
        Assert.Equal([Announced], events.OfType<TechUnlocked>());
        Assert.True(career.RecordsOf(TechId)[WholeRecord] > 0);
        Assert.False(career.MainWorkbench.Build.IsBurnt(LcdOnTheBuild.Eight2.PlacedId));
    }

    [Fact]
    public void Without_the_resistor_the_backlight_burns_out_within_a_second_and_the_tech_still_succeeds()
    {
        var (screens, events, career) = _bench.Run(null, seconds: 60, burns: true, change: workbench =>
        {
            // The wire to A comes straight from the + rail.
            var wire = workbench["wires"]!.AsArray().Single(wire => (int)wire!["id"]! == ToAnode)!;
            wire["from"]!["plugs"]!.AsArray().Single()!["hole"] = "bp27";
        });

        var burnt = Assert.Single(events.OfType<PartBurntOut>());
        Assert.Equal((LcdOnTheBuild.Eight2.PlacedId, "core.element.lcd-8x2-backlight"), (burnt.PlacedId, burnt.ElementNameKey));
        Assert.InRange(burnt.Time, 0, 1000 * Millisecond);
        Assert.Equal("Hello,\nworld!", screens[^1].Text);
        Assert.Equal([Announced], events.OfType<TechUnlocked>());
        Assert.True(career.MainWorkbench.Build.IsBurnt(LcdOnTheBuild.Eight2.PlacedId));
    }

    [Fact]
    public void Both_techs_are_played_one_after_the_other_in_the_same_career_from_the_8x1_to_the_8x2()
    {
        var career = _oneLine.Load();
        var clock = new HandClock();
        // Each power-on wants a seed the last one did not have.
        var seed = 42UL;
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed++, CoreMod.Loaded.Techs);
        var money = career.Money.Cents;
        var command = 100;
        void Do(Func<long, Command> next) => loop.Send(next(command++));

        // The first tech, on the 8×1: it succeeds and unlocks the second, whose money is paid.
        var events = Watch(loop, clock, LcdOnTheBuild.Eight1, seconds: 55).Events;
        Assert.Equal([new TechUnlocked(TechId, "core.tech.hello-two-lines", new TechSucceeded(OneLineTech, "core.tech.hello-one-line"))], events.OfType<TechUnlocked>());
        Assert.Equal(money + 1000, career.Money.Cents);

        // Steps 1 and 2: the 8×1 comes off its wires, the 8×2 takes them, on the same pins.
        Do(id => new SetPower(id, On: false));
        Do(id => new BuyMissingParts(id, TechId));
        CircuitPoint Moved(CircuitPoint plug) =>
            plug.PartId == LcdOnTheBuild.Eight1.PlacedId ? CircuitPoint.AtPin(LcdOnTheBuild.Eight2.PlacedId, plug.Pin) : plug;
        var wires = career.MainWorkbench.Build.Wires.Where(wire => Moved(wire.From.First) != wire.From.First || Moved(wire.To.First) != wire.To.First).ToList();
        Assert.Equal(14, wires.Count);
        foreach (var wire in wires)
            Do(id => new RemoveWire(id, wire.Id));
        Do(id => new RemovePart(id, LcdOnTheBuild.Eight1.PlacedId));
        Do(id => new PlacePart(id, LcdOnTheBuild.Eight2.PlacedId, "core.lcd-8x2", null, new WorkbenchPoint(1500, 5100)));
        foreach (var wire in wires)
            Do(id => new AddWire(id, 1000 + wire.Id, wire.PartId, wire.Grade, Moved(wire.From.First), Moved(wire.To.First)));

        // Step 3: the backlight, behind its resistor, before the power comes back.
        Do(id => new PlacePart(id, Resistor, "core.resistor-15", null, default, [new PlantedPin(1, Board, "j32"), new PlantedPin(2, Board, "bp26")]));
        Do(id => new AddWire(id, ToAnode, "core.wire", null, CircuitPoint.AtHole(Board, "i32"), CircuitPoint.AtPin(LcdOnTheBuild.Eight2.PlacedId, 15)));
        Do(id => new AddWire(id, FromCathode, "core.wire", null, CircuitPoint.AtHole(Board, "bn27"), CircuitPoint.AtPin(LcdOnTheBuild.Eight2.PlacedId, 16)));
        RunCommands(loop);

        Assert.Equal(money + 1000 - 810, career.Money.Cents);
        Assert.Equal(1, career.Inventory.Count("core.lcd-8x1", null));
        // The build is now the second tech's reference build, but for the program and the ids of the wires drawn again.
        var reference = _bench.Load().MainWorkbench.Build;
        Assert.Equal(
            reference.Wires.Select(wire => (wire.From, wire.To)).ToHashSet(),
            career.MainWorkbench.Build.Wires.Select(wire => (wire.From, wire.To)).ToHashSet());
        Assert.Equal(
            reference.Parts.OrderBy(part => part.Id).Select(part => (part.Id, part.PartId)),
            career.MainWorkbench.Build.Parts.OrderBy(part => part.Id).Select(part => (part.Id, part.PartId)));

        // Step 4: the old program, as it is.
        var (screens, old) = Watch(loop, clock, LcdOnTheBuild.Eight2, seconds: 50);
        Assert.Contains("ello, wo\n", screens.Select(screen => screen.Text));
        Assert.Empty(old.OfType<TechUnlocked>());

        // Steps 5 to 8: the new program, written in the programmer.
        var holes = career.MainWorkbench.Build.Parts.Single(part => part.Id == Rom).PlantedPins;
        Do(id => new SetPower(id, On: false));
        Do(id => new Buy(id, "core.programmer", null, 1));
        Do(id => new PlacePart(id, Programmer, "core.programmer", null, new WorkbenchPoint(7000, 0)));
        Do(id => new MoveChipToProgrammer(id, Rom, Programmer));
        Do(id => new SetEditorSource(id, TwoLinesProgram()));
        Do(id => new AssembleEditorSource(id));
        Do(id => new WriteChipFromEditor(id, Programmer));
        Do(id => new MovePart(id, Rom, default, holes));
        RunCommands(loop);
        (screens, events) = Watch(loop, clock, LcdOnTheBuild.Eight2, seconds: 50);

        Assert.Equal("Hello,\nworld!", screens[^1].Text);
        Assert.Equal([Announced], events.OfType<TechUnlocked>());
        Assert.True(career.RecordsOf(OneLineTech)[new RecordId(_oneLine.Tech.SuccessConditions[0].ValidationKey, "work-units-per-second")] > 0);
        Assert.True(career.RecordsOf(TechId)[WholeRecord] > 0);
    }

    /// <summary>Lets the loop take the commands sent, none of them refused.</summary>
    private static void RunCommands(LogicLoop loop)
    {
        loop.RunSlice();
        while (loop.TryTakeEvent(out var gameEvent))
        {
            if (gameEvent is Rejected rejected)
                Assert.Fail($"Command {rejected.CommandId} refused: {rejected.MessageKey} {string.Join(", ", rejected.Arguments)}");
        }
    }

    // The programs, put together as the steps of the explanation say.

    /// <summary>The program <em>Hello, world! on one line</em> ends on, in its reference build.</summary>
    private string ScrollingProgram() => _oneLine.Load().MainWorkbench.Build.Source(Rom)!.Text;

    /// <summary>Step 5: the first line of the first instruction.</summary>
    private string WithTwoLines(string program) =>
        Replaced(program, "  lda #%00110000  ; function set: 8 bits, one line\n", _bench.Listings("en")[FunctionSet]);

    /// <summary>What step 7 removes from the old program, from the shift to the jump.</summary>
    private string Scrolling()
    {
        const string last = "jmp scroll\n";
        var program = ScrollingProgram();
        var start = program.IndexOf("  lda #%00011000", StringComparison.Ordinal);
        return program[start..(program.IndexOf(last, StringComparison.Ordinal) + last.Length)];
    }

    /// <summary>Steps 5 to 7: two lines, the second one reached between the space and the w, the scrolling gone.</summary>
    private string TwoLinesProgram()
    {
        var listings = _bench.Listings("en");
        var program = Replaced(WithTwoLines(ScrollingProgram()), "  lda #\"w\"\n", listings[SecondLine] + "\n  lda #\"w\"\n");
        return Replaced(program, Scrolling(), listings[InPlace]);
    }
}
