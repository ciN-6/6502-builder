using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>RAM for the stack</em>, with the core mod, on its reference build (<c>ReferenceBuilds/ram-for-stack</c>): the build of
/// <em>Subroutines and the stack</em> with the AS6C62256 on a third breadboard, a third 74HC1G00 for CE, and the program of
/// that tech, unchanged. The times the explanation announces are measured on it; the wiring mistakes it warns of are made
/// on it, one by one. Every run takes its Seed from the test and its time from a hand clock.
/// </summary>
public sealed class RamForStackTests : IDisposable
{
    private const string TechId = "core.ram-for-stack", ReferenceCareer = "ram-for-stack", PreviousTech = "core.subroutines-and-stack";
    private const int Ram = 96, Gate = 97, ThirdBoard = 95, Arduino = 7;

    /// <summary>The wires of the reference build the mistakes are made on: WE, OE, the gate's output, and the gate's input from the clock.</summary>
    private const int WeWire = 924, OeWire = 923, CeWire = 927, ClockWire = 926;

    private static readonly ulong[] Seeds = [1, 2, 42];

    private static readonly TechSucceeded Succeeded = new(TechId, "core.tech.ram-for-stack");
    private static readonly TechSucceeded PreviousSucceeded = new(PreviousTech, "core.tech.subroutines-and-stack");

    /// <summary>The tech is no longer the last one: its success is announced by the unlocking of <em>Quiet power</em>.</summary>
    private static readonly TechUnlocked Announced = new("core.quiet-power", "core.tech.quiet-power", Succeeded);

    private readonly LcdTechBench _bench = new(TechId, ReferenceCareer, LcdOnTheBuild.Eight2);
    private readonly LcdTechBench _previous = new(PreviousTech, "subroutines-and-stack", LcdOnTheBuild.Eight2);

    public void Dispose()
    {
        _bench.Dispose();
        _previous.Dispose();
    }

    private TechData Tech => _bench.Tech;

    private static RecordId SubroutinesRecord => new("core.subroutines", "work-units-per-second");

    private static RecordId MessageRecord => new("""core.whole-message{message="Hello, \nworld!"}""", "work-units-per-second");

    // The data.

    [Fact]
    public void It_unlocks_once_Subroutines_and_the_stack_succeeds_pays_20_sells_the_RAM_at_unlock_and_asks_for_the_Subroutines_validation_and_the_whole_message()
    {
        Assert.Equal([new SucceededTech(PreviousTech)], Tech.UnlockConditions);
        Assert.Equal(new Money(2000), Tech.Money);
        Assert.Empty(Tech.Panels);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        Assert.Equal(
            [("core.subroutines", "work-units-per-second", 0d, "core.subroutines"),
             ("core.whole-message", "work-units-per-second", 0d, """core.whole-message{message="Hello, \nworld!"}""")],
            Tech.SuccessConditions.Select(condition => (condition.ValidationId, condition.Metric, condition.Threshold, condition.ValidationKey)));
        Assert.Equal([new PartToPlace("core.as6c62256", 1)], Tech.PartsToPlace);
        Assert.Equal([new UnlockedPart("core.as6c62256", null, SaleMoment.Unlock)], Tech.UnlockedParts);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.ram-for-stack.hint.{hint}"), Tech.Hints);
        Assert.Equal(["core.tech.ram-for-stack"], [Tech.NameKey]);
    }

    [Fact]
    public void The_RAM_is_on_sale_once_the_tech_unlocks_and_not_before_and_nothing_waits_for_its_completion()
    {
        var shop = new Shop(CoreMod.Loaded.Parts, CoreMod.Loaded.Techs);
        string[] untilStack =
            ["core.hard-wired-nop", "core.rom-full-of-instructions", "core.assembly", "core.hello-one-line", "core.hello-two-lines", PreviousTech];

        Assert.DoesNotContain(shop.Offers(untilStack), offer => offer.PartId == "core.as6c62256");
        Assert.Contains(shop.Offers([.. untilStack, TechId]), offer => offer.PartId == "core.as6c62256");
        Assert.DoesNotContain(Tech.UnlockedParts, part => part.Sale == SaleMoment.Completion);
    }

    [Fact]
    public void The_expected_connections_name_the_five_pins_of_the_RAM()
    {
        var expected = Tech.ExpectedConnections;
        Assert.NotNull(expected);

        foreach (var pin in new[] { 14, 20, 22, 27, 28 })
            Assert.True(expected.TryGetPin(new PinRef("core.as6c62256", pin), out _), $"Pin {pin} is not declared.");
        // A14 (pin 1) is declared too, to the same pin as OE: the two meet on one Net, and an undeclared pin of the chip on it would turn OE red.
        Assert.True(expected.TryGetPin(new PinRef("core.as6c62256", 1), out _));
        Assert.False(expected.TryGetPin(new PinRef("core.as6c62256", 2), out _));
    }

    // The reference build.

    [Fact]
    public void The_reference_build_is_the_one_of_Subroutines_and_the_stack_with_the_RAM_a_third_74HC1G00_a_third_breadboard_and_32_wires()
    {
        var before = Placed("subroutines-and-stack");
        var after = Placed(ReferenceCareer);

        foreach (var (id, part) in before)
            Assert.Equal(part, after[id]);
        Assert.Equal(
            ["core.74hc1g00", "core.as6c62256", "core.breadboard", .. Enumerable.Repeat("core.wire", 32)],
            after.Where(pair => !before.ContainsKey(pair.Key)).Select(pair => pair.Value).Order());
        Assert.Equal(3, after.Count(pair => pair.Value == "core.breadboard"));
    }

    [Fact]
    public void The_reference_build_s_program_is_exactly_the_one_of_Subroutines_and_the_stack()
    {
        var before = _previous.Load().MainWorkbench.Build;
        var after = _bench.Load().MainWorkbench.Build;

        Assert.Equal(before.Source(Rom)!.Text, after.Source(Rom)!.Text);
        Assert.False(after.Source(Rom)!.IsOutOfDate);
        Assert.Equal(before.Content(Rom).ToArray(), after.Content(Rom).ToArray());
    }

    [Fact]
    public void The_money_of_the_tech_covers_the_RAM_the_gate_the_breadboard_and_the_wires_of_the_most_expensive_build()
    {
        var before = Placed("subroutines-and-stack");
        var added = Placed(ReferenceCareer).Where(pair => !before.ContainsKey(pair.Key)).Select(pair => pair.Value).ToList();

        var cost = Cost(added);

        // The RAM 10.00, the 74HC1G00 0.25, the breadboard 5.00 and 32 wires at 0.05.
        Assert.Equal(1685, cost);
        Assert.True(cost <= Tech.Money.Cents, $"The parts cost {cost} cents for a tech that pays {Tech.Money.Cents}.");
        // Without the third breadboard, the cheapest build of the explanation still fits.
        Assert.True(cost - Cost(["core.breadboard"]) < Tech.Money.Cents);
    }

    [Fact]
    public void The_reference_build_wires_the_RAM_to_the_buses_WE_to_R_W_OE_to_A14_and_CE_to_the_74HC1G00_that_NANDs_A15_inverted_and_the_clock()
    {
        var topology = Topology(seed: 1);
        int Net(int part, int pin) => topology.Parts.Single(each => each.Part.Id == part).NetOfPin[pin - 1];

        Assert.Equal(Net(3, 34), Net(Ram, 27));
        Assert.Equal(Net(3, 24), Net(Ram, 22));
        // The gate: A15 inverted is the EEPROM's CE, the clock is the processor's PHI2, and its output is the RAM's CE.
        Assert.Equal(Net(90, 20), Net(Gate, 1));
        Assert.Equal(Net(3, 37), Net(Gate, 2));
        Assert.Equal(Net(Gate, 4), Net(Ram, 20));
        Assert.NotEqual(Net(3, 25), Net(Ram, 20));
    }

    // The reference build, run.

    [Fact]
    public void The_reference_build_shows_the_message_in_67_seconds_at_10_Hz_and_succeeds_both_conditions_whatever_the_Seed()
    {
        foreach (var seed in Seeds)
        {
            var run = Play(null, seed, seconds: 100, fastClock: false);

            Assert.Equal("Hello,\nworld!", run.Screens[^1].Text);
            Assert.InRange(SecondsAfterReset(run.Screens[^1]), 66, 67);
            Assert.Equal([Announced], run.Events.OfType<TechUnlocked>());
            Assert.True(run.Career.RecordsOf(TechId).ContainsKey(SubroutinesRecord));
            Assert.True(run.Career.RecordsOf(TechId).ContainsKey(MessageRecord));
            Assert.True(run.Career.RecordsOf(TechId)[MessageRecord] > 0);
            Assert.DoesNotContain(run.Events.OfType<ShortCircuit>(), shortCircuit => shortCircuit.Time >= ReleasedAt);
        }
    }

    [Fact]
    public void The_message_takes_about_21_seconds_longer_than_before_the_subroutines_and_the_500_Hz_clock_shows_it_in_a_second_or_two()
    {
        // The text says 67 seconds, against 45 before the subroutines: 18 calls of 12 more cycles at 10 Hz make 21.6 seconds.
        Assert.InRange(18 * 12 / 10.0, 21, 22);

        var run = Play(null, seed: 42, seconds: 5, fastClock: true);

        Assert.Equal("Hello,\nworld!", run.Screens[^1].Text);
        Assert.InRange(SecondsAfterReset(run.Screens[^1]), 1, 2);
        Assert.Equal([Announced], run.Events.OfType<TechUnlocked>());
    }

    [Fact]
    public void The_old_program_without_jsr_shows_the_message_and_does_not_succeed_whatever_the_Seed()
    {
        var oldProgram = new LcdTechBench("core.hello-two-lines", "hello-two-lines", LcdOnTheBuild.Eight2);
        using var _ = oldProgram;
        var source = oldProgram.Load().MainWorkbench.Build.Source(Rom)!.Text;
        Assert.DoesNotContain("jsr", source, StringComparison.Ordinal);

        foreach (var seed in Seeds)
        {
            var run = Play(source, seed, seconds: 5, fastClock: true);

            Assert.Equal("Hello,\nworld!", run.Screens[^1].Text);
            Assert.Empty(run.Events.OfType<TechSucceeded>());
            Assert.Empty(run.Events.OfType<TechUnlocked>());
            Assert.True(run.Career.RecordsOf(TechId).ContainsKey(MessageRecord));
            Assert.False(run.Career.RecordsOf(TechId).ContainsKey(SubroutinesRecord));
        }
    }

    [Fact]
    public void CE_without_the_clock_works_in_the_game_and_succeeds_as_decided()
    {
        foreach (var seed in Seeds)
        {
            // The clock's wire to the gate leaves the strip of A15 inverted instead: both inputs of the gate are A15 inverted.
            var run = Play(null, seed, seconds: 5, fastClock: true, change: workbench => Rewire(workbench, ClockWire, fromHole: "d53"));

            Assert.Equal([Announced], run.Events.OfType<TechUnlocked>());
            Assert.Equal("Hello,\nworld!", run.Screens[^1].Text);
        }
    }

    [Theory]
    [InlineData(WeWire)]
    [InlineData(OeWire)]
    [InlineData(CeWire)]
    public void Without_the_wire_of_WE_or_of_OE_or_with_CE_in_the_air_the_tech_does_not_succeed_whatever_the_Seed(int wire)
    {
        foreach (var seed in Seeds)
        {
            var run = Play(null, seed, seconds: 5, fastClock: true, change: workbench =>
            {
                var wires = workbench["wires"]!.AsArray();
                wires.Remove(wires.Single(each => (int)each!["id"]! == wire));
            });

            Assert.Empty(run.Events.OfType<TechSucceeded>());
            Assert.Empty(run.Events.OfType<TechUnlocked>());
            var records = run.Career.RecordsOf(TechId);
            Assert.False(records.ContainsKey(SubroutinesRecord) && records.ContainsKey(MessageRecord));
        }
    }

    [Fact]
    public void With_the_crystal_oscillator_in_place_of_the_clock_module_the_processor_runs_at_1_MHz_and_the_LCD_stays_empty()
    {
        foreach (var seed in Seeds)
        {
            var career = _bench.Load(null, change: PutOscillatorForClock);
            var clock = new HandClock();
            var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, CoreMod.Loaded.Techs);
            var events = new List<GameEvent>();
            loop.Send(new SetPower(1, On: true));
            loop.RunSlice();
            var (logged, missed, loggedAt, simulated) = (0d, 0d, 0L, 0L);
            while (simulated < 1000 * Millisecond)
            {
                if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
                if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
                var snapshot = Slice(loop, clock);
                // The cycles the Arduino logged over the last tenth of a second, the program long past its reset.
                if (simulated < 900 * Millisecond && snapshot.SimulatedTime >= 900 * Millisecond)
                    (logged, missed, loggedAt) = (CyclesLogged(snapshot), CyclesMissed(snapshot), snapshot.SimulatedTime);
                simulated = snapshot.SimulatedTime;
                var lcd = LcdOnTheBuild.Eight2;
                if (lcd.IsOn(snapshot))
                    Assert.True(string.IsNullOrWhiteSpace(lcd.Shown(snapshot)), $"The LCD shows '{lcd.Shown(snapshot)}'.");
                // It reads one each 100 µs and misses the 99 between: a rising edge each microsecond.
                if (simulated == 1000 * Millisecond)
                {
                    Assert.Equal((simulated - loggedAt) / 100_000, CyclesLogged(snapshot) - logged);
                    Assert.Equal(99 * (CyclesLogged(snapshot) - logged), CyclesMissed(snapshot) - missed);
                }
                while (loop.TryTakeEvent(out var gameEvent))
                    events.Add(gameEvent);
            }
            Assert.Empty(events.OfType<Rejected>());
            Assert.Empty(events.OfType<TechSucceeded>());
            Assert.Empty(events.OfType<TechUnlocked>());
        }
    }

    private static double CyclesLogged(Snapshot snapshot)
    {
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Arduino);
        return snapshot.Readings[part.ReadingOffset + part.Data.Reading!.Offset("count")];
    }

    /// <summary>How many rising edges the Arduino had missed when it read its last cycle.</summary>
    private static double CyclesMissed(Snapshot snapshot)
    {
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Arduino);
        var layout = part.Data.Reading!;
        var ring = layout.Fields.Single(field => field.Id == "missed").Length;
        var last = (int)((CyclesLogged(snapshot) - 1) % ring);
        return snapshot.Readings[part.ReadingOffset + layout.Offset("missed") + last];
    }

    /// <summary>
    /// The clock module out of the reference build, a crystal oscillator across the groove on free columns of the third
    /// breadboard, and three wires from its legs to the three strips the module was plugged into.
    /// </summary>
    private static void PutOscillatorForClock(JsonObject workbench)
    {
        var parts = workbench["parts"]!.AsArray();
        parts.Remove(parts.Single(each => (string)each!["part"]! == "core.clock-module"));
        var controls = workbench["controls"]!.AsArray();
        foreach (var control in controls.Where(each => (int)each!["part"]! == 4).ToList())
            controls.Remove(control);

        parts.Add(JsonNode.Parse("""
            { "id": 4, "part": "core.crystal-oscillator-1mhz", "x": 0, "y": 0, "pins": [
              { "pin": 1, "holder": 95, "hole": "f50" }, { "pin": 7, "holder": 95, "hole": "f56" },
              { "pin": 8, "holder": 95, "hole": "e56" }, { "pin": 14, "holder": 95, "hole": "e50" } ] }
            """));
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.crystal-oscillator-1mhz", out var oscillator));
        parts[^1]!["shape"] = ShapeFingerprint.Of(oscillator.Data);
        var wires = workbench["wires"]!.AsArray();
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.wire", out var wire));
        foreach (var (id, from, to) in new[] { (990, "g56", "g40"), (991, "d50", "g41"), (992, "d56", "g42") })
        {
            wires.Add(JsonNode.Parse($$"""
                { "id": {{id}}, "part": "core.wire", "from": { "plugs": [ { "part": 95, "hole": "{{from}}" } ] }, "to": { "plugs": [ { "part": 1, "hole": "{{to}}" } ] } }
                """));
            wires[^1]!["shape"] = ShapeFingerprint.Of(wire.Data);
        }
    }

    // What the explanation says the stack allows, on the reference build, read on the Arduino Mega.

    /// <summary>A program, its cycles on the Arduino Mega: the processor starts, sets the stack pointer and runs <paramref name="body"/>.</summary>
    private static string Program(string body) => $$"""
          .org $8000
        reset:
          ldx #$ff
          txs
        {{body}}

          .org $fffc
          .word reset
          .word $0000
        """;

    [Fact]
    public void A_subroutine_that_overwrites_A_gives_it_back_with_pha_at_the_start_and_pla_before_rts_and_not_without_them()
    {
        const string Main = """
              lda #$42
              jsr sub
              sta $0200
            done:
              jmp done
            """;
        var plain = Program(Main + "\nsub:\n  lda #$00\n  rts\n");
        var saved = Program(Main + "\nsub:\n  pha\n  lda #$00\n  pla\n  rts\n");

        foreach (var seed in Seeds)
        {
            // The sta lands in the RAM: the write at $0200 shows the byte A holds after the call.
            Assert.Equal(0x00, WrittenAt(Cycles(plain, seed), 0x0200));
            Assert.Equal(0x42, WrittenAt(Cycles(saved, seed), 0x0200));
        }
    }

    [Fact]
    public void A_pha_without_a_pla_throws_the_return_off()
    {
        var program = Program("""
              jsr sub
              lda #$42
              sta $0200
            done:
              jmp done
            sub:
              pha
              rts
            """);

        foreach (var seed in Seeds)
            Assert.Null(WrittenAt(Cycles(program, seed), 0x0200));
    }

    [Theory]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void The_stack_holds_128_nested_calls_and_the_129th_overwrites_the_first_return_address(int depth, bool comesBack)
    {
        var program = Program($$"""
              ldy #{{depth}}
              jsr nest
              lda #$42
              sta $0200
            done:
              jmp done
            nest:
              dey
              beq out
              jsr nest
            out:
              rts
            """);

        foreach (var seed in Seeds)
            Assert.Equal(comesBack ? 0x42 : null, WrittenAt(Cycles(program, seed), 0x0200));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_table_of_the_first_rts_gives_the_cycles_the_Arduino_logs_with_the_RAM_whatever_the_Seed(string language)
    {
        var tables = _bench.Tables(language);
        Assert.Equal(2, tables.Count);
        var rows = tables[1];
        Assert.Equal(7, rows.Count);
        foreach (var seed in Seeds)
        {
            var cycles = Cycles(null, seed);
            var rts = cycles.FindIndex(cycle => cycle is { Address: 0x807C, Data: 0x60, IsRead: true });
            Assert.True(rts > 0);
            for (var row = 1; row < rows.Count; row++)
            {
                var cycle = cycles[rts + row - 1];
                Assert.Equal(row, int.Parse(rows[row][0]));
                Assert.Equal(Convert.ToInt32(rows[row][1].Trim().TrimStart('$'), 16), cycle.Address);
                if (rows[row][2] != "—")
                    Assert.Equal(Convert.ToInt32(rows[row][2].Trim().TrimStart('$'), 16), cycle.Data);
                Assert.True(cycle.IsRead);
            }
            // The next cycle is the first of the instruction after the call: the lda # that sends the next instruction.
            Assert.Equal(new Cycle(0x8012, 0xA9, true), cycles[rts + 6]);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_explanation_announces_the_figures_the_tests_measure_and_one_pinout_of_the_RAM(string language)
    {
        var text = File.ReadAllText(_bench.ExplanationFile(language));

        foreach (var figure in new[] { "67", "45", "18", "12", "128", "256", "129", "$4000" })
            Assert.Contains(figure, text, StringComparison.Ordinal);
        Assert.Contains("```pinout core.as6c62256 highlight=14,20,22,27,28", text, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(text, "^```pinout", RegexOptions.Multiline, TimeSpan.FromSeconds(5)));
        Assert.Contains("{core.clock-module.grade.fast.frequency}", text, StringComparison.Ordinal);
        Assert.Contains("CS", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sous-programme", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Both_techs_are_played_in_the_same_career_the_RAM_cannot_be_bought_before_the_second_unlocks_and_the_money_covers_what_is_added()
    {
        var career = _previous.Load();
        var clock = new HandClock();
        var seed = 42UL;
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed++, CoreMod.Loaded.Techs);
        var command = 100;
        void Do(Func<long, Command> next) => loop.Send(next(command++));

        // Not on sale yet: the Shop refuses it.
        Do(id => new Buy(id, "core.as6c62256", null, 1));
        loop.RunSlice();
        var refused = new List<GameEvent>();
        while (loop.TryTakeEvent(out var gameEvent))
            refused.Add(gameEvent);
        Assert.Single(refused.OfType<Rejected>());
        Assert.Equal(0, career.Inventory.Count("core.as6c62256", null));

        // The first tech succeeds, which the unlocking of the second announces and which pays its 20.
        var money = career.Money.Cents;
        var first = Watch(loop, clock, LcdOnTheBuild.Eight2, seconds: 20).Events;
        Assert.Equal([new TechUnlocked(TechId, "core.tech.ram-for-stack", PreviousSucceeded)], first.OfType<TechUnlocked>());
        Assert.Equal(money + 2000, career.Money.Cents);

        // The explanation's steps: switch off, buy the RAM, a gate, a breadboard and the wires, place and wire them as the reference build does.
        money = career.Money.Cents;
        var before = Placed("subroutines-and-stack");
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", ReferenceCareer, "workbenches", "main.json")))!;
        var parts = workbench["parts"]!.AsArray().Where(part => !before.ContainsKey((int)part!["id"]!)).ToList();
        var wires = workbench["wires"]!.AsArray().Where(wire => !before.ContainsKey((int)wire!["id"]!)).ToList();
        Assert.Equal(32, wires.Count);
        Do(id => new SetPower(id, On: false));
        Do(id => new Buy(id, "core.as6c62256", null, 1));
        Do(id => new Buy(id, "core.74hc1g00", null, 1));
        Do(id => new Buy(id, "core.breadboard", null, 1));
        Do(id => new Buy(id, "core.wire", null, wires.Count));
        // The breadboard first, then the chips on it, then the wires.
        foreach (var part in parts.OrderBy(part => (string)part!["part"]! == "core.breadboard" ? 0 : 1))
        {
            var placed = (int)part!["id"]!;
            var planted = part["pins"]?.AsArray().Select(pin => new PlantedPin((int)pin!["pin"]!, (int)pin["holder"]!, (string)pin["hole"]!)).ToList();
            Do(id => new PlacePart(id, placed, (string)part["part"]!, null, new WorkbenchPoint((int)part["x"]!, (int)part["y"]!), planted));
        }
        foreach (var wire in wires)
        {
            var from = CircuitPoint.AtHole((int)wire!["from"]!["plugs"]![0]!["part"]!, (string)wire["from"]!["plugs"]![0]!["hole"]!);
            var to = CircuitPoint.AtHole((int)wire["to"]!["plugs"]![0]!["part"]!, (string)wire["to"]!["plugs"]![0]!["hole"]!);
            Do(id => new AddWire(id, (int)wire["id"]!, "core.wire", null, from, to));
        }
        loop.RunSlice();
        while (loop.TryTakeEvent(out var gameEvent))
        {
            if (gameEvent is Rejected rejected)
                Assert.Fail($"Command {rejected.CommandId} refused: {rejected.MessageKey} {string.Join(", ", rejected.Arguments)}");
        }
        Assert.Equal(1685, money - career.Money.Cents);
        Assert.True(money - career.Money.Cents <= 2000);

        var (screens, played) = Watch(loop, clock, LcdOnTheBuild.Eight2, seconds: 100);

        Assert.Equal([Announced], played.OfType<TechUnlocked>());
        Assert.Equal("Hello,\nworld!", screens[^1].Text);
        Assert.True(career.RecordsOf(TechId).ContainsKey(SubroutinesRecord));
        Assert.True(career.RecordsOf(TechId).ContainsKey(MessageRecord));
    }

    // Helpers.

    private readonly record struct Cycle(int Address, int Data, bool IsRead);

    private sealed record Played(Career Career, List<GameEvent> Events, List<Screen> Screens);

    private static Dictionary<int, string> Placed(string career) => LcdTechBench.Placed(career);

    private static long Cost(IEnumerable<string> parts) => LcdTechBench.Cost(parts);

    private Topology Topology(ulong seed)
    {
        var career = _bench.Load(null, fastClock: true);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => seed, CoreMod.Loaded.Techs);
        return Slice(loop, new HandClock()).Topology;
    }

    /// <summary>
    /// Runs the reference build, changed as <see cref="LcdTechBench.Load"/> changes it: the reset pressed from 200 to 500 ms. Unlike
    /// <see cref="LcdTechBench.Watch"/> it asserts nothing, since a wiring mistake may make the chips fight.
    /// </summary>
    private Played Play(string? program, ulong seed, int seconds, bool fastClock, Action<JsonObject>? change = null)
    {
        var career = _bench.Load(program, fastClock, change);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, CoreMod.Loaded.Techs);
        var screens = new List<Screen>();
        var events = new List<GameEvent>();
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        long simulated = 0;
        while (simulated < seconds * 1000 * Millisecond)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            var snapshot = Slice(loop, clock);
            simulated = snapshot.SimulatedTime;
            var lcd = LcdOnTheBuild.Eight2;
            if (lcd.IsOn(snapshot) && (screens.Count == 0 || screens[^1].Text != lcd.Shown(snapshot)))
                screens.Add(new Screen(lcd.Shown(snapshot), simulated));
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }
        Assert.Empty(events.OfType<Rejected>());
        return new Played(career, events, screens);
    }

    /// <summary>Moves the start of a wire of the workbench file to another hole of the same holder.</summary>
    private static void Rewire(JsonObject workbench, int wireId, string fromHole)
    {
        var wire = workbench["wires"]!.AsArray().Single(each => (int)each!["id"]! == wireId)!;
        wire["from"]!["plugs"]![0]!["hole"] = fromHole;
    }

    /// <summary>The cycles the Arduino logged for a program in the EEPROM of the reference build, 500 Hz, for a few seconds.</summary>
    private List<Cycle> Cycles(string? program, ulong seed)
    {
        var career = _bench.Load(program, fastClock: true);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, CoreMod.Loaded.Techs);
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        var cycles = new List<Cycle>();
        var logged = 0;
        long simulated = 0;
        while (simulated < 8000 * Millisecond)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            var snapshot = Slice(loop, clock);
            simulated = snapshot.SimulatedTime;
            logged = Collect(snapshot, logged, cycles);
        }
        return cycles;
    }

    private static int Collect(Snapshot snapshot, int logged, List<Cycle> cycles)
    {
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Arduino);
        var layout = part.Data.Reading!;
        var reading = snapshot.Readings.Slice(part.ReadingOffset, layout.Size);
        var ring = layout.Fields.Single(field => field.Id == "address").Length;
        var count = (int)reading[layout.Offset("count")];
        Assert.True(count - logged <= ring, "The ring lost cycles between two looks.");
        for (var k = logged; k < count; k++)
        {
            var slot = k % ring;
            cycles.Add(new Cycle(
                (int)reading[layout.Offset("address") + slot], (int)reading[layout.Offset("data") + slot], reading[layout.Offset("rw") + slot] == 1));
        }
        return count;
    }

    /// <summary>The byte of the last write the processor made at an address, or none if it never wrote there.</summary>
    private static int? WrittenAt(List<Cycle> cycles, int address)
    {
        var write = cycles.FindLastIndex(cycle => cycle.Address == address && !cycle.IsRead);
        return write < 0 ? null : cycles[write].Data;
    }
}
