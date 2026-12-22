using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Game.Validations;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>Two techs on one validation with parameters: the Instruction panel shows each its own trial and record.</summary>
public sealed class ValidationParameterProgressTests : IDisposable
{
    private const string Speed = "work-units-per-second";

    private static readonly SuccessCondition Short = On("ab"), Long = On("abcd");

    private readonly TemporaryFolder _folder = new();
    private readonly InstructionPanelViewModel _panel;

    public ValidationParameterProgressTests()
    {
        var parts = new PartRegistry();
        var techs = new TechTree(
            [
                new TechData("core.short", "core.tech.short", [], successConditions: [Short]),
                new TechData("core.long", "core.tech.long", [], successConditions: [Long]),
            ],
            parts, [new Messaged()]);
        var localizer = Localizer();
        localizer.AddTable("en", """{ "test.message": "Message", "core.metric.work-units-per-second": "{value} work units per second" }""");
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new Dictionary<string, IFigureKind>(), new NamedValues());
        _panel = new InstructionPanelViewModel(TechExplanations.Load(mods, localizer), techs: techs);
        _panel.OnTechUnlocked("core.short");
        _panel.OnTechUnlocked("core.long");
    }

    public void Dispose()
    {
        _panel.Dispose();
        _folder.Dispose();
    }

    private static SuccessCondition On(string message) =>
        new("test.message", Speed, 0, new ValidationValues([new("message", message)]));

    [Fact]
    public void Each_tech_shows_the_trial_of_its_own_values_with_its_own_length()
    {
        _panel.OnTrials([new(Short.ValidationKey, 1, 2000, 0), new(Long.ValidationKey, 3, 4000, 0)]);

        _panel.Choose("core.short");
        Assert.Equal([("Message", 1, 2000)], _panel.Trials.Select(trial => (trial.Name, trial.Progress, trial.Length)));

        _panel.Choose("core.long");
        Assert.Equal([("Message", 3, 4000)], _panel.Trials.Select(trial => (trial.Name, trial.Progress, trial.Length)));
    }

    [Fact]
    public void A_record_is_shown_for_the_tech_that_kept_it_alone()
    {
        var values = ImmutableSortedDictionary.CreateRange(RecordId.Comparer, [KeyValuePair.Create(new RecordId(Short.ValidationKey, Speed), 7d)]);
        var kept = new TechRecords(values, ImmutableSortedSet.Create(SuccessConditionId.Comparer, Short.Id));
        _panel.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.Create(StringComparer.Ordinal, "core.short", "core.long"),
            ImmutableSortedDictionary<string, TechRecords>.Empty.Add("core.short", kept)));

        _panel.Choose("core.short");
        var shown = Assert.Single(_panel.Trials);
        Assert.True(shown.IsMet);
        Assert.Equal(["7 work units per second"], shown.Records);

        _panel.Choose("core.long");
        var other = Assert.Single(_panel.Trials);
        Assert.Equal((false, true), (other.IsMet, other.IsOpen));
        Assert.Empty(other.Records);
    }

    private sealed class Messaged(int length = 0) : IValidation
    {
        public string Id => "test.message";

        public string NameKey => "test.message";

        public string InterfacePart => "core.led";

        public IReadOnlyList<string> Parameters { get; } = ["message"];

        public IValidation Configure(IReadOnlyDictionary<string, string> values) => new Messaged(values["message"].Length * 1000);

        public int TrialLength => length;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => throw new NotSupportedException("No judge runs here.");
    }
}
