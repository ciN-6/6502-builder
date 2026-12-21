using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// How far the player is with the tech the Instruction panel shows: the current trial of each of its validations, and
/// its parts to place counted on the main build; a mark and the record's values on each validation that has a record.
/// </summary>
public sealed class InstructionProgressTests : IDisposable
{
    private const string Twice = "core.twice", Wiring = "core.wiring", Running = "core.running", Reading = "core.reading", Checking = "core.checking";
    private const string Blink = "test.blink", Nop = "test.nop", Elsewhere = "test.elsewhere";
    private const string Led = "core.led", Resistor = "core.resistor-1k";
    private const string Speed = "work-units-per-second", Score = "score";
    private static readonly Metric ScoreMetric = new(Score, _ => 0, "test.metric.score");
    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly InstructionPanelViewModel _panel;

    public InstructionProgressTests()
    {
        var parts = new PartRegistry();
        parts.Register(Data(Led, "core.part.led"));
        parts.Register(Data(Resistor, "core.part.resistor-1k"));
        var techs = new TechTree(
            [
                new TechData(Wiring, "core.tech.wiring", [], partsToPlace: [new(Resistor, 1), new(Led, 2)]),
                new TechData(Running, "core.tech.running", [], successConditions: [new SuccessCondition(Blink, "work-units-per-second", 0), new SuccessCondition(Nop, "work-units-per-second", 0), new SuccessCondition("test.no-mod-gives", "work-units-per-second", 0)]),
                new TechData(Reading, "core.tech.reading", []),
                new TechData(Twice, "core.tech.twice", [], successConditions: [new SuccessCondition(Nop, "work-units-per-second", 0), new SuccessCondition(Nop, "score", 0)]),
                new TechData(Checking, "core.tech.checking", [], successConditions: [new SuccessCondition(Blink, "work-units-per-second", 0), new SuccessCondition(Nop, "work-units-per-second", 0)]),
            ],
            parts,
            [new Counted(Elsewhere, 4), new Counted(Nop, 16, Metric.WorkUnitsPerSecond, ScoreMetric), new Counted(Blink, 8, Metric.WorkUnitsPerSecond)]);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new Dictionary<string, IFigureKind>(), new NamedValues());
        _localizer.AddTable("en", """
            {
              "test.blink": "Blink", "test.nop": "NOP", "core.part.led": "LED, red", "core.part.resistor-1k": "Resistor, 1 kΩ",
              "core.metric.work-units-per-second": "{value} work units per second", "test.metric.score": "{value} points"
            }
            """);
        _localizer.AddTable("fr", """
            { "test.blink": "Clignotement", "core.part.led": "LED rouge", "core.metric.work-units-per-second": "{value} unités de travail par seconde" }
            """);
        _panel = new InstructionPanelViewModel(TechExplanations.Load(mods, _localizer), techs: techs);
        foreach (var tech in (string[])[Wiring, Running, Reading, Checking])
            _panel.OnTechUnlocked(tech);
    }

    public void Dispose()
    {
        _panel.Dispose();
        _folder.Dispose();
    }

    private static PartData Data(string id, string nameKey) =>
        new(id, nameKey, [new(1, "A", PinKind.Passive), new(2, "B", PinKind.Passive)], new TwoLeadPackage(), new Money(1));

    private static TopologyPart Placed(int id, string partId, PartStanding standing = PartStanding.Installed, int? socket = null, string? grade = null) =>
        new(new PlacedPart(id, partId, grade, default, [], socket), Data(partId, "k"), [-1, -1], [], 0, 0, standing);

    private static readonly RecordId[] RunningConditions = [new(Blink, Speed), new(Nop, Speed), new("test.no-mod-gives", Speed)];
    private static readonly RecordId[] CheckingConditions = [new(Blink, Speed), new(Nop, Speed)];

    /// <summary>
    /// A career whose techs <see cref="Running"/> and <see cref="Checking"/> kept these records, each tech having met those of
    /// its success conditions the records are on.
    /// </summary>
    private static CareerSummary Summary(params (string Validation, string Metric, double Value)[] records)
    {
        var values = ImmutableSortedDictionary.CreateRange(
            RecordId.Comparer, records.Select(record => KeyValuePair.Create(new RecordId(record.Validation, record.Metric), record.Value)));
        TechRecords Kept(RecordId[] conditions) =>
            new(values, ImmutableSortedSet.CreateRange(SuccessConditionId.Comparer, conditions.Where(values.ContainsKey).Select(id => new SuccessConditionId(id.Validation, id.Metric))));
        return new(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.Create(StringComparer.Ordinal, Wiring, Running, Reading, Checking),
            records.Length == 0
                ? null
                : ImmutableSortedDictionary<string, TechRecords>.Empty.Add(Running, Kept(RunningConditions)).Add(Checking, Kept(CheckingConditions)));
    }

    private (string, int, int)[] Trials() => [.. _panel.Trials.Select(trial => (trial.Name, trial.Progress, trial.Length))];

    private (string, int, int, bool)[] Parts() =>
        [.. _panel.PartsToPlace.Select(part => (part.Name, part.Placed, part.Expected, part.IsComplete))];

    [Fact]
    public void Choosing_a_tech_shows_its_validations_and_its_parts_and_no_other_s()
    {
        _panel.OnTrials([new(Elsewhere, 3, 4, 0), new(Nop, 12, 16, 0), new(Blink, 5, 8, 0)]);
        _panel.OnPartsPlaced([Placed(1, Resistor)]);

        _panel.Choose(Wiring);
        Assert.Empty(Trials());
        Assert.Equal([("Resistor, 1 kΩ", 1, 1, true), ("LED, red", 0, 2, false)], Parts());
        Assert.True(_panel.HasProgress);

        // In the order the tech lists them; a validation no mod gives has no trial to show.
        _panel.Choose(Running);
        Assert.Equal([("Blink", 5, 8), ("NOP", 12, 16)], Trials());
        Assert.Empty(Parts());
        Assert.True(_panel.HasProgress);

        _panel.Choose(Reading);
        Assert.Empty(Trials());
        Assert.Empty(Parts());
        Assert.False(_panel.HasProgress);
    }

    [Fact]
    public void A_trial_grows_and_empties_and_looks_the_same_whatever_the_reason_none_is_open()
    {
        _panel.Choose(Running);
        var blink = _panel.Trials[0];
        Assert.Equal((0, 8), (blink.Progress, blink.Length));

        _panel.OnTrials([new(Nop, 0, 16, 0), new(Blink, 5, 8, 100)]);
        Assert.Equal((5, 8), (blink.Progress, blink.Length));

        // Broken, the judge still watching.
        _panel.OnTrials([new(Nop, 0, 16, 0), new(Blink, 0, 8, 0)]);
        Assert.Equal((0, 8), (blink.Progress, blink.Length));

        // No judge: switched off, or no interface part.
        _panel.OnTrials([new(Nop, 0, 0, 0), new(Blink, 0, 0, 0)]);
        Assert.Equal((0, 8), (blink.Progress, blink.Length));
        Assert.Same(blink, _panel.Trials[0]);
    }

    [Fact]
    public void The_count_rises_when_a_part_is_placed_and_falls_when_it_is_removed()
    {
        _panel.Choose(Wiring);
        var leds = _panel.PartsToPlace[1];

        _panel.OnPartsPlaced([Placed(1, Led)]);
        Assert.Equal((1, false), (leds.Placed, leds.IsComplete));
        // In a socket or in the circuit, it is on the main build.
        _panel.OnPartsPlaced([Placed(1, Led), Placed(2, Led, socket: 9)]);
        Assert.Equal((2, true), (leds.Placed, leds.IsComplete));
        // More than expected is still complete.
        _panel.OnPartsPlaced([Placed(1, Led), Placed(2, Led), Placed(3, Led)]);
        Assert.Equal((3, true), (leds.Placed, leds.IsComplete));

        _panel.OnPartsPlaced([Placed(1, Led)]);
        Assert.Equal((1, false), (leds.Placed, leds.IsComplete));
    }

    [Fact]
    public void The_count_takes_copies_at_every_grade_the_implicit_standard_one_included()
    {
        _panel.Choose(Wiring);
        var leds = _panel.PartsToPlace[1];

        _panel.OnPartsPlaced([Placed(1, Led, grade: "standard"), Placed(2, Led, grade: "fast")]);

        Assert.Equal((2, true), (leds.Placed, leds.IsComplete));
    }

    [Fact]
    public void Ghost_parts_and_pending_parts_do_not_count()
    {
        _panel.Choose(Wiring);

        _panel.OnPartsPlaced([Placed(1, Led), Placed(2, Led, PartStanding.Ghost), Placed(3, Led, PartStanding.Pending)]);

        Assert.Equal(1, _panel.PartsToPlace[1].Placed);
    }

    [Fact]
    public void The_names_follow_the_language_and_the_counts_stay()
    {
        _panel.OnTrials([new(Blink, 5, 8, 0)]);
        _panel.OnPartsPlaced([Placed(1, Led)]);

        _panel.Choose(Wiring);
        _localizer.Language = "fr";
        Assert.Equal(("LED rouge", 1, 2, false), Parts()[1]);

        _panel.Choose(Running);
        Assert.Equal(("Clignotement", 5, 8), Trials()[0]);
    }

    [Fact]
    public void A_validation_s_mark_and_record_come_with_its_met_success_condition_which_ends_its_trial()
    {
        _panel.Choose(Running);
        var (blink, nop) = (_panel.Trials[0], _panel.Trials[1]);
        Assert.False(blink.HasRecord);
        Assert.Empty(blink.Records);
        Assert.Equal((false, true), (blink.IsMet, blink.IsOpen));

        _panel.Update(Summary((Blink, Speed, 5)));

        // A mark and the record's value, no more trial; the other validation of the tech keeps its trial.
        Assert.True(blink.HasRecord);
        Assert.Equal((true, false), (blink.IsMet, blink.IsOpen));
        Assert.Equal(["5 work units per second"], blink.Records);
        Assert.False(nop.HasRecord);
        Assert.Equal((false, true), (nop.IsMet, nop.IsOpen));
    }

    [Fact]
    public void A_met_success_condition_shows_its_mark_and_record_while_another_on_the_same_validation_keeps_the_trial()
    {
        _panel.OnTechUnlocked(Twice);
        _panel.Choose(Twice);
        var nop = Assert.Single(_panel.Trials);
        Assert.Equal((false, true), (nop.IsMet, nop.IsOpen));

        var values = ImmutableSortedDictionary.CreateRange(RecordId.Comparer, [KeyValuePair.Create(new RecordId(Nop, Speed), 120d)]);
        var kept = new TechRecords(values, ImmutableSortedSet.Create(SuccessConditionId.Comparer, new SuccessConditionId(Nop, Speed)));
        _panel.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.Create(StringComparer.Ordinal, Twice), ImmutableSortedDictionary<string, TechRecords>.Empty.Add(Twice, kept)));

        Assert.Equal((true, true), (nop.IsMet, nop.IsOpen));
        Assert.Equal(["120 work units per second"], nop.Records);
    }

    [Fact]
    public void A_record_that_meets_no_success_condition_of_the_tech_leaves_the_trial_open()
    {
        _panel.Choose(Running);

        // A metric of NOP the tech has no condition on, or a record of a validation it has none on, meets nothing.
        _panel.Update(Summary((Nop, Score, 3)));

        var nop = _panel.Trials[1];
        Assert.Equal((false, true), (nop.IsMet, nop.IsOpen));
        Assert.Equal(["3 points"], nop.Records);
    }

    [Fact]
    public void A_validation_shows_the_record_of_each_of_its_metrics_beside_its_mark()
    {
        _panel.Update(Summary((Nop, Speed, 120), (Nop, Score, 3)));
        _panel.OnTrials([new(Nop, 4, 16, 0)]);

        _panel.Choose(Running);

        var nop = _panel.Trials[1];
        Assert.Equal((true, true, 4), (nop.HasRecord, nop.IsMet, nop.Progress));
        Assert.Equal(["120 work units per second", "3 points"], nop.Records);
    }

    [Fact]
    public void The_mark_stays_when_the_trial_breaks_or_the_build_changes()
    {
        _panel.Choose(Running);
        _panel.Update(Summary((Blink, Speed, 5)));
        _panel.OnTrials([new(Blink, 6, 8, 0)]);
        var blink = _panel.Trials[0];

        _panel.OnTrials([new(Blink, 0, 8, 0)]);
        _panel.OnPartsPlaced([Placed(1, Led)]);
        _panel.OnTrials([new(Blink, 0, 0, 0)]);

        Assert.Same(blink, _panel.Trials[0]);
        Assert.Equal((true, true, 0), (blink.HasRecord, blink.IsMet, blink.Progress));
        Assert.Equal(["5 work units per second"], blink.Records);
    }

    [Fact]
    public void The_record_s_values_follow_the_language()
    {
        _panel.Choose(Running);
        _panel.Update(Summary((Blink, Speed, 4.25)));

        _localizer.Language = "fr";

        Assert.Equal(["4,25 unités de travail par seconde"], _panel.Trials[0].Records);
    }

    private InstructionChoice Choice(string techId) => _panel.Choices.Single(choice => choice.TechId == techId);

    [Fact]
    public void A_tech_s_mark_waits_for_all_its_success_conditions_and_stays()
    {
        _panel.Update(Summary((Blink, Speed, 5)));
        Assert.False(Choice(Checking).IsSucceeded);

        _panel.Update(Summary((Blink, Speed, 5), (Nop, Speed, 9)));
        Assert.True(Choice(Checking).IsSucceeded);

        // Nothing but the records says it: the trials breaking or the build changing leave it.
        _panel.OnTrials([new(Blink, 0, 8, 0), new(Nop, 0, 0, 0)]);
        _panel.OnPartsPlaced([Placed(1, Led)]);
        _panel.Choose(Checking);
        Assert.True(Choice(Checking).IsSucceeded);
        Assert.Equal([true, true], _panel.Trials.Select(trial => trial.IsMet));
    }

    [Fact]
    public void A_tech_without_a_validation_never_has_a_mark_even_with_all_its_parts_placed()
    {
        _panel.Update(Summary((Blink, Speed, 5), (Nop, Speed, 9)));
        _panel.OnPartsPlaced([Placed(1, Resistor), Placed(2, Led), Placed(3, Led)]);
        _panel.Choose(Wiring);

        Assert.All(_panel.PartsToPlace, part => Assert.True(part.IsComplete));
        Assert.False(Choice(Wiring).IsSucceeded);
        Assert.False(Choice(Reading).IsSucceeded);
        Assert.Empty(_panel.Trials);
    }

    [Fact]
    public void A_validation_no_mod_gives_has_no_record_so_its_tech_never_succeeds()
    {
        _panel.Update(Summary((Blink, Speed, 5), (Nop, Speed, 9)));

        Assert.False(Choice(Running).IsSucceeded);
    }

    private sealed class Counted(string id, int length, params Metric[] metrics) : IValidation
    {
        public string Id => id;

        public string InterfacePart => Led;

        public int TrialLength => length;

        public IReadOnlyList<Metric> Metrics => metrics;

        public IJudge CreateJudge() => throw new NotSupportedException("No judge runs here.");
    }
}
