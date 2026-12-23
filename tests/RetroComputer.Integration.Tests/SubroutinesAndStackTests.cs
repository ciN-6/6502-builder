using System.Text.RegularExpressions;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>Subroutines and the stack</em>, with the core mod, on its reference build (<c>ReferenceBuilds/subroutines-and-stack</c>):
/// the build of <em>Hello, world! on two lines</em>, the Arduino Mega wired, no RAM, and only the program changed. The listings
/// and the tables of the explanation are read from it, assembled, and compared with the cycles the real processor logs on the
/// Arduino Mega. Every run takes its Seed from the test and its time from a hand clock.
/// </summary>
public sealed class SubroutinesAndStackTests : IDisposable
{
    private const string TechId = "core.subroutines-and-stack", ReferenceCareer = "subroutines-and-stack", PreviousTech = "core.hello-two-lines";
    private const int Programmer = 800;

    /// <summary>The explanation's listings, in its order.</summary>
    private const int Subroutine = 0, CallExample = 1, PrintChar = 2, WholeProgram = 3, SetStack = 4;

    /// <summary>The tables of the explanation, in its order.</summary>
    private const int SizeTable = 0, JsrTable = 1, RtsTable = 2, StackTable = 3;

    /// <summary>The bytes of <c>lcd_instruction</c> before its <c>rts</c>: seven instructions that store a byte.</summary>
    private const int LcdInstructionBytes = 18;

    private static readonly ulong[] Seeds = [1, 2, 42, 1234, 987654321];

    private readonly LcdTechBench _bench = new(TechId, ReferenceCareer, LcdOnTheBuild.Eight2);
    private readonly LcdTechBench _previous = new(PreviousTech, "hello-two-lines", LcdOnTheBuild.Eight2);

    public void Dispose()
    {
        _bench.Dispose();
        _previous.Dispose();
    }

    private TechData Tech => _bench.Tech;

    private static readonly TechSucceeded Succeeded = new(TechId, "core.tech.subroutines-and-stack");

    /// <summary>The tech is no longer the last one: its success is announced by the unlocking of <em>RAM for the stack</em>.</summary>
    private static readonly TechUnlocked Announced = new("core.ram-for-stack", "core.tech.ram-for-stack", Succeeded);

    [Fact]
    public void It_unlocks_once_Hello_world_on_two_lines_succeeds_pays_nothing_sells_nothing_and_asks_for_the_Stack_validation()
    {
        Assert.Equal([new SucceededTech(PreviousTech)], Tech.UnlockConditions);
        Assert.Equal(new Money(0), Tech.Money);
        Assert.Empty(Tech.Panels);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        var condition = Assert.Single(Tech.SuccessConditions);
        Assert.Equal(("core.stack", "work-units-per-second", 0d), (condition.ValidationId, condition.Metric, condition.Threshold));
        Assert.Empty(Tech.PartsToPlace);
        Assert.Empty(Tech.UnlockedParts);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.subroutines-and-stack.hint.{hint}"), Tech.Hints);
    }

    [Fact]
    public void The_reference_build_is_the_one_of_Hello_world_on_two_lines_but_for_its_program()
    {
        var before = Placed(PreviousTech["core.".Length..]);
        var after = Placed(ReferenceCareer);

        Assert.Equal(before, after);
        var workbench = (string file) => System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "ReferenceBuilds", file, "workbenches", "main.json")))!.AsObject();
        var previous = workbench("hello-two-lines");
        var current = workbench(ReferenceCareer);
        foreach (var node in new[] { previous, current })
        {
            var eeprom = node["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!.AsObject();
            eeprom.Remove("content");
            eeprom.Remove("source");
        }
        Assert.Equal(previous.ToJsonString(), current.ToJsonString());
        Assert.Equal(
            _previous.Load().Money.Cents + 0,
            _bench.Load().Money.Cents);
    }

    [Fact]
    public void The_explanation_gives_the_same_listings_in_English_and_in_French()
    {
        var english = _bench.Listings("en");
        var french = _bench.Listings("fr");

        Assert.Equal(5, english.Count);
        Assert.Equal(english.Select(WithoutComments), french.Select(WithoutComments));
    }

    [Fact]
    public void The_reference_build_s_EEPROM_holds_the_program_of_the_explanation_with_ldx_and_txs_added()
    {
        var build = _bench.Load().MainWorkbench.Build;

        var source = build.Source(Rom);
        Assert.NotNull(source);
        Assert.False(source.IsOutOfDate);
        Assert.Equal(WithStack(), source.Text);
        Assert.Equal(_bench.Assemble(WithStack()), build.Content(Rom).ToArray());
        Assert.DoesNotContain(Placed(ReferenceCareer).Values, part => part.Contains("ram", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_listings_of_the_explanation_assemble_and_the_program_is_how_many_bytes_shorter_as_it_says_in_both_languages()
    {
        var oldImage = _bench.Assemble(OldProgram());
        var newImage = _bench.Assemble(Whole());

        var oldSize = SizeWithoutVectors(oldImage);
        var newSize = SizeWithoutVectors(newImage);

        Assert.Equal((373, 141), (oldSize, newSize));
        foreach (var language in new[] { "en", "fr" })
        {
            var rows = _bench.Tables(language)[SizeTable];
            Assert.Equal([oldSize.ToString(), newSize.ToString()], Numbers(rows[1][1]).Concat(Numbers(rows[1][2])).Select(number => number.ToString()));
        }
        foreach (var language in new[] { "en", "fr" })
        {
            var text = File.ReadAllText(_bench.ExplanationFile(language));
            Assert.Matches(@"\b373\b", text);
            Assert.Matches(@"\b141\b", text);
        }
    }

    [Fact]
    public void A_call_costs_12_cycles_more_a_jsr_of_6_and_an_rts_of_6_around_the_very_block_it_replaces()
    {
        var oldImage = _bench.Assemble(OldProgram());
        var newImage = _bench.Assemble(Whole());
        var (cycles, _) = NoStack(seed: 42);
        var call = Array.FindIndex(cycles, cycle => cycle is { Address: 0x800C, Data: 0x20, IsRead: true });
        var target = cycles[call + 1].Data | (cycles[call + 5].Data << 8);

        // The block of the first instruction in the old program, after its lda #, is the body of lcd_instruction.
        var block = oldImage.AsSpan(0x0C, LcdInstructionBytes);
        Assert.True(block.SequenceEqual(newImage.AsSpan(target - 0x8000, LcdInstructionBytes)));
        Assert.Equal(0x60, newImage[target - 0x8000 + LcdInstructionBytes]);
        // The old block of the first character, after its lda #, is the body of print_char.
        var character = oldImage.AsSpan(0x5C, LcdInstructionBytes);
        Assert.True(character.SequenceEqual(newImage.AsSpan(target - 0x8000 + LcdInstructionBytes + 1, LcdInstructionBytes)));

        // The jsr takes 6 cycles, from its opcode to the first of the subroutine, and the rts 6, from its opcode to the next fetch.
        Assert.Equal(target, cycles[call + 6].Address);
        var rts = ReturnAfter(cycles, call);
        Assert.Equal(0x8D8E, cycles[rts + 6].Address);
        foreach (var language in new[] { "en", "fr" })
        {
            var rows = _bench.Tables(language)[SizeTable];
            Assert.Equal(12, Numbers(rows[2][2]).First());
            Assert.Equal([6, 6], Numbers(rows[2][2]).Skip(1));
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_cycles_of_the_jsr_and_of_the_rts_in_the_tables_are_the_ones_the_Arduino_logs_whatever_the_Seed(string language)
    {
        var tables = _bench.Tables(language);
        foreach (var seed in Seeds)
        {
            var (cycles, call) = NoStack(seed);
            var rts = ReturnAfter(cycles, call);
            var top = cycles[call + 3].Address;
            Assert.Equal(1, top >> 8);

            CheckRows(tables[JsrTable], cycles, call, top);
            CheckRows(tables[RtsTable], cycles, rts, top);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_stack_table_gives_the_bytes_the_jsr_writes_at_FF_and_FE_and_the_stack_pointer_before_and_after(string language)
    {
        var rows = _bench.Tables(language)[StackTable];
        var (cycles, call) = WithStack(seed: 42);
        var rts = ReturnAfter(cycles, call);

        // The jsr at $800F, after ldx #$ff and txs, returns to $8011.
        Assert.Equal(0x800F, cycles[call].Address);
        Assert.Equal((0x01FF, 0x80, false), (cycles[call + 3].Address, cycles[call + 3].Data, cycles[call + 3].IsRead));
        Assert.Equal((0x01FE, 0x11, false), (cycles[call + 4].Address, cycles[call + 4].Data, cycles[call + 4].IsRead));
        Assert.Equal(0x01FF, Hex(rows[1][0]));
        Assert.Equal(0x80, Hex(rows[1][2]));
        Assert.Equal(0x01FE, Hex(rows[2][0]));
        Assert.Equal(0x11, Hex(rows[2][2]));
        // S before the call is what the first write says, after it what the rts reads first: one cell above the two bytes.
        Assert.Equal(0xFF, Hex(rows[3][1]));
        Assert.Equal(0xFD, Hex(rows[3][2]));
        Assert.Equal(0x0100 | 0xFD, cycles[rts + 2].Address);
    }

    [Fact]
    public void The_reference_build_succeeds_with_the_screen_blank_and_no_RAM_whatever_the_Seed()
    {
        foreach (var seed in Seeds)
        {
            var run = Play(null, seed, seconds: 3);

            Assert.Equal([Announced], run.Events.OfType<TechUnlocked>().Where(unlocked => unlocked.TechId == Announced.TechId));
            Assert.True(run.Career.RecordsOf(TechId).ContainsKey(new RecordId("core.stack", "work-units-per-second")));
            Assert.All(run.Screens, screen => Assert.Equal("", screen.Text.Replace("\n", "")));
            Assert.False(run.Missed);
        }
    }

    [Fact]
    public void Without_ldx_and_txs_the_first_rts_reads_8D8D_and_the_screen_stays_blank_whatever_the_Seed()
    {
        foreach (var seed in Seeds)
        {
            var run = Play(Whole(), seed, seconds: 3);
            var call = Array.FindIndex([.. run.Cycles], cycle => cycle is { Address: 0x800C, Data: 0x20, IsRead: true });
            Assert.True(call > 0);
            var rts = ReturnAfter([.. run.Cycles], call);

            Assert.NotEqual(0x01FF, run.Cycles[call + 3].Address);
            Assert.Equal([0x8D, 0x8D], run.Cycles.Skip(rts + 3).Take(2).Select(cycle => cycle.Data));
            Assert.Equal(0x8D8D, run.Cycles[rts + 5].Address);
            Assert.DoesNotContain(run.Events.OfType<TechUnlocked>(), unlocked => unlocked.TechId == Announced.TechId);
            Assert.All(run.Screens, screen => Assert.Equal("", screen.Text.Replace("\n", "")));
            Assert.False(run.Missed);
        }
    }

    [Fact]
    public void Hello_world_on_two_lines_then_this_tech_are_played_in_the_same_career_and_nothing_is_bought()
    {
        var career = _previous.Load();
        // The programmer was bought for A ROM full of instructions: the saved careers of the reference builds do not keep it.
        career.Inventory.Add("core.programmer");
        var clock = new HandClock();
        var seed = 42UL;
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed++, CoreMod.Loaded.Techs);
        var money = career.Money.Cents;
        var command = 100;
        void Do(Func<long, Command> next) => loop.Send(next(command++));

        // The previous tech, as it stands: it succeeds, which the unlocking of this one announces, and it pays nothing.
        var events = Watch(loop, clock, LcdOnTheBuild.Eight2, seconds: 60).Events;
        Assert.Equal(
            [new TechUnlocked(TechId, "core.tech.subroutines-and-stack", new TechSucceeded(PreviousTech, "core.tech.hello-two-lines"))],
            events.OfType<TechUnlocked>());
        Assert.Equal(money, career.Money.Cents);

        // Steps 1 to 4 and 8: the program of the explanation, written in the programmer.
        var holes = career.MainWorkbench.Build.Parts.Single(part => part.Id == Rom).PlantedPins;
        Do(id => new SetPower(id, On: false));
        Do(id => new PlacePart(id, Programmer, "core.programmer", null, new WorkbenchPoint(7000, 0)));
        Do(id => new MoveChipToProgrammer(id, Rom, Programmer));
        Do(id => new SetEditorSource(id, WithStack()));
        Do(id => new AssembleEditorSource(id));
        Do(id => new WriteChipFromEditor(id, Programmer));
        Do(id => new MovePart(id, Rom, default, holes));
        loop.RunSlice();
        while (loop.TryTakeEvent(out var gameEvent))
        {
            if (gameEvent is Rejected rejected)
                Assert.Fail($"Command {rejected.CommandId} refused: {rejected.MessageKey} {string.Join(", ", rejected.Arguments)}");
        }
        var (screens, played) = Watch(loop, clock, LcdOnTheBuild.Eight2, seconds: 20);

        Assert.Equal([Announced], played.OfType<TechUnlocked>());
        Assert.All(screens, screen => Assert.Equal("", screen.Text.Replace("\n", "")));
        // Nothing was bought; the 20 are what the unlocking of RAM for the stack pays.
        Assert.Equal(money + 2000, career.Money.Cents);
        Assert.True(career.RecordsOf(TechId)[new RecordId("core.stack", "work-units-per-second")] > 0);
        Assert.Equal(0, career.Inventory.Count("core.programmer", null));
    }

    [Fact]
    public void Hello_world_on_two_lines_ends_on_the_announcement_of_the_subroutine_and_does_not_give_the_failure_away()
    {
        foreach (var language in new[] { "en", "fr" })
        {
            var text = File.ReadAllText(_previous.ExplanationFile(language)).TrimEnd();

            Assert.DoesNotContain("RAM", text, StringComparison.Ordinal);
            Assert.EndsWith(language == "en" ? "for each character." : "pour chaque caractère.", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void No_text_of_core_says_sous_programme()
    {
        var folder = CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder;

        var files = Directory.EnumerateFiles(Path.Combine(folder, "lang"), "*", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(folder, "parts"), "*", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(Path.Combine(folder, "techs"), "*", SearchOption.AllDirectories))
            .Where(file => File.ReadAllText(file).Contains("sous-programme", StringComparison.OrdinalIgnoreCase));

        Assert.Empty(files);
    }

    // The programs.

    /// <summary>The program of <em>Hello, world! on two lines</em>: 373 bytes without its vectors.</summary>
    private string OldProgram() => _previous.Load().MainWorkbench.Build.Source(Rom)!.Text;

    /// <summary>The whole program of the explanation, to copy, with no <c>ldx #$ff</c> and no <c>txs</c>.</summary>
    private string Whole() => _bench.Listings("en")[WholeProgram];

    /// <summary>The whole program with the two instructions that set the stack pointer, step 8.</summary>
    private string WithStack() => Replaced(Whole(), "reset:\n", "reset:\n" + _bench.Listings("en")[SetStack]);

    private static int SizeWithoutVectors(byte[] image)
    {
        Assert.Equal(0x8000, image.Length);
        var padding = image[0x7FFB];
        var last = Array.FindLastIndex(image[..0x7FFC], value => value != padding);
        Assert.Equal([0x00, 0x80], image[0x7FFC..0x7FFE]);
        return last + 1;
    }

    // The runs, with the Arduino's cycles.

    /// <summary>One cycle the Arduino Mega logged.</summary>
    private readonly record struct Cycle(int Address, int Data, bool IsRead);

    private sealed record Played(Career Career, List<GameEvent> Events, List<Screen> Screens, List<Cycle> Cycles, bool Missed);

    private Played Play(string? program, ulong seed, int seconds)
    {
        var career = _bench.Load(program, fastClock: true);
        var recorder = new CycleRecorder();
        var tech = new TechData("test.cycles", "test.tech.cycles", [], successConditions: [new SuccessCondition(recorder.Id, "work-units-per-second", 0)]);
        var techs = new TechTree(
            [.. CoreMod.Loaded.Techs.Techs, tech], CoreMod.Loaded.Parts,
            CoreMod.Loaded.Techs.Validations.Select(instance => instance.Validation).Append(recorder));
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, techs);
        var (screens, events) = Watch(loop, clock, LcdOnTheBuild.Eight2, seconds);
        return new Played(career, events, screens, recorder.Cycles, recorder.Missed);
    }

    /// <summary>The program of the explanation as it stands, with the stack pointer left to chance: its cycles, and the index of its first jsr.</summary>
    private (Cycle[] Cycles, int Call) NoStack(ulong seed)
    {
        var run = Play(Whole(), seed, seconds: 3);
        Assert.False(run.Missed);
        var cycles = run.Cycles.ToArray();
        var call = Array.FindIndex(cycles, cycle => cycle is { Address: 0x800C, Data: 0x20, IsRead: true });
        Assert.True(call > 0);
        return (cycles, call);
    }

    /// <summary>The reference build's: its cycles, and the index of its first jsr.</summary>
    private (Cycle[] Cycles, int Call) WithStack(ulong seed)
    {
        var run = Play(null, seed, seconds: 3);
        Assert.False(run.Missed);
        var cycles = run.Cycles.ToArray();
        var call = Array.FindIndex(cycles, cycle => cycle is { Address: 0x800F, Data: 0x20, IsRead: true });
        Assert.True(call > 0);
        return (cycles, call);
    }

    /// <summary>The first rts after a jsr: the opcode read, then the next byte, then the stack.</summary>
    private static int ReturnAfter(Cycle[] cycles, int call)
    {
        for (var i = call + 6; i + 2 < cycles.Length; i++)
        {
            if (cycles[i] is { IsRead: true, Data: 0x60 } && cycles[i + 2].Address >> 8 == 1)
                return i;
        }
        throw new InvalidOperationException("No rts.");
    }

    // The tables.

    /// <summary>
    /// A table of cycles against the cycles logged from <paramref name="first"/> on: its rows give the cycle, the address, the data
    /// and R/W. An address is hex, or <c>T</c> with a number taken off it, T being where the jsr writes its first byte. A data
    /// of a dash is not checked.
    /// </summary>
    private static void CheckRows(List<string[]> table, Cycle[] cycles, int first, int top)
    {
        Assert.Equal(7, table.Count);
        for (var row = 1; row < table.Count; row++)
        {
            var cycle = cycles[first + row - 1];
            var cells = table[row];
            Assert.Equal(row, int.Parse(cells[0]));
            Assert.Equal(AddressOf(cells[1], top), cycle.Address);
            if (cells[2] != "—")
                Assert.Equal(Hex(cells[2]), cycle.Data);
            Assert.Equal(cells[3] == "r", cycle.IsRead);
        }
    }

    private static int AddressOf(string cell, int top)
    {
        if (cell.StartsWith('$'))
            return Hex(cell);
        var match = Regex.Match(cell, @"^T(?: [−-] (\d))?$");
        Assert.True(match.Success, cell);
        var below = match.Groups[1].Success ? int.Parse(match.Groups[1].Value) : 0;
        return 0x0100 | ((top - below) & 0xFF);
    }

    private static int Hex(string cell) => Convert.ToInt32(cell.Trim().TrimStart('$'), 16);

    private static IEnumerable<int> Numbers(string cell) => Regex.Matches(cell, @"\d+").Select(match => int.Parse(match.Value));

    /// <summary>
    /// A validation of the test that never succeeds: it keeps every cycle the Arduino Mega logs, in order, and notes whether
    /// the sketch logged more than its ring holds between two calls.
    /// </summary>
    private sealed class CycleRecorder : IValidation
    {
        public string Id => "test.cycles";

        public string InterfacePart => "core.arduino-mega";

        public int TrialLength => 1;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public List<Cycle> Cycles { get; } = [];

        public bool Missed { get; private set; }

        public IJudge CreateJudge() => new Judge(this);

        private sealed class Judge(CycleRecorder owner) : IJudge
        {
            private readonly ReadingLayout _layout = Layout();
            private long _seen;

            public void Begin(IJudgeContext context) => _seen = (long)context.Reading[_layout.Offset("count")];

            public void Observe(IJudgeContext context)
            {
                var reading = context.Reading;
                var count = (long)reading[_layout.Offset("count")];
                var ring = _layout.Fields.Single(field => field.Id == "address").Length;
                if (count < _seen)
                    _seen = count;
                if (count - _seen > ring)
                {
                    owner.Missed = true;
                    _seen = count - ring;
                }
                for (; _seen < count; _seen++)
                {
                    var slot = (int)(_seen % ring);
                    owner.Cycles.Add(new Cycle(
                        (int)reading[_layout.Offset("address") + slot], (int)reading[_layout.Offset("data") + slot], reading[_layout.Offset("rw") + slot] == 1));
                }
            }

            private static ReadingLayout Layout()
            {
                Assert.True(CoreMod.Loaded.Parts.TryGet("core.arduino-mega", out var arduino));
                return arduino.Data.Reading!;
            }
        }
    }
}
