using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The Tech tree panel: every tech, unlocked or not, its unlock conditions and the records of its validations, from the
/// career's summary; choosing a tech shows its explanation in the Instruction panel.
/// </summary>
public sealed class TechTreeTests : IDisposable
{
    private const string Start = "core.start", Monitor = "core.monitor", Next = "core.next";
    private static readonly RecordId Nop = new(NopValidation.ValidationId, Metric.WorkUnitsPerSecond.Id);

    private readonly Localizer _localizer = Localizer();
    private readonly TechTree _techs;
    private readonly List<string> _chosen = [];
    private readonly TechTreeViewModel _tree;

    public TechTreeTests()
    {
        _localizer.AddTable("en", """
            {
              "core.ui.tech-tree.unlocked": "Unlocked",
              "core.ui.tech-tree.locked": "Locked",
              "core.ui.tech-tree.no-condition": "Unlocked when the career starts",
              "core.ui.tech-tree.part-placed": "Place on the main build: {part}",
              "core.ui.tech-tree.tech-succeeded": "Succeed at {tech}",
              "core.ui.tech-tree.success-condition": "Succeeds when {validation} reaches {threshold}",
              "core.ui.tech-tree.record": "Record of {validation}: {value}",
              "core.ui.tech-tree.no-record": "Record of {validation}: none yet",
              "core.validation.nop": "NOP",
              "core.metric.work-units-per-second": "{value} work units per second",
              "core.tech.start": "Start",
              "core.tech.monitor": "Monitor",
              "core.tech.next": "Next",
              "core.part.breadboard": "Breadboard"
            }
            """);
        _localizer.AddTable("fr", """
            {
              "core.ui.tech-tree.unlocked": "Débloquée",
              "core.ui.tech-tree.record": "Record de {validation} : {value}",
              "core.metric.work-units-per-second": "{value} unités de travail par seconde",
              "core.tech.monitor": "Moniteur"
            }
            """);
        _techs = Tree();
        _tree = new TechTreeViewModel(_localizer, _techs, Parts(), _chosen.Add);
    }

    public void Dispose() => _tree.Dispose();

    private static TechTree Tree() => new(
        [
            new TechData(Next, "core.tech.next", [new SucceededTech(Monitor)]),
            new TechData(Monitor, "core.tech.monitor", [new PartPlaced("core.breadboard")], successConditions: [new SuccessCondition(NopValidation.ValidationId, "work-units-per-second", 2.5)]),
            new TechData(Start, "core.tech.start", [], unlockedParts: [new UnlockedPart("core.breadboard", Sale: SaleMoment.Unlock)]),
        ],
        Parts(), [new NopValidation()]);

    /// <summary>A career whose <see cref="Monitor"/> kept these records, its success condition met by them.</summary>
    private static CareerSummary Summary(long version, string[] unlocked, params (RecordId Id, double Value)[] records) => new(
        version, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, unlocked),
        records.Length == 0
            ? null
            : ImmutableSortedDictionary<string, TechRecords>.Empty.Add(Monitor, new TechRecords(
                ImmutableSortedDictionary.CreateRange(RecordId.Comparer, records.Select(record => KeyValuePair.Create(record.Id, record.Value))),
                ImmutableSortedSet.CreateRange(SuccessConditionId.Comparer, records.Select(record => record.Id).Where(id => id == Nop).Select(id => new SuccessConditionId(id.Validation, id.Metric))))));

    private TechNodeViewModel Node(string id) => _tree.Techs.Single(node => node.TechId == id);

    [Fact]
    public void Every_tech_shows_in_the_tree_s_order_with_its_unlock_conditions_locked_until_the_summary_says_otherwise()
    {
        Assert.Equal([Start, Monitor, Next], _tree.Techs.Select(node => node.TechId));
        Assert.Equal(["Start", "Monitor", "Next"], _tree.Techs.Select(node => node.Name));
        Assert.All(_tree.Techs, node => Assert.Equal(("Locked", false), (node.State, node.IsUnlocked)));
        Assert.Equal(["Unlocked when the career starts"], Node(Start).Conditions);
        Assert.Equal(["Place on the main build: Breadboard"], Node(Monitor).Conditions);
        Assert.Equal(["Succeed at Monitor"], Node(Next).Conditions);
        Assert.Empty(Node(Start).SuccessConditions);
        Assert.Equal(["Succeeds when NOP reaches 2.50 work units per second"], Node(Monitor).SuccessConditions);

        _tree.Update(Summary(1, [Start, Monitor]));

        Assert.Equal([true, true, false], _tree.Techs.Select(node => node.IsUnlocked));
        Assert.Equal(["Unlocked", "Unlocked", "Locked"], _tree.Techs.Select(node => node.State));
    }

    [Fact]
    public void A_tech_s_validations_show_their_records_with_their_values_or_none_yet()
    {
        _tree.Update(Summary(1, [Start, Monitor]));
        Assert.Equal(["Record of NOP: none yet"], Node(Monitor).Records);
        Assert.Empty(Node(Start).Records);

        _tree.Update(Summary(2, [Start, Monitor], (Nop, 5)));

        Assert.Equal(["Record of NOP: 5 work units per second"], Node(Monitor).Records);
    }

    [Fact]
    public void A_succeeded_tech_is_marked_and_a_tech_without_a_validation_never_is()
    {
        _tree.Update(Summary(1, [Start, Monitor]));
        Assert.All(_tree.Techs, node => Assert.False(node.IsSucceeded));

        _tree.Update(Summary(2, [Start, Monitor, Next], (Nop, 5)));

        Assert.Equal([false, true, false], _tree.Techs.Select(node => node.IsSucceeded));
    }

    [Fact]
    public void The_same_summary_version_changes_nothing()
    {
        _tree.Update(Summary(1, [Start]));
        var conditions = Node(Monitor).Conditions;

        _tree.Update(Summary(1, [Start, Monitor], (Nop, 5)));

        Assert.False(Node(Monitor).IsUnlocked);
        Assert.Same(conditions, Node(Monitor).Conditions);
    }

    [Fact]
    public void The_tree_follows_the_language()
    {
        _tree.Update(Summary(1, [Start, Monitor], (Nop, 4.25)));

        _localizer.Language = "fr";

        Assert.Equal(("Moniteur", "Débloquée"), (Node(Monitor).Name, Node(Monitor).State));
        Assert.Equal(["Record de NOP : 4,25 unités de travail par seconde"], Node(Monitor).Records);
    }

    [Fact]
    public void Only_an_unlocked_tech_can_be_chosen_and_choosing_it_asks_for_its_explanation()
    {
        _tree.Update(Summary(1, [Start]));
        Assert.False(Node(Next).ChooseCommand.CanExecute(null));

        Node(Start).ChooseCommand.Execute(null);
        _tree.OnShown(Start);

        Assert.Equal([Start], _chosen);
        Assert.Equal([true, false, false], _tree.Techs.Select(node => node.IsShown));
    }
}

/// <summary>The Tech tree in the career's screen: it follows the snapshots, and a tech chosen there is explained in the Instruction panel.</summary>
public sealed class CareerTechTreeTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Choosing_a_tech_in_the_tree_explains_it_in_the_Instruction_panel_brought_to_the_front_and_marks_it()
    {
        _folder.Write("core/lang/en/techs/core.first.md", "First.");
        _folder.Write("core/lang/en/techs/core.second.md", "Second.");
        var parts = Parts();
        var techs = new TechTree([new TechData("core.first", "core.tech.first", []), new TechData("core.second", "core.tech.second", [])], parts);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), Values());
        var localizer = Localizer();
        var career = new CareerViewModel(localizer, () => { }, parts: parts, explanations: TechExplanations.Load(mods, localizer), techs: techs);
        Assert.Same(career.TechTree, career.Drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.TechTree).Content);
        career.OnEvent(new TechUnlocked("core.first", "core.tech.first"));
        career.OnEvent(new TechUnlocked("core.second", "core.tech.second"));
        career.TechTree.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.Create(StringComparer.Ordinal, "core.first", "core.second")));
        career.Drawers.OpenPanel(CorePanels.TechTree);

        career.TechTree.Techs[0].ChooseCommand.Execute(null);

        Assert.Equal("core.first", career.Instruction.TechId);
        Assert.Same(career.Instruction, career.Drawers.Right.ActiveTab?.Content);
        Assert.True(career.TechTree.Techs[0].IsShown);
        Assert.False(career.TechTree.Techs[1].IsShown);
    }

    [Fact]
    public void A_tech_unlocked_after_one_is_chosen_in_the_tree_leaves_the_explanation_shown()
    {
        _folder.Write("core/lang/en/techs/core.first.md", "First.");
        _folder.Write("core/lang/en/techs/core.second.md", "Second.");
        _folder.Write("core/lang/en/techs/core.third.md", "Third.");
        var parts = Parts();
        var techs = new TechTree(
            [new TechData("core.first", "core.tech.first", []), new TechData("core.second", "core.tech.second", []), new TechData("core.third", "core.tech.third", [])],
            parts);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), Values());
        var localizer = Localizer();
        var career = new CareerViewModel(localizer, () => { }, parts: parts, explanations: TechExplanations.Load(mods, localizer), techs: techs);
        career.OnEvent(new TechUnlocked("core.first", "core.tech.first"));
        career.OnEvent(new TechUnlocked("core.second", "core.tech.second"));
        career.TechTree.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.Create(StringComparer.Ordinal, "core.first", "core.second")));
        career.TechTree.Techs[0].ChooseCommand.Execute(null);

        career.OnEvent(new TechUnlocked("core.third", "core.tech.third"));

        Assert.Equal("core.first", career.Instruction.TechId);
        Assert.True(career.TechTree.Techs[0].IsShown);
        Assert.Contains(career.Instruction.Choices, choice => choice.TechId == "core.third");
    }

    [Fact]
    public void A_tech_unlocked_is_marked_in_the_tree_until_the_tree_or_the_announcement_opens_it()
    {
        var parts = Parts();
        var techs = new TechTree(
            [new TechData("core.first", "core.tech.first", []), new TechData("core.second", "core.tech.second", []), new TechData("core.third", "core.tech.third", [])],
            parts);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), Values());
        var localizer = Localizer();
        var career = new CareerViewModel(localizer, () => { }, parts: parts, explanations: TechExplanations.Load(mods, localizer), techs: techs);
        var summary = new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.Create(StringComparer.Ordinal, "core.first", "core.second", "core.third"));
        foreach (var tech in techs.Techs)
            career.OnEvent(new TechUnlocked(tech.Id, tech.NameKey));
        career.Instruction.Update(summary);
        career.TechTree.Update(summary);
        Assert.Equal([false, true, true], career.TechTree.Techs.Select(node => node.IsNew));

        career.TechTree.Techs[1].ChooseCommand.Execute(null);
        Assert.Equal([false, false, true], career.TechTree.Techs.Select(node => node.IsNew));

        // The announcements come one after the other: with the first two gone, the one shown names the last one unlocked; a click opens it, its panel at the front, and the announcement goes.
        career.Drawers.OpenPanel(CorePanels.TechTree);
        career.Announcement.Hide();
        career.Announcement.Hide();
        career.OpenAnnouncedTechCommand.Execute(null);

        Assert.Equal("core.third", career.Instruction.TechId);
        Assert.Same(career.Instruction, career.Drawers.Right.ActiveTab?.Content);
        Assert.All(career.TechTree.Techs, node => Assert.False(node.IsNew));
        Assert.False(career.Announcement.IsShown);
    }
}
