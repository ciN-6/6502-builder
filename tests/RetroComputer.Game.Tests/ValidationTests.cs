using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// Validations on the main build: they run live once their interface part is on the running build; their judge's work
/// units make a trial, which breaks on a gap or a change to the build; a complete trial takes the metrics, which may
/// raise a record, kept and saved with the career, and a record past a threshold unlocks a tech.
/// </summary>
public sealed class ValidationTests : IDisposable
{
    private const int Meter = 7;

    /// <summary>A work unit per microsecond the meter counts; a trial of 3000 lasts 3 ms.</summary>
    private static readonly TestValidation Ticks = new("test.count", TestParts.Meter.Id, 3000);

    private static readonly TechData Validated = new(
        "test.validated", "test.tech.validated", [], validations: [Ticks.Id], source: "validated.json");

    private static readonly TechData Recorded = new(
        "test.recorded", "test.tech.recorded",
        [new RecordThreshold(Ticks.Id, Metric.WorkUnitsPerSecond.Id, 0)], money: new Money(700), source: "recorded.json");

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static LoopDriver Driver(TestValidation? validation = null, DataFolder? data = null, params TechData[] techs)
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id, 2);
        validation ??= Ticks;
        TechData[] tree = techs.Length > 0 ? techs : [Validated];
        return new LoopDriver(career, techs: new TechTree(tree, TestParts.Registry(), [validation]), data: data);
    }

    private static void PlaceMeterAndPowerOn(LoopDriver driver, int id = Meter)
    {
        driver.Send(command => new PlacePart(command, id, TestParts.Meter.Id, null, default));
        driver.Send(command => new SetPower(command, On: true));
        // The slice that applies the commands simulates nothing yet: it starts the pace.
        driver.Slice();
    }

    /// <summary>A tech that carries the count validation and waits for a part to be placed: locked until then.</summary>
    private static readonly TechData Locked = new(
        "test.locked", "test.tech.locked", [new PartPlaced(TestParts.High.Id)], validations: [Ticks.Id], source: "locked.json");

    [Fact]
    public void A_validation_whose_tech_is_locked_judges_nothing_and_records_nothing()
    {
        var driver = Driver(techs: Locked);
        PlaceMeterAndPowerOn(driver);

        var running = driver.Slice(TimeSpan.FromMilliseconds(5));

        Assert.Empty(driver.Loop.Runs);
        Assert.Equal((0, 0), Trial(running));
        Assert.Empty(running.Career.Records);
        Assert.Empty(driver.Career.Records);
    }

    [Fact]
    public void A_validation_judges_once_its_tech_unlocks_while_the_build_runs()
    {
        var driver = Driver(techs: Locked);
        PlaceMeterAndPowerOn(driver);
        Assert.Equal((0, 0), Trial(driver.Slice(TimeSpan.FromMilliseconds(2))));

        driver.Send(id => new PlacePart(id, Meter + 1, TestParts.High.Id, null, new WorkbenchPoint(0, 500)));
        var unlocked = driver.Slice(TimeSpan.FromMilliseconds(1));
        Assert.Contains(Locked.Id, unlocked.Career.UnlockedTechs);
        // The judge started with the unlock, 1 ms before this slice ended.
        Assert.Single(driver.Loop.Runs);
        Assert.Equal(1000, Trial(unlocked).Progress);
        Assert.Equal(2000, Trial(driver.Slice(TimeSpan.FromMilliseconds(1))).Progress);
    }

    [Fact]
    public void A_tech_unlocking_a_second_validation_leaves_the_trial_of_the_first_running()
    {
        var other = new TestValidation("test.other", TestParts.Meter.Id, 5000);
        var later = new TechData(
            "test.later", "test.tech.later", [new RecordThreshold(Ticks.Id, Metric.WorkUnitsPerSecond.Id, 0)], validations: [other.Id],
            source: "later.json");
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id, 1);
        var driver = new LoopDriver(career, techs: new TechTree([Validated, later], TestParts.Registry(), [Ticks, other]));
        PlaceMeterAndPowerOn(driver);

        // The first trial of 3000 completes at 3 ms and its record unlocks the tech.
        var unlocked = driver.Slice(TimeSpan.FromMilliseconds(4));
        Assert.Contains(later.Id, unlocked.Career.UnlockedTechs);
        driver.Slice(TimeSpan.FromMilliseconds(1));

        Assert.Equal(2, driver.Loop.Runs.Count);
        var ticks = driver.Loop.Runs.Single(run => run.Validation.Id == Ticks.Id);
        Assert.Equal((1, 2000), (ticks.CompleteTrials, ticks.Progress));
        Assert.Equal(1000, driver.Loop.Runs.Single(run => run.Validation.Id == other.Id).Progress);
    }

    [Fact]
    public void A_validation_that_another_unlocked_tech_names_judges_though_the_first_tech_is_locked()
    {
        var driver = Driver(techs: [Locked, Validated]);
        PlaceMeterAndPowerOn(driver);

        var running = driver.Slice(TimeSpan.FromMilliseconds(1));

        Assert.Single(driver.Loop.Runs);
        Assert.Equal(1000, Trial(running).Progress);
    }

    [Fact]
    public void No_trial_shows_until_the_interface_part_is_on_the_running_build()
    {
        var driver = Driver();
        driver.Send(id => new SetPower(id, On: true));
        Assert.Equal((0, 0), Trial(driver.Slice()));

        driver.Send(id => new PlacePart(id, Meter, TestParts.Meter.Id, null, default));
        var placed = driver.Slice();

        Assert.Equal(3000, Trial(placed).Length);
    }

    [Fact]
    public void Work_units_grow_the_trial_and_a_complete_one_starts_the_next()
    {
        var driver = Driver();
        PlaceMeterAndPowerOn(driver);
        var first = driver.Slice(TimeSpan.FromMilliseconds(2));
        Assert.Equal((2000, 3000), Trial(first));

        var second = driver.Slice(TimeSpan.FromMilliseconds(2));

        // 4000 work units: one trial completed at 3 ms, the next has 1000.
        Assert.Equal((1000, 3000), Trial(second));
        Assert.Equal(3_000_000, second.TrialOf(Ticks.Id).Start);
    }

    [Fact]
    public void A_complete_trial_sets_the_record_of_its_metric_and_a_tech_waiting_for_it_unlocks()
    {
        var driver = Driver(techs: [Validated, Recorded]);
        PlaceMeterAndPowerOn(driver);
        var before = driver.Slice(TimeSpan.FromMilliseconds(2));
        Assert.Empty(before.Career.Records);

        var after = driver.Slice(TimeSpan.FromMilliseconds(2));

        var record = new RecordId(Ticks.Id, Metric.WorkUnitsPerSecond.Id);
        // 3000 work units, the first at 1 µs, the last at 3 ms, over a trial started at power-on.
        Assert.Equal(1e6, after.Career.Records[record], 6);
        Assert.Equal(1e6, driver.Career.Records[record], 6);
        Assert.Contains(Recorded.Id, after.Career.UnlockedTechs);
        Assert.Contains(driver.Events(), told => told is TechUnlocked { TechId: var id } && id == Recorded.Id);
    }

    [Fact]
    public void A_tech_whose_validations_all_get_a_record_succeeds_and_says_so_once()
    {
        var driver = Driver();
        PlaceMeterAndPowerOn(driver);
        driver.Events();

        driver.Slice(TimeSpan.FromMilliseconds(4));
        Assert.Equal([new TechSucceeded(Validated.Id, Validated.NameKey)], driver.Events().OfType<TechSucceeded>());

        // The trials after the first leave the record or raise it: the tech already succeeded.
        driver.Slice(TimeSpan.FromMilliseconds(8));
        Assert.Empty(driver.Events().OfType<TechSucceeded>());
    }

    [Fact]
    public void A_record_raised_on_a_validation_that_already_had_one_says_nothing()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id, 1);
        career.Measured(new RecordId(Ticks.Id, Metric.WorkUnitsPerSecond.Id), 1);
        var driver = new LoopDriver(career, techs: new TechTree([Validated], TestParts.Registry(), [Ticks]));
        PlaceMeterAndPowerOn(driver);

        var after = driver.Slice(TimeSpan.FromMilliseconds(4));

        Assert.Equal(1e6, after.Career.Records[new RecordId(Ticks.Id, Metric.WorkUnitsPerSecond.Id)], 6);
        Assert.Empty(driver.Events().OfType<TechSucceeded>());
    }

    [Fact]
    public void A_record_that_both_completes_a_tech_and_unlocks_another_says_both_in_the_unlock()
    {
        var driver = Driver(techs: [Validated, Recorded]);
        PlaceMeterAndPowerOn(driver);

        driver.Slice(TimeSpan.FromMilliseconds(4));

        var events = driver.Events();
        Assert.Contains(new TechUnlocked(Recorded.Id, Recorded.NameKey, new TechSucceeded(Validated.Id, Validated.NameKey)), events);
        Assert.Empty(events.OfType<TechSucceeded>());
    }

    [Fact]
    public void A_tech_whose_validations_already_had_a_record_when_it_unlocks_is_not_announced_as_succeeded()
    {
        var driver = Driver(techs: [Locked, Validated]);
        PlaceMeterAndPowerOn(driver);
        driver.Slice(TimeSpan.FromMilliseconds(4));
        // Only the unlocked tech succeeds with the record; the locked one is not told.
        Assert.Equal([new TechSucceeded(Validated.Id, Validated.NameKey)], driver.Events().OfType<TechSucceeded>());

        driver.Send(id => new PlacePart(id, Meter + 1, TestParts.High.Id, null, new WorkbenchPoint(0, 500)));
        driver.Slice(TimeSpan.FromMilliseconds(1));

        var events = driver.Events();
        Assert.Contains(new TechUnlocked(Locked.Id, Locked.NameKey), events);
        Assert.Empty(events.OfType<TechSucceeded>());
    }

    [Fact]
    public void Nothing_counts_before_the_judge_starts_a_trial_and_a_gap_breaks_it()
    {
        // The judge starts a trial at 500 µs and breaks it at 1500 µs, then starts another at 1800 µs.
        var judged = new TestValidation("test.count", TestParts.Meter.Id, 3000, startAt: [500, 1800], breakAt: 1500);
        var driver = Driver(judged);
        PlaceMeterAndPowerOn(driver);

        Assert.Equal(0, Trial(driver.Slice(TimeSpan.FromMilliseconds(0.25))).Progress);
        Assert.Equal(501, Trial(driver.Slice(TimeSpan.FromMilliseconds(0.75))).Progress);
        var broken = driver.Slice(TimeSpan.FromMilliseconds(0.75));
        Assert.Equal(0, Trial(broken).Progress);
        var again = driver.Slice(TimeSpan.FromMilliseconds(0.25));

        Assert.Equal(201, Trial(again).Progress);
        Assert.Equal(1_800_000, again.TrialOf(Ticks.Id).Start);
        var run = Assert.Single(driver.Loop.Runs);
        Assert.Equal(new Gap("test.gap.tick", 1499, 1500), run.LastGap);
        Assert.Equal(1_500_000, run.LastGapTime);
    }

    [Fact]
    public void Changing_the_build_breaks_the_trial_and_operating_a_control_does_not()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id);
        career.Inventory.Add(TestParts.Lever.Id, "pro");
        var driver = new LoopDriver(career, techs: new TechTree([Validated], TestParts.Registry(), [Ticks]));
        driver.Send(id => new PlacePart(id, 5, TestParts.Lever.Id, "pro", default));
        PlaceMeterAndPowerOn(driver);
        var running = driver.Slice(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1000, Trial(running).Progress);

        driver.Send(id => new SetControl(id, 5, "push", 1));
        var operated = driver.Slice(TimeSpan.FromMilliseconds(1));
        Assert.Equal(2000, Trial(operated).Progress);

        driver.Send(id => new PlacePart(id, 6, TestParts.Low.Id, null, new WorkbenchPoint(500, 0)));
        var changed = driver.Slice(TimeSpan.FromMilliseconds(1));

        // A new judge, started when the build changed at 2 ms: only the work units since count.
        Assert.Equal(1000, Trial(changed).Progress);
        Assert.Equal(2_000_000, changed.TrialOf(Ticks.Id).Start);
    }

    [Fact]
    public void Each_copy_of_the_interface_part_has_its_own_judge_and_the_trial_furthest_along_is_shown()
    {
        var driver = Driver();
        PlaceMeterAndPowerOn(driver);
        driver.Slice(TimeSpan.FromMilliseconds(1));

        driver.Send(id => new PlacePart(id, Meter + 1, TestParts.Meter.Id, null, new WorkbenchPoint(0, 500)));
        var both = driver.Slice(TimeSpan.FromMilliseconds(1));

        Assert.Equal(2, driver.Loop.Runs.Count);
        // Both judges started when the build changed.
        Assert.Equal(1000, Trial(both).Progress);
    }

    [Fact]
    public void Two_validations_open_at_once_each_show_their_own_trial()
    {
        // The second breaks at 1500 µs: its trial goes, the first's goes on.
        var other = new TestValidation("test.other", TestParts.Meter.Id, 5000, startAt: [500, 1800], breakAt: 1500);
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id);
        var both = new TechData("test.both", "test.tech.both", [], validations: [Ticks.Id, other.Id], source: "both.json");
        var driver = new LoopDriver(career, techs: new TechTree([both], TestParts.Registry(), [Ticks, other]));
        PlaceMeterAndPowerOn(driver);

        var open = driver.Slice(TimeSpan.FromMilliseconds(1));
        Assert.Equal([new TrialState(Ticks.Id, 1000, 3000, 0), new TrialState(other.Id, 501, 5000, 500_000)], open.Trials.ToArray());

        var broken = driver.Slice(TimeSpan.FromMilliseconds(0.6));
        Assert.Equal([new TrialState(Ticks.Id, 1600, 3000, 0), new TrialState(other.Id, 0, 5000, 0)], broken.Trials.ToArray());

        driver.Send(id => new SetPower(id, On: false));
        var off = driver.Slice();
        Assert.Equal([new TrialState(Ticks.Id, 0, 0, 0), new TrialState(other.Id, 0, 0, 0)], off.Trials.ToArray());
    }

    [Fact]
    public void A_record_only_rises()
    {
        var career = new Career();
        var record = new RecordId("test.count", "work-units-per-second");

        Assert.True(career.Measured(record, 5));
        Assert.False(career.Measured(record, 5));
        Assert.False(career.Measured(record, 4));
        Assert.False(career.Measured(record, double.NaN));
        Assert.True(career.Measured(record, 6));

        Assert.Equal(6, career.Records[record]);
    }

    [Fact]
    public void A_record_threshold_is_met_once_the_record_passes_it()
    {
        var career = new Career();
        var halfway = new TechData("test.halfway", "test.tech.halfway", [new RecordThreshold("test.count", "work-units-per-second", 5)]);
        var techs = new TechTree([Validated, halfway], new PartRegistry(), [Ticks]);
        career.UnlockReadyTechs(techs);

        career.Measured(new RecordId("test.count", "work-units-per-second"), 5);
        Assert.Empty(career.UnlockReadyTechs(techs));

        career.Measured(new RecordId("test.count", "work-units-per-second"), 5.5);
        Assert.Equal([halfway], career.UnlockReadyTechs(techs));
    }

    [Fact]
    public void Records_are_saved_with_the_career_and_come_back()
    {
        var data = new DataFolder(_folder.Path);
        var career = TestParts.Career();
        career.Measured(new RecordId("test.count", "work-units-per-second"), 1234.5);
        career.Measured(new RecordId("test.count", "latency"), 2);
        career.Measured(new RecordId("other.blink", "work-units-per-second"), 3);

        data.SaveCareer("career-1", career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var loaded = data.LoadCareer("career-1", TestParts.Registry());

        Assert.Equal(career.Records.OrderBy(pair => pair.Key, RecordId.Comparer), loaded.Records.OrderBy(pair => pair.Key, RecordId.Comparer));
    }

    [Fact]
    public void A_threshold_on_a_metric_its_validation_does_not_take_is_a_load_error()
    {
        var wrong = new TechData("test.wrong", "test.tech.wrong", [new RecordThreshold("test.count", "latency", 1)], source: "wrong.json");

        var error = Assert.Throws<Mods.ModLoadException>(() => new TechTree([Validated, wrong], new PartRegistry(), [Ticks]));
        Assert.Contains("latency", error.Message);
    }

    private static HintGiven Hint(LoopDriver driver, string techId = "test.validated")
    {
        var asked = driver.Send(id => new AskHint(id, techId));
        driver.Slice(TimeSpan.Zero);
        var given = Assert.Single(driver.Events().OfType<HintGiven>());
        Assert.Equal((asked, techId), (given.CommandId, given.TechId));
        return given;
    }

    [Fact]
    public void A_hint_says_the_judge_watches_nothing_before_its_interface_part_is_on_the_running_build()
    {
        var driver = Driver();

        var seen = Assert.Single(Hint(driver).Seen);

        Assert.Equal(new WhatTheJudgeSaw(Ticks.Id, TestParts.Meter.NameKey, IsWatching: false, IsTrialOpen: false, LastGap: null), seen);
    }

    [Fact]
    public void A_hint_says_what_the_judge_expected_and_received_when_it_last_broke_the_trial_even_once_switched_off()
    {
        var judged = new TestValidation("test.count", TestParts.Meter.Id, 3000, startAt: [500, 1800], breakAt: 1500);
        var driver = Driver(judged);
        PlaceMeterAndPowerOn(driver);
        var watching = Assert.Single(Hint(driver).Seen);
        Assert.Equal((true, false, null), (watching.IsWatching, watching.IsTrialOpen, watching.LastGap));

        driver.Slice(TimeSpan.FromMilliseconds(2));
        var broken = Assert.Single(Hint(driver).Seen);
        Assert.Equal((true, true, new Gap("test.gap.tick", 1499, 1500)), (broken.IsWatching, broken.IsTrialOpen, broken.LastGap));

        driver.Send(id => new SetPower(id, On: false));
        var off = Assert.Single(Hint(driver).Seen);

        Assert.Equal((false, false, new Gap("test.gap.tick", 1499, 1500)), (off.IsWatching, off.IsTrialOpen, off.LastGap));
    }

    [Fact]
    public void A_hint_changes_nothing_and_a_tech_the_game_does_not_know_is_refused()
    {
        var driver = Driver();
        PlaceMeterAndPowerOn(driver);
        var before = driver.Slice(TimeSpan.FromMilliseconds(1));

        Hint(driver);
        var after = driver.Slice(TimeSpan.FromMilliseconds(1));
        var refused = driver.Send(id => new AskHint(id, "test.nothing"));
        driver.Slice(TimeSpan.Zero);

        Assert.Same(before.Career, after.Career);
        Assert.Equal(2000, Trial(after).Progress);
        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.NoSuchTech, "test.nothing"), (rejected.CommandId, rejected.MessageKey, rejected.Argument("tech")?.Text));
    }

    private static (int Progress, int Length) Trial(Snapshot snapshot) => (snapshot.TrialOf(Ticks.Id).Progress, snapshot.TrialOf(Ticks.Id).Length);

    /// <summary>
    /// Counts the microseconds of the meter's reading as work units, from those it starts a trial at, and breaks the
    /// trial at <paramref name="breakAt"/>; with no start given, a trial starts when the judge begins.
    /// </summary>
    private sealed class TestValidation(string id, string part, int length, int[]? startAt = null, int breakAt = -1) : IValidation
    {
        public string Id => id;

        public string InterfacePart => part;

        public int TrialLength => length;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => new Judge(startAt, breakAt);

        private sealed class Judge(int[]? startAt, int breakAt) : IJudge
        {
            private double _seen;

            public void Begin(IJudgeContext context)
            {
                _seen = context.Reading[1];
                if (startAt is null)
                    context.StartTrial();
            }

            public void Observe(IJudgeContext context)
            {
                var ticks = context.Reading[1];
                if (ticks == _seen) return;
                _seen = ticks;
                if (ticks == breakAt)
                {
                    context.Break(new Gap("test.gap.tick", (long)ticks - 1, (long)ticks));
                    return;
                }
                if (startAt is not null && Array.IndexOf(startAt, (int)ticks) >= 0)
                    context.StartTrial();
                context.WorkUnit();
            }
        }
    }
}
