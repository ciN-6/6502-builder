using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The Blink validation of <em>A ROM full of instructions</em>, with the core mod, on the reference build of the tech
/// (<c>ReferenceBuilds/rom-full-of-instructions</c>): the build of <see cref="RomFullOfInstructionsTests"/> up to the
/// 65C22 at <c>$6000</c>, eight LEDs on its port B, each through a wire from its line to the LED's anode in a strip of
/// its own, its cathode to the − rail through a 220 Ω resistor; and the EEPROM holding the program of steps 2.12 to 2.14,
/// <c>A9 FF 8D 02 60</c> then the loop writing <c>$55</c> and <c>$AA</c> to <c>$6000</c>, closed by <c>4C 05 80</c>. Its
/// main build completes a trial, which proves the tech is not impossible.
/// </summary>
public sealed class BlinkValidationTests : IDisposable
{
    private const int Button = 6;
    private const long Millisecond = 1_000_000;
    private const string ReferenceCareer = "rom-full-of-instructions", Changed = "changed";

    /// <summary>The same build with two 74HC1G00 in place of the 74HC00 (<c>ReferenceBuilds/rom-full-of-instructions-1g00</c>).</summary>
    private const string SingleGateCareer = "rom-full-of-instructions-1g00";

    /// <summary>The LEDs' ids in the reference build, PB0's first.</summary>
    private static readonly int[] Leds = [400, 401, 402, 403, 404, 405, 406, 407];

    private static readonly RecordId BlinkRecord = new("core.blink", "work-units-per-second");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly DataFolder _data;

    public BlinkValidationTests()
    {
        _data = new DataFolder(_folder);
        CopyReference(ReferenceCareer, workbench => workbench);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(ReferenceCareer)]
    [InlineData(SingleGateCareer)]
    public void At_10_Hz_after_a_reset_the_reference_build_blinks_its_LEDs_and_completes_a_trial_whose_record_is_kept(string reference)
    {
        CopyReference(reference, workbench => workbench, reference);
        var career = _data.LoadCareer(reference, CoreMod.Loaded.Parts);
        var patterns = new List<int>();
        var progress = new List<int>();

        var events = Run(career, snapshot =>
        {
            progress.Add(snapshot.TrialOf("core.blink").Progress);
            var pattern = Pattern(snapshot);
            if (pattern >= 0 && (patterns.Count == 0 || patterns[^1] != pattern))
                patterns.Add(pattern);
        });

        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<ShortCircuit>());
        Assert.Empty(events.OfType<PartBurntOut>());
        Assert.Empty(events.OfType<PartExceptionThrown>());
        // The LEDs alternate, every other one lit, each snapshot's brightness 0 or 1 at 10 Hz.
        var alternating = patterns.SkipWhile(pattern => pattern is not (0x55 or 0xAA)).ToList();
        Assert.True(alternating.Count > 8, string.Join(" ", patterns.Select(pattern => pattern.ToString("X2"))));
        Assert.All(alternating, pattern => Assert.True(pattern is 0x55 or 0xAA));
        Assert.Contains(progress, each => each > 1 && each < 8);
        // Eight alternations, 60 cycles at 10 Hz from the first $55: 6 simulated seconds.
        Assert.Equal(8 / 6.0, career.RecordsOf("core.rom-full-of-instructions")[BlinkRecord], 6);
    }

    [Fact]
    public void The_single_gate_reference_build_holds_two_74HC1G00_and_no_74HC00()
    {
        CopyReference(SingleGateCareer, workbench => workbench, SingleGateCareer);
        var parts = _data.LoadCareer(SingleGateCareer, CoreMod.Loaded.Parts).MainWorkbench.Build.Parts;

        Assert.Equal(2, parts.Count(part => part.PartId == "core.74hc1g00"));
        Assert.DoesNotContain(parts, part => part.PartId == "core.74hc00");
    }

    [Fact]
    public void Between_snapshots_far_apart_an_LED_shows_how_long_it_was_lit()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        Run(loop, clock, until: 8_000 * Millisecond);

        // One snapshot over the next three simulated seconds, many alternations: each LED lit about half of it.
        for (var slice = 0; slice < 750; slice++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(4));
            loop.RunSlice();
        }
        loop.RequestSnapshot();
        clock.Advance(TimeSpan.FromMilliseconds(4));
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));

        foreach (var id in Leds)
        {
            var brightness = Brightness(snapshot, id);
            Assert.InRange(brightness, 0.3, 0.7);
        }
    }

    [Fact]
    public void With_an_LED_taken_off_the_judge_keeps_a_gap_and_no_record_is_set()
    {
        CopyReference(Changed, workbench =>
        {
            var parts = workbench["parts"]!.AsArray();
            parts.Remove(parts.Single(part => (int)part!["id"]! == Leds[3]));
            return workbench;
        });
        var career = _data.LoadCareer(Changed, CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);

        var events = Run(loop, clock, until: 12_000 * Millisecond);
        loop.Send(new AskHint(10, "core.rom-full-of-instructions"));
        clock.Advance(TimeSpan.FromMilliseconds(4));
        loop.RunSlice();
        while (loop.TryTakeEvent(out var gameEvent))
            events.Add(gameEvent);

        Assert.False(career.RecordsOf("core.rom-full-of-instructions").ContainsKey(BlinkRecord));
        var seen = Assert.Single(Assert.Single(events.OfType<HintGiven>()).Seen);
        Assert.Equal(new WhatTheJudgeSaw("core.blink", "core.part.led", true, false, new Gap("core.blink.gap.leds", 8, 7)), seen);
    }

    [Fact]
    public void With_an_LED_burnt_out_the_seven_others_blink_and_no_record_is_set()
    {
        CopyReference(Changed, workbench =>
        {
            workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == Leds[3])!["burnt"] = new JsonArray(0);
            return workbench;
        });
        var career = _data.LoadCareer(Changed, CoreMod.Loaded.Parts);
        var patterns = new HashSet<int>();

        var events = Run(career, snapshot => patterns.Add(Pattern(snapshot)));

        Assert.Empty(events.OfType<PartBurntOut>());
        Assert.Contains(0xAA & ~(1 << 3), patterns);
        Assert.DoesNotContain(patterns, pattern => pattern >= 0 && (pattern & 1 << 3) != 0);
        Assert.False(career.RecordsOf("core.rom-full-of-instructions").ContainsKey(BlinkRecord));
    }

    /// <summary>The pattern the LEDs show in a snapshot, PB0's as bit 0; −1 while one is neither fully lit nor fully dark.</summary>
    private static int Pattern(Snapshot snapshot)
    {
        var pattern = 0;
        for (var bit = 0; bit < Leds.Length; bit++)
        {
            var brightness = Brightness(snapshot, Leds[bit]);
            if (brightness == 1) pattern |= 1 << bit;
            else if (brightness != 0) return -1;
        }
        return pattern;
    }

    private static float Brightness(Snapshot snapshot, int led)
    {
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == led);
        return snapshot.PartVisuals[part.VisualOffset];
    }

    private static List<GameEvent> Run(Career career, Action<Snapshot> seen)
    {
        var clock = new HandClock();
        return Run(new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs), clock, 12_000 * Millisecond, seen);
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

    /// <summary>Copies the reference build's career into the data folder under an id, its workbench changed as given.</summary>
    private void CopyReference(string careerId, Func<JsonObject, JsonObject> change, string reference = ReferenceCareer)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", reference);
        Directory.CreateDirectory(Path.GetDirectoryName(_data.WorkbenchFile(careerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), _data.CareerFile(careerId), overwrite: true);
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        File.WriteAllText(_data.WorkbenchFile(careerId, "main"), change(workbench).ToJsonString());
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
