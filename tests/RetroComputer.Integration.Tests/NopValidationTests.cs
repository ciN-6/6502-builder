using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The NOP validation of <em>A hard-wired NOP</em>, played through the three channels with the core mod, on the reference
/// build of the tech (<c>ReferenceBuilds/hard-wired-nop</c>): the build of <see cref="BusMonitorTests"/>, the Arduino Mega
/// wired to the bus, <c>$EA</c> hard-wired on the data bus, and the clock module set to 10 Hz. Its main build completes
/// a trial, which proves the tech is not impossible.
/// </summary>
public sealed class NopValidationTests : IDisposable
{
    private const int Board = 1, Clock = 4, Button = 6;
    private const long Millisecond = 1_000_000;
    private const string ReferenceCareer = "hard-wired-nop";

    /// <summary>How many NOPs make a trial, and how long the clock module's step pulse lasts.</summary>
    private const int TrialLength = 16;
    private const long Pulse = 20 * Millisecond;

    private static readonly RecordId NopRecord = new("core.nop", "work-units-per-second");

    private const string TechId = "core.hard-wired-nop";

    /// <summary>A tech of the test waiting for <em>A hard-wired NOP</em> to succeed, as <em>A ROM full of instructions</em> does.</summary>
    private static readonly TechData NopPassed = new(
        "test.nop-passed", "test.tech.nop-passed", [new SucceededTech(TechId)], money: new Money(5000));

    /// <summary>A tech of the test no trial satisfies, so that the NOP judge never leaves the build.</summary>
    private static readonly TechData Keeper = new(
        "test.keeper", "test.tech.keeper", [], successConditions: [new SuccessCondition("core.nop", "work-units-per-second", 1e18)]);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly DataFolder _data;

    public NopValidationTests()
    {
        _data = new DataFolder(_folder);
        CopyReference(_data);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>The core mod with a tech of the test added to its tree.</summary>
    private static LoadedMods WithNopPassed() => CoreMod.Loaded with
    {
        Techs = new TechTree([.. CoreMod.Loaded.Techs.Techs, NopPassed], CoreMod.Loaded.Parts, CoreMod.Loaded.Techs.Validations.Select(instance => instance.Validation)),
    };

    /// <summary>The core mod with a tech of the test that keeps the NOP judge on the build, to see more than one trial.</summary>
    private static LoadedMods WithKeeper() => CoreMod.Loaded with
    {
        Techs = new TechTree([.. CoreMod.Loaded.Techs.Techs, Keeper], CoreMod.Loaded.Parts, CoreMod.Loaded.Techs.Validations.Select(instance => instance.Validation)),
    };

    /// <summary>Copies the reference build's career into the data folder, as if it had been saved there.</summary>
    private static void CopyReference(DataFolder data)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", ReferenceCareer);
        foreach (var file in Directory.EnumerateFiles(source, "*.json", SearchOption.AllDirectories))
        {
            var target = Path.Combine(Path.GetDirectoryName(data.CareerFile(ReferenceCareer))!, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    [Fact]
    public void At_10_Hz_after_a_reset_the_reference_build_completes_a_trial_which_meets_the_success_condition_of_Bus_monitor_keeps_its_records_and_unlocks_a_tech_waiting_for_it()
    {
        var progress = new List<int>();
        using (var client = new FakeClient(WithNopPassed(), career: null, _data))
        {
            client.Send(id => new OpenCareer(id, ReferenceCareer));
            client.Send(id => new SetPower(id, On: true));
            var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
            Assert.Equal(TrialLength, on.TrialOf(NopRecord.Validation).Length);
            Assert.Empty(on.Career.Records);

            PressReset(client);
            var recorded = client.WaitFor(snapshot =>
            {
                progress.Add(snapshot.TrialOf(NopRecord.Validation).Progress);
                return snapshot.Career.RecordsOf(TechId).Values.ContainsKey(NopRecord);
            });

            // 16 NOPs of two cycles at 10 Hz: 3.2 simulated seconds.
            Assert.Equal(5, recorded.Career.RecordsOf(TechId).Values[NopRecord], 6);
            Assert.True(recorded.Career.HasSucceeded(CoreMod.Loaded.Techs.Techs.Single(tech => tech.Id == TechId)));
            Assert.Contains(NopPassed.Id, recorded.Career.UnlockedTechs);
            Assert.Contains(client.Events, told => told is TechUnlocked unlocked && unlocked.TechId == NopPassed.Id);
            Assert.Contains(progress, each => each > 1 && each < TrialLength);
            Assert.Empty(client.Events.OfType<Rejected>());
        }

        var saved = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        Assert.Equal(5, saved.RecordsOf(TechId)[NopRecord], 6);
        Assert.Contains(NopPassed.Id, saved.UnlockedTechs);
    }

    [Fact]
    public void Stepped_by_hand_the_trial_grows_with_each_step_and_a_change_to_the_build_breaks_it_for_good()
    {
        using var client = new FakeClient(CoreMod.Loaded, career: null, _data);
        client.Send(id => new OpenCareer(id, ReferenceCareer));
        client.Send(id => new SetControl(id, Clock, "step-mode", 1));
        client.Send(id => new SetPower(id, On: true));
        client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);

        client.Send(id => new SetControl(id, Button, "press", 1));
        Step(client);
        Step(client);
        client.Send(id => new SetControl(id, Button, "press", 0));
        var snapshot = Step(client);
        for (var step = 0; step < 20 && snapshot.TrialOf(NopRecord.Validation).Progress < 3; step++)
            snapshot = Step(client);

        // Each press of the step button is a SetControl: none broke the trial.
        Assert.Equal(3, snapshot.TrialOf(NopRecord.Validation).Progress);
        var start = snapshot.TrialOf(NopRecord.Validation).Start;
        snapshot = Step(client);
        snapshot = Step(client);
        Assert.Equal(4, snapshot.TrialOf(NopRecord.Validation).Progress);
        Assert.Equal(start, snapshot.TrialOf(NopRecord.Validation).Start);

        client.Send(id => new AddWire(id, 99, "core.wire", null, CircuitPoint.AtHole(Board, "j60"), CircuitPoint.AtHole(Board, "j62")));
        var changed = client.WaitForAllCommands();
        Assert.Equal(0, changed.TrialOf(NopRecord.Validation).Progress);
        for (var step = 0; step < 6; step++)
            Assert.Equal(0, Step(client).TrialOf(NopRecord.Validation).Progress);
        Assert.Empty(client.Events.OfType<Rejected>());
    }

    [Fact]
    public void The_same_build_with_the_same_seed_gives_the_same_work_units_however_the_simulation_is_sliced()
    {
        var first = Run(sliceMilliseconds: 4);
        var again = Run(sliceMilliseconds: 4);
        var finer = Run(sliceMilliseconds: 2);

        Assert.Equal(first.Progress, again.Progress);
        Assert.Equal(first.Trials, again.Trials);
        Assert.Equal(first.Trials, finer.Trials);
        Assert.Equal(first.Record, finer.Record);
        // The first trial started after the reset; three completed since, each starting the next.
        Assert.Equal(4, first.Trials.Count);
    }

    /// <summary>
    /// Runs the reference build on a logic loop driven by hand, with the seed 42: the reset pressed from 200 to 500 ms, then
    /// 11 simulated seconds. Gives the trial's progress at each 100 ms, when each trial started, and the record.
    /// </summary>
    private (List<int> Progress, List<long> Trials, double Record) Run(int sliceMilliseconds)
    {
        var clock = new HandClock();
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, WithKeeper().Techs);
        loop.Send(new SetPower(1, On: true));
        var slice = TimeSpan.FromMilliseconds(sliceMilliseconds);

        var progress = new List<int>();
        var trials = new List<long>();
        long simulated = 0;
        loop.RunSlice();
        while (simulated < 11_500 * Millisecond)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            clock.Advance(slice);
            loop.RequestSnapshot();
            loop.RunSlice();
            Assert.True(loop.TryTakeSnapshot(out var snapshot));
            simulated = snapshot.SimulatedTime;
            if (simulated % (100 * Millisecond) == 0)
                progress.Add(snapshot.TrialOf(NopRecord.Validation).Progress);
            if (snapshot.TrialOf(NopRecord.Validation).Start > 0 && !trials.Contains(snapshot.TrialOf(NopRecord.Validation).Start))
                trials.Add(snapshot.TrialOf(NopRecord.Validation).Start);
        }
        Assert.True(career.RecordsOf(TechId).TryGetValue(NopRecord, out var record));
        return (progress, trials, record);
    }

    private static void PressReset(FakeClient client)
    {
        client.Send(id => new SetControl(id, Button, "press", 1));
        var pressedAt = client.WaitForAllCommands().SimulatedTime;
        client.WaitFor(snapshot => snapshot.SimulatedTime > pressedAt + 300 * Millisecond);
        client.Send(id => new SetControl(id, Button, "press", 0));
    }

    /// <summary>Gives one pulse of the clock module's step button and returns a snapshot once it is over.</summary>
    private static Snapshot Step(FakeClient client)
    {
        client.Send(id => new SetControl(id, Clock, "step", 1));
        client.Send(id => new SetControl(id, Clock, "step", 0));
        var pressedAt = client.WaitForAllCommands().SimulatedTime;
        return client.WaitFor(each => each.SimulatedTime > pressedAt + Pulse + 5 * Millisecond);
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
