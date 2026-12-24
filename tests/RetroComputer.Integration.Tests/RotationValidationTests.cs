using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The Rotation validation and the 500 Hz grade of <em>Assembly</em>, with the core mod, on the reference build of the
/// tech (<c>ReferenceBuilds/assembly</c>): the build of <see cref="BlinkValidationTests"/>, its EEPROM holding the
/// program of steps 3.9 and 3.10, assembled from the source the chip keeps: <c>$FF</c> to <c>$6002</c>, <c>$50</c> into
/// A, then the loop <c>ror</c>, <c>sta $6000</c>, <c>jmp loop</c>. Its main build completes a trial, which proves the
/// tech is not impossible.
/// </summary>
public sealed class RotationValidationTests : IDisposable
{
    private const int Button = 6, Clock = 4, Rom = 90;
    private const long Millisecond = 1_000_000;
    private const string ReferenceCareer = "assembly", Changed = "changed";

    /// <summary>The LEDs' ids in the reference build, PB0's first.</summary>
    private static readonly int[] Leds = [400, 401, 402, 403, 404, 405, 406, 407];

    private static readonly RecordId RotationRecord = new("core.rotation", "work-units-per-second");

    private static readonly TechUnlocked HelloUnlocked =
        new("core.hello-one-line", "core.tech.hello-one-line", new TechSucceeded("core.assembly", "core.tech.assembly"));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly DataFolder _data;

    public RotationValidationTests()
    {
        _data = new DataFolder(_folder);
        CopyReference(ReferenceCareer, career => career, workbench => workbench);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void The_source_the_EEPROM_keeps_assembles_to_the_bytes_it_holds()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var build = career.MainWorkbench.Build;
        var source = build.Source(Rom);
        Assert.NotNull(source);
        Assert.False(source.IsOutOfDate);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);

        loop.Send(new SetEditorSource(1, source.Text));
        loop.Send(new AssembleEditorSource(2));
        loop.RunSlice();

        Assert.Contains(Events(loop), gameEvent => gameEvent is SourceAssembled { Succeeded: true });
        Assert.Equal(build.Content(Rom).ToArray(), career.Editor.Bytes.ToArray());
    }

    [Fact]
    public void At_10_Hz_after_a_reset_two_lit_LEDs_rotate_through_the_carry_and_complete_a_trial_whose_record_is_kept()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var patterns = new List<int>();
        var progress = new List<int>();

        var events = Run(career, 30_000 * Millisecond, snapshot =>
        {
            progress.Add(snapshot.TrialOf("core.rotation").Progress);
            var pattern = Pattern(snapshot);
            if (pattern >= 0 && (patterns.Count == 0 || patterns[^1] != pattern))
                patterns.Add(pattern);
        });

        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<ShortCircuit>());
        Assert.Empty(events.OfType<PartExceptionThrown>());
        var rotating = patterns.SkipWhile(pattern => pattern != 0x50).ToList();
        Assert.True(rotating.Count > 18, string.Join(" ", patterns.Select(pattern => pattern.ToString("X2"))));
        Assert.Contains(progress, each => each > 9 && each < 18);
        // Eighteen steps of nine cycles each (ror 2, sta 4, jmp 3) at 10 Hz: 16.2 simulated seconds.
        Assert.Equal(18 / 16.2, career.RecordsOf("core.assembly")[RotationRecord], 6);
        // Its first record makes Assembly succeed, told with the tech it unlocks.
        Assert.Equal([HelloUnlocked], events.OfType<TechUnlocked>());
        Assert.Empty(events.OfType<TechSucceeded>());
    }

    [Fact]
    public void While_Rotation_is_judged_the_validations_of_the_techs_that_already_succeeded_no_longer_judge_the_build()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var lengths = new List<(int Nop, int Blink, int Rotation)>();

        Run(career, 3_000 * Millisecond, snapshot =>
            lengths.Add((snapshot.TrialOf("core.nop").Length, snapshot.TrialOf("core.blink").Length, snapshot.TrialOf("core.rotation").Length)));

        // A hard-wired NOP and A ROM full of instructions succeeded: their judges are not on the build, only Rotation's is.
        Assert.NotEmpty(lengths);
        Assert.All(lengths, length => Assert.Equal((0, 0, 18), length));
    }

    [Fact]
    public void Before_Assembly_unlocks_the_same_build_rotates_but_the_judge_of_Rotation_records_nothing()
    {
        CopyReference(Changed, career =>
        {
            var techs = career["unlockedTechs"]!.AsArray();
            techs.Remove(techs.Single(tech => (string)tech! == "core.assembly"));
            career.Remove("records");
            return career;
        }, workbench => workbench);
        var career = _data.LoadCareer(Changed, CoreMod.Loaded.Parts);

        Run(career, 30_000 * Millisecond);

        Assert.False(career.RecordsOf("core.assembly").ContainsKey(RotationRecord));
        Assert.DoesNotContain("core.assembly", career.UnlockedTechs);
    }

    [Fact]
    public void The_500_Hz_grade_is_refused_before_Assembly()
    {
        CopyReference(Changed, career =>
        {
            var techs = career["unlockedTechs"]!.AsArray();
            techs.Remove(techs.Single(tech => (string)tech! == "core.assembly"));
            career.Remove("records");
            return career;
        }, workbench => workbench);
        var career = _data.LoadCareer(Changed, CoreMod.Loaded.Parts);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);

        loop.Send(new Buy(1, "core.clock-module", "fast", 1));
        loop.RunSlice();

        Assert.Equal(RejectionKeys.GradeNotAvailable, Assert.Single(Events(loop).OfType<Rejected>()).MessageKey);
        Assert.Equal(0, career.Inventory.Count("core.clock-module"));
    }

    [Fact]
    public void The_500_Hz_grade_is_not_for_sale_until_the_tech_that_follows_Assembly_unlocks_then_it_is()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);

        loop.Send(new Buy(1, "core.clock-module", "fast", 1));
        loop.RunSlice();

        Assert.Equal(RejectionKeys.GradeNotAvailable, Assert.Single(Events(loop).OfType<Rejected>()).MessageKey);
        Assert.Equal(0, career.Inventory.Count("core.clock-module", "fast"));

        CopyReference(Changed, unlocked =>
        {
            unlocked["unlockedTechs"]!.AsArray().Add("core.hello-one-line");
            return unlocked;
        }, workbench => workbench);
        career = _data.LoadCareer(Changed, CoreMod.Loaded.Parts);
        loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);
        loop.Send(new Buy(1, "core.clock-module", "fast", 1));
        loop.RunSlice();

        Assert.Empty(Events(loop).OfType<Rejected>());
        Assert.Equal(1, career.Inventory.Count("core.clock-module", "fast"));
    }

    [Fact]
    public void Given_a_500_Hz_clock_module_in_place_of_the_slow_one_makes_the_trial_run_faster()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        Assert.True(career.MainWorkbench.Build.TryGetPart(Clock, out var slow));
        var controls = career.MainWorkbench.Build.Controls.Where(control => control.Key.PartId == Clock).ToList();

        // The copy owned is at its grade; the one on the build keeps its own until it is swapped for it.
        career.Inventory.Add("core.clock-module", "fast");
        Assert.True(career.MainWorkbench.Build.TryGetPart(Clock, out var kept));
        Assert.Equal("slow", kept.Grade);

        // The new module takes a new id: an id given before on the workbench is never given again.
        var fast = career.MainWorkbench.Build.Parts.Max(part => part.Id) + career.MainWorkbench.Build.Wires.Max(wire => wire.Id) + 1;
        loop.Send(new RemovePart(11, Clock));
        loop.Send(new PlacePart(12, fast, "core.clock-module", "fast", slow.Position, slow.PlantedPins, slow.Orientation));
        var command = 13L;
        foreach (var ((_, control), value) in controls)
            loop.Send(new SetControl(command++, fast, control, value));
        loop.Send(new SetControl(command, fast, "frequency", 8));
        loop.RunSlice();
        Assert.Empty(Events(loop).OfType<Rejected>());
        Assert.True(career.MainWorkbench.Build.TryGetPart(fast, out var module));
        Assert.Equal("fast", module.Grade);
        Assert.Equal(1, career.Inventory.Count("core.clock-module", "slow"));
        Assert.Equal(0, career.Inventory.Count("core.clock-module", "fast"));

        var missed = 0.0;
        var logged = 0.0;
        var events = Run(loop, clock, 2_000 * Millisecond, snapshot =>
        {
            var arduino = snapshot.Topology.Parts.Single(each => each.Part.PartId == "core.arduino-mega");
            var reading = snapshot.Readings.Slice(arduino.ReadingOffset, arduino.Data.Reading!.Size);
            logged = reading[arduino.Data.Reading.Offset("count")];
            var ring = arduino.Data.Reading.Fields.Single(field => field.Id == "missed").Length;
            foreach (var each in reading.Slice(arduino.Data.Reading.Offset("missed"), ring))
                missed = Math.Max(missed, each);
        });
        // At 500 Hz the Arduino has read each cycle long before the next one: it misses none.
        Assert.True(logged > 900, $"{logged} cycles");
        Assert.Equal(0, missed);
        Assert.Empty(events.OfType<Rejected>());
        // Eighteen steps of nine cycles at 500 Hz: 0.324 simulated seconds.
        Assert.Equal(18 / 0.324, career.RecordsOf("core.assembly")[RotationRecord], 6);
        // Several trials complete; only the first, which made Assembly succeed, is told.
        Assert.Equal([HelloUnlocked], events.OfType<TechUnlocked>());
        Assert.Empty(events.OfType<TechSucceeded>());
    }

    /// <summary>The pattern the LEDs show in a snapshot, PB0's as bit 0; −1 while one is neither fully lit nor fully dark.</summary>
    private static int Pattern(Snapshot snapshot)
    {
        var pattern = 0;
        for (var bit = 0; bit < Leds.Length; bit++)
        {
            var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Leds[bit]);
            var brightness = snapshot.PartVisuals[part.VisualOffset];
            if (brightness == 1) pattern |= 1 << bit;
            else if (brightness != 0) return -1;
        }
        return pattern;
    }

    private static List<GameEvent> Events(LogicLoop loop)
    {
        var events = new List<GameEvent>();
        while (loop.TryTakeEvent(out var gameEvent))
            events.Add(gameEvent);
        return events;
    }

    private static List<GameEvent> Run(Career career, long until, Action<Snapshot>? seen = null)
    {
        var clock = new HandClock();
        return Run(new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs), clock, until, seen);
    }

    /// <summary>
    /// Powers on with the seed 42, presses the reset from 200 to 500 ms, then runs in slices of 4 ms with a snapshot each,
    /// until the simulated time given. Gives the events.
    /// </summary>
    private static List<GameEvent> Run(LogicLoop loop, HandClock clock, long until, Action<Snapshot>? seen = null)
    {
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        var events = new List<GameEvent>();
        long simulated = 0;
        while (simulated < until)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            clock.Advance(TimeSpan.FromMilliseconds(4));
            loop.RequestSnapshot();
            loop.RunSlice();
            Assert.True(loop.TryTakeSnapshot(out var snapshot));
            seen?.Invoke(snapshot);
            simulated = snapshot.SimulatedTime;
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }
        return events;
    }

    /// <summary>Copies the reference build's career into the data folder under an id, its career and workbench changed as given.</summary>
    private void CopyReference(string careerId, Func<JsonObject, JsonObject> changeCareer, Func<JsonObject, JsonObject> changeWorkbench)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", ReferenceCareer);
        Directory.CreateDirectory(Path.GetDirectoryName(_data.WorkbenchFile(careerId, "main"))!);
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!.AsObject();
        File.WriteAllText(_data.CareerFile(careerId), changeCareer(career).ToJsonString());
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        File.WriteAllText(_data.WorkbenchFile(careerId, "main"), changeWorkbench(workbench).ToJsonString());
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
