using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The faults (#392): no build the techs teach damages a chip. Step 13 of <em>A ROM full of instructions</em> (CE tied low, the
/// first program writing at <c>$6000</c> against the EEPROM's <c>$EA</c>) is played in STEP then in RUN at every open frequency,
/// and each reference build is run; no chip may reach 25 % of Heat, the first step of damage. The explanation of step 13 tells
/// the player what a conflict that lasts does. Nothing here waits on the wall clock: the loop is stepped by hand.
/// </summary>
public sealed class FaultsInTaughtBuildsTests(ITestOutputHelper output) : IDisposable
{
    private const int Button = 6, Clock = 4, Rom = 90;
    private const long Millisecond = 1_000_000, Second = 1_000 * Millisecond;
    private const float FirstDamage = 0.25f;

    /// <summary>The 1, 2, 5 and 10 Hz positions of the frequency selector of the slow clock module the tech's build holds.</summary>
    private static readonly (int Position, double Hertz)[] Frequencies = [(0, 1), (1, 2), (2, 5), (3, 10)];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("en")]
    public void The_explanation_of_step_13_tells_what_a_conflict_that_lasts_does_with_no_number(string language)
    {
        var text = File.ReadAllText(Path.Combine(CoreFolder, "lang", language, "techs", "core.rom-full-of-instructions.md"));
        var paragraphs = text.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.None);
        var shortCircuit = Array.FindIndex(paragraphs, paragraph => paragraph.StartsWith("That is a short circuit", StringComparison.Ordinal));
        Assert.True(shortCircuit >= 0);

        var paragraph = paragraphs[shortCircuit + 1];

        Assert.Contains("flash red", paragraph);
        Assert.Contains("heats", paragraph);
        Assert.Contains("cracks", paragraph);
        Assert.Contains("burns out", paragraph);
        Assert.Contains("permanent", paragraph);
        Assert.DoesNotContain(paragraph, character => char.IsDigit(character));
        Assert.StartsWith("## ", paragraphs[shortCircuit + 2]);
    }

    [Fact]
    public void The_explanation_of_step_13_is_still_only_in_English_until_the_French_one_is_written()
    {
        // #152: the French explanation of this tech does not exist yet, so the paragraph has no French home; it goes in with it.
        Assert.False(File.Exists(Path.Combine(CoreFolder, "lang", "fr", "techs", "core.rom-full-of-instructions.md")));
    }

    [Fact]
    public void Step_13_stepped_by_hand_heats_no_chip_to_25_percent()
    {
        var max = PlayStep13(step: true, frequency: 0);

        output.WriteLine($"step 13, STEP: max Heat {max:P2}");
        Assert.True(max < FirstDamage, $"max Heat {max}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Step_13_run_at_each_open_frequency_heats_no_chip_to_25_percent(int position)
    {
        var max = PlayStep13(step: false, frequency: position);

        output.WriteLine($"step 13, RUN at {Frequencies[position].Hertz} Hz: max Heat {max:P2}");
        Assert.True(max < FirstDamage, $"max Heat {max}");
    }

    [Theory]
    [InlineData("hard-wired-nop")]
    [InlineData("rom-full-of-instructions")]
    [InlineData("rom-full-of-instructions-1g00")]
    [InlineData("assembly")]
    [InlineData("hello-one-line")]
    [InlineData("hello-two-lines")]
    [InlineData("subroutines-and-stack")]
    [InlineData("ram-for-stack")]
    [InlineData("ram-for-stack-74hc00")]
    [InlineData("quiet-power")]
    // At 1 MHz two seconds are two million cycles, more than 20 s of the other builds.
    [InlineData("clean-clock", 2)]
    [InlineData("waiting-on-lcd", 2)]
    [InlineData("message-in-memory", 2)]
    public void Each_reference_build_run_after_its_reset_heats_no_chip_to_25_percent(string reference, int seconds = 20)
    {
        var data = new DataFolder(_folder);
        CopyReference(data, reference, reference, workbench => workbench);
        var career = data.LoadCareer(reference, CoreMod.Loaded.Parts);

        var max = Run(career, seconds, firstCommand: 1, hold: 300 * Millisecond);

        output.WriteLine($"{reference}: max Heat {max:P2}");
        Assert.True(max < FirstDamage, $"max Heat {max}");
    }

    private static string CoreFolder => CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder;

    /// <summary>
    /// The first program of step 12, <c>A9 42 / 8D 00 60</c>, with its vector at <c>$8000</c>, in the EEPROM with CE tied low, as
    /// step 13 has it, then a reset and 45 bus cycles; in STEP each cycle waits a second, a player's pace. Gives the highest Heat.
    /// </summary>
    private float PlayStep13(bool step, int frequency)
    {
        var content = RomFullOfInstructionsTests.Filled(0xEA);
        content[0x7FFC] = 0x00;
        content[0x7FFD] = 0x80;
        byte[] program = [0xA9, 0x42, 0x8D, 0x00, 0x60];
        program.CopyTo(content, 0);
        var data = new DataFolder(_folder);
        CopyReference(data, "hard-wired-nop", "step-13", workbench => RomFullOfInstructionsTests.WithRom(workbench, content));
        var career = data.LoadCareer("step-13", CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        var max = 0f;
        var shorted = false;
        long simulated = 0;
        var command = 1L;

        void Advance(long nanoseconds)
        {
            var until = simulated + nanoseconds;
            while (simulated < until)
            {
                clock.Advance(TimeSpan.FromMilliseconds(10));
                loop.RequestSnapshot();
                loop.RunSlice();
                Assert.True(loop.TryTakeSnapshot(out var snapshot));
                foreach (var heat in snapshot.Heats)
                    max = Math.Max(max, heat);
                simulated = snapshot.SimulatedTime;
                while (loop.TryTakeEvent(out var gameEvent))
                {
                    if (gameEvent is ShortCircuit) shorted = true;
                    Assert.IsNotType<Rejected>(gameEvent);
                }
            }
        }

        loop.Send(new SetControl(command++, Clock, "frequency", frequency));
        if (step) loop.Send(new SetControl(command++, Clock, "step-mode", 1));
        loop.Send(new SetPower(command++, On: true));
        loop.RunSlice();
        loop.Send(new SetControl(command++, Button, "press", 1));
        if (step)
        {
            // The reset held for three cycles, then 45 cycles; each press 20 ms, each wait a second.
            for (var cycle = 0; cycle < 48; cycle++)
            {
                loop.Send(new SetControl(command++, Clock, "step", 1));
                Advance(20 * Millisecond);
                loop.Send(new SetControl(command++, Clock, "step", 0));
                Advance(Second);
                if (cycle == 2) loop.Send(new SetControl(command++, Button, "press", 0));
            }
        }
        else
        {
            var cycle = (long)(Second / Frequencies[frequency].Hertz);
            Advance(3 * cycle);
            loop.Send(new SetControl(command++, Button, "press", 0));
            Advance(45 * cycle);
        }

        Assert.True(shorted, "step 13 must meet the short circuit it teaches");
        Assert.True(max > 0, "the conflict must heat a chip: the test would measure nothing");
        return max;
    }

    /// <summary>Runs a career from its power-on, its reset held for <paramref name="hold"/> from 200 ms; the highest Heat of any chip.</summary>
    private static float Run(Career career, int seconds, long firstCommand, long hold)
    {
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        loop.Send(new SetPower(firstCommand, On: true));
        loop.RunSlice();
        var max = 0f;
        long simulated = 0;
        var pressed = false;
        var released = false;
        while (simulated < seconds * Second)
        {
            if (!pressed && simulated >= 200 * Millisecond)
            {
                loop.Send(new SetControl(firstCommand + 1, Button, "press", 1));
                pressed = true;
            }
            if (!released && simulated >= 200 * Millisecond + hold)
            {
                loop.Send(new SetControl(firstCommand + 2, Button, "press", 0));
                released = true;
            }
            clock.Advance(TimeSpan.FromMilliseconds(10));
            loop.RequestSnapshot();
            loop.RunSlice();
            Assert.True(loop.TryTakeSnapshot(out var snapshot));
            foreach (var heat in snapshot.Heats)
                max = Math.Max(max, heat);
            simulated = snapshot.SimulatedTime;
            while (loop.TryTakeEvent(out var gameEvent))
                Assert.IsNotType<Rejected>(gameEvent);
        }
        return max;
    }

    private static void CopyReference(DataFolder data, string reference, string careerId, Func<JsonObject, JsonObject> change)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", reference);
        var folder = Path.GetDirectoryName(data.CareerFile(careerId))!;
        Directory.CreateDirectory(Path.Combine(folder, "workbenches"));
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(careerId), overwrite: true);
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        File.WriteAllText(data.WorkbenchFile(careerId, "main"), change(workbench).ToJsonString());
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
