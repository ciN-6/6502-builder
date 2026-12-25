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
/// Runs the reference build of a tech that has the player write to an LCD: gives the listings of the tech's explanation,
/// assembles them for the build's EEPROM and tells what the screen shows. The reference builds are saved careers,
/// <c>ReferenceBuilds/&lt;career&gt;</c>, copied into a data folder of its own.
/// </summary>
internal sealed class LcdTechBench(string techId, string referenceCareer, LcdOnTheBuild lcd) : IDisposable
{
    public const int Button = 6, Clock = 4, Rom = 90, Pot = 601;
    public const long Millisecond = 1_000_000, ReleasedAt = 500 * Millisecond;

    private const string Changed = "changed", Assembler = "assembler";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    private DataFolder? _data;

    public DataFolder Data => _data ??= new DataFolder(_folder);

    public TechData Tech => CoreMod.Loaded.Techs.Techs.Single(tech => tech.Id == techId);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    // The explanation.

    public string ExplanationFile(string language) =>
        Path.Combine(CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder, "lang", language, "techs", techId + ".md");

    /// <summary>The code of the explanation in a language, each listing ending with a line feed.</summary>
    public List<string> Listings(string language)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder);
        localizer.Language = language;
        var document = TechExplanations.Load(CoreMod.Loaded, localizer).Document(techId)!;
        return [.. document.Blocks.OfType<CodeListing>().Select(listing => listing.Code.ReplaceLineEndings("\n").TrimEnd('\n') + "\n")];
    }

    /// <summary>The tables of the explanation in a language, in order: each row (the header's too) is the plain text of its cells.</summary>
    public List<List<string[]>> Tables(string language)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder);
        localizer.Language = language;
        var document = TechExplanations.Load(CoreMod.Loaded, localizer).Document(techId)!;
        return [.. document.Blocks.OfType<Table>().Select(table => table.Rows.Select(row => row.Cells.Select(TextOf).ToArray()).ToList())];
    }

    private static string TextOf(IReadOnlyList<ExplanationInline> inlines) => string.Concat(inlines.Select(inline => inline switch
    {
        PlainText text => text.Text,
        InlineCode code => code.Code,
        Emphasis emphasis => TextOf(emphasis.Inlines),
        Reference reference => TextOf(reference.Inlines),
        _ => "",
    }));

    public static string WithoutComments(string listing) =>
        string.Join("\n", listing.Split('\n').Select(line => line.Split(';')[0].TrimEnd()));

    /// <summary>A text with its only occurrence of another replaced.</summary>
    public static string Replaced(string text, string old, string with)
    {
        Assert.Equal(2, text.Split(old).Length);
        return text.Replace(old, with, StringComparison.Ordinal);
    }

    /// <summary>The image the Editor assembles a source into, for the processor of the reference build.</summary>
    public byte[] Assemble(string source)
    {
        CopyReference(Assembler);
        var career = Data.LoadCareer(Assembler, CoreMod.Loaded.Parts);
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

    // The build.

    /// <summary>The parts and wires of a reference build, by id.</summary>
    public static Dictionary<int, string> Placed(string career)
    {
        var workbench = JsonNode.Parse(File.ReadAllText(Reference(career, "workbenches", "main.json")))!;
        return workbench["parts"]!.AsArray().Concat(workbench["wires"]!.AsArray()).ToDictionary(part => (int)part!["id"]!, part => (string)part!["part"]!);
    }

    /// <summary>What parts cost together, in cents.</summary>
    public static long Cost(IEnumerable<string> parts) =>
        parts.Sum(part => CoreMod.Loaded.Parts.TryGet(part, out var registered) ? registered.Data.Price.Cents : throw new InvalidOperationException(part));

    /// <summary>
    /// Loads a copy of the reference career, its EEPROM's program, its clock module's grade and its workbench file changed
    /// as given.
    /// </summary>
    public Career Load(string? program = null, bool fastClock = false, Action<JsonObject>? change = null)
    {
        CopyReference(Changed, program, fastClock, change);
        return Data.LoadCareer(Changed, CoreMod.Loaded.Parts);
    }

    private static string Reference(string career, params string[] file) =>
        Path.Combine([AppContext.BaseDirectory, "ReferenceBuilds", career, .. file]);

    private void CopyReference(string careerId, string? program = null, bool fastClock = false, Action<JsonObject>? change = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Data.WorkbenchFile(careerId, "main"))!);
        File.Copy(Reference(referenceCareer, "career.json"), Data.CareerFile(careerId), overwrite: true);
        var workbench = JsonNode.Parse(File.ReadAllText(Reference(referenceCareer, "workbenches", "main.json")))!.AsObject();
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
        change?.Invoke(workbench);
        File.WriteAllText(Data.WorkbenchFile(careerId, "main"), workbench.ToJsonString());
    }

    // The build, run.

    /// <summary>What the screen came to show, its rows separated by a line feed, trailing spaces left out, and when, in simulated nanoseconds.</summary>
    public sealed record Screen(string Text, long Time);

    public static double SecondsAfterReset(Screen screen) => (screen.Time - ReleasedAt) / 1e9;

    /// <summary>
    /// Runs the reference build, changed as <see cref="Load"/> changes it, as <see cref="Watch"/> does. Gives each screen the
    /// display showed once readable, the events and the career.
    /// </summary>
    public (List<Screen> Screens, List<GameEvent> Events, Career Career) Run(
        string? program, int seconds, int resetAgainAt = -1, bool fastClock = false, bool ask = false, Action<JsonObject>? change = null, bool burns = false)
    {
        var career = Load(program, fastClock, change);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        var (screens, events) = Watch(loop, clock, lcd, seconds, resetAgainAt, burns: burns);
        if (ask)
        {
            loop.Send(new AskHint(10, techId));
            Slice(loop, clock);
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }
        return (screens, events, career);
    }

    /// <summary>
    /// Switches a build on and runs it: the reset pressed from 200 to 500 ms, and again for 300 ms at the
    /// second given. Nothing is refused, shorted after the reset or burnt, unless a burn-out is expected.
    /// </summary>
    public static (List<Screen> Screens, List<GameEvent> Events) Watch(
        LogicLoop loop, HandClock clock, LcdOnTheBuild lcd, int seconds, int resetAgainAt = -1, bool burns = false)
    {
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
            // A short still flickering raises no new event: the pins say whether one goes on, from the first whole slice after the reset.
            if (simulated - 4 * Millisecond >= ReleasedAt)
                Assert.DoesNotContain(true, snapshot.PinConflicts.ToArray());
            if (lcd.IsOn(snapshot) && (screens.Count == 0 || screens[^1].Text != lcd.Shown(snapshot)))
                screens.Add(new Screen(lcd.Shown(snapshot), simulated));
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }

        Assert.Empty(events.OfType<Rejected>());
        // Before the reset the processor and the 65C22 hold noise, and may well fight over the data bus.
        Assert.DoesNotContain(events.OfType<ShortCircuit>(), shortCircuit => shortCircuit.Time >= ReleasedAt);
        Assert.Equal(burns, events.OfType<PartBurntOut>().Any());
        Assert.Empty(events.OfType<PartExceptionThrown>());
        return (screens, events);
    }

    public static Snapshot Slice(LogicLoop loop, HandClock clock)
    {
        clock.Advance(TimeSpan.FromMilliseconds(4));
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return snapshot;
    }

    /// <summary>A real clock moved by hand.</summary>
    public sealed class HandClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_ticks);

        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }
}

/// <summary>An LCD placed on a build, and what a snapshot says of its screen.</summary>
/// <param name="PartId">The part: <c>core.lcd-8x1</c>.</param>
/// <param name="PlacedId">Its id in the build.</param>
/// <param name="Rows">How many rows of 8 characters it shows.</param>
internal sealed record LcdOnTheBuild(string PartId, int PlacedId, int Rows)
{
    private const int Columns = 8;

    /// <summary>The LCD of the reference build of <em>Hello, world! on one line</em>.</summary>
    public static readonly LcdOnTheBuild Eight1 = new("core.lcd-8x1", 600, 1);

    /// <summary>The LCD of the reference build of <em>Hello, world! on two lines</em>.</summary>
    public static readonly LcdOnTheBuild Eight2 = new("core.lcd-8x2", 700, 2);

    /// <summary>The rows of the screen, each without its trailing spaces, separated by a line feed.</summary>
    public string Shown(Snapshot snapshot)
    {
        var cells = Reading(snapshot, "chars", Columns * Rows);
        var text = new StringBuilder();
        for (var row = 0; row < Rows; row++)
        {
            var line = new StringBuilder();
            foreach (var code in cells.Slice(row * Columns, Columns))
                line.Append((char)code);
            text.Append(row == 0 ? "" : "\n").Append(line.ToString().TrimEnd());
        }
        return text.ToString();
    }

    public bool IsOn(Snapshot snapshot) => Reading(snapshot, "on", 1)[0] >= 1;

    public double Contrast(Snapshot snapshot) => Reading(snapshot, "contrast", 1)[0];

    private ReadOnlySpan<double> Reading(Snapshot snapshot, string field, int length)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet(PartId, out var lcd));
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == PlacedId);
        return snapshot.Readings.Slice(part.ReadingOffset + lcd.Data.Reading!.Offset(field), length);
    }
}
