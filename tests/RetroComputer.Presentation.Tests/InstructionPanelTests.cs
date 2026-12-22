using System.Collections.Immutable;
using System.ComponentModel;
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
/// The Instruction panel: the explanation of the tech the player chose among those unlocked, or until they choose one,
/// of the first one unlocked; it follows the language. A tech unlocked is marked as new until the player opens it.
/// </summary>
public sealed class InstructionPanelTests : IDisposable
{
    private const string First = "core.first", Second = "core.second", Third = "core.third", Sectioned = "core.sectioned";
    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly List<ReferenceTarget?> _highlighted = [];
    private readonly InstructionPanelViewModel _panel;
    private readonly List<string?> _notified = [];

    public InstructionPanelTests()
    {
        _folder.Write($"core/lang/en/techs/{First}.md", "Seat the [W65C02S](part:core.w65c02s).");
        _folder.Write($"core/lang/en/techs/{Second}.md", "Hold [RESB](pin:core.w65c02s/40) high.");
        _folder.Write($"core/lang/fr/techs/{Second}.md", "Tenez [RESB](pin:core.w65c02s/40) haut.");
        _folder.Write($"core/lang/en/techs/{Third}.md", "Clock it.");
        _folder.Write($"core/lang/en/techs/{Sectioned}.md", "# Title\n\nIntro.\n\n## One\n\nA.\n\n## Two\n\nB.\n\n## Three\n\nC.");
        _folder.Write($"core/lang/fr/techs/{Sectioned}.md", "# Titre\n\nIntro.\n\n## Un\n\nA.\n\n## Deux\n\nB.\n\n## Trois\n\nC.");

        var parts = Parts();
        var techs = new TechTree(
            [new TechData(First, "core.tech.first", []), new TechData(Second, "core.tech.second", []), new TechData(Third, "core.tech.third", []), new TechData(Sectioned, "core.tech.sectioned", [])],
            parts);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), Values());

        _localizer.AddTable("en", """{ "core.tech.first": "First", "core.tech.second": "Second", "core.tech.third": "Third" }""");
        _localizer.AddTable("fr", """{ "core.tech.first": "Première" }""");
        _panel = new InstructionPanelViewModel(TechExplanations.Load(mods, _localizer), _highlighted.Add, techs);
        ((INotifyPropertyChanged)_panel).PropertyChanged += (_, e) => _notified.Add(e.PropertyName);
    }

    public void Dispose()
    {
        _panel.Dispose();
        _folder.Dispose();
    }

    private string ShownText() => Text(Assert.IsType<Paragraph>(Assert.Single(_panel.Document!.Blocks)).Inlines);

    private static CareerSummary Summary(long version, params string[] unlocked) => new(
        version, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, unlocked));

    [Fact]
    public void A_tech_shown_for_the_first_time_opens_only_its_first_section()
    {
        _panel.Update(Summary(1, Sectioned));

        Assert.Equal(3, _panel.SectionCount);
        Assert.Equal([0], _panel.OpenSections);
    }

    [Fact]
    public void Opening_a_section_keeps_the_others_open_and_closing_it_closes_only_it()
    {
        _panel.Update(Summary(1, Sectioned));
        _notified.Clear();

        _panel.SetSectionOpen(2, true);
        Assert.Equal([0, 2], _panel.OpenSections);
        Assert.Contains(nameof(InstructionPanelViewModel.OpenSections), _notified);

        _panel.SetSectionOpen(0, false);
        Assert.Equal([2], _panel.OpenSections);
    }

    [Fact]
    public void The_sections_open_are_remembered_per_tech_across_a_change_of_tech_and_of_language()
    {
        _panel.Update(Summary(1, First, Sectioned));
        _panel.Choose(Sectioned);
        _panel.SetSectionOpen(1, true);
        _panel.SetSectionOpen(0, false);

        _panel.Choose(First);
        Assert.Empty(_panel.OpenSections);
        _panel.Choose(Sectioned);
        Assert.Equal([1], _panel.OpenSections);

        _localizer.Language = "fr";
        Assert.Equal([1], _panel.OpenSections);
        Assert.Equal(3, _panel.SectionCount);
    }

    [Fact]
    public void The_sections_open_make_the_round_trip_through_the_state_to_save()
    {
        _panel.Update(Summary(1, Sectioned));
        _panel.TryTakeState(out _);
        _panel.SetSectionOpen(2, true);
        _panel.SetSectionOpen(0, false);

        Assert.True(_panel.TryTakeState(out var state));
        Assert.Equal([2], state.OpenSections![Sectioned]);

        var other = new InstructionPanelViewModel(null);
        other.Restore(state);
        other.Dispose();
        _panel.SetSectionOpen(1, true);
        _panel.Restore(state);
        Assert.Equal([2], _panel.OpenSections);
    }

    [Fact]
    public void A_rank_the_explanation_does_not_have_is_ignored_and_an_explanation_without_sections_has_none()
    {
        _panel.Restore(new InstructionPanelState(Sectioned, [], new Dictionary<string, IReadOnlyList<int>> { [Sectioned] = [1, 9] }));
        _panel.Update(Summary(1, First, Sectioned));
        Assert.Equal([1], _panel.OpenSections);
        _panel.TryTakeState(out _);

        _panel.SetSectionOpen(7, true);
        Assert.Equal([1], _panel.OpenSections);
        Assert.False(_panel.TryTakeState(out _));

        _panel.Choose(First);
        _panel.TryTakeState(out _);
        _panel.SetSectionOpen(0, true);
        Assert.Equal(0, _panel.SectionCount);
        Assert.Empty(_panel.OpenSections);
        Assert.False(_panel.TryTakeState(out _));
    }

    [Fact]
    public void Before_any_tech_unlocks_the_panel_shows_no_explanation()
    {
        Assert.Null(_panel.TechId);
        Assert.Null(_panel.Document);
    }

    [Fact]
    public void A_new_career_shows_the_first_tech_unlocked_in_the_tree_s_order_and_an_unlock_does_not_change_it()
    {
        _panel.OnTechUnlocked(Second);
        _panel.OnTechUnlocked(First);
        _panel.Update(Summary(1, First, Second));
        Assert.Equal(First, _panel.TechId);
        Assert.Equal("Seat the W65C02S.", ShownText());

        _notified.Clear();
        _panel.OnTechUnlocked(Third);
        _panel.Update(Summary(2, First, Second, Third));

        Assert.Equal(First, _panel.TechId);
        Assert.DoesNotContain(nameof(InstructionPanelViewModel.Document), _notified);
    }

    [Fact]
    public void The_choices_are_the_techs_unlocked_in_the_tree_s_order_by_name_the_one_shown_selected()
    {
        Assert.Empty(_panel.Choices);
        Assert.Null(_panel.Shown);

        _panel.Update(Summary(1, Third, First));

        Assert.Equal([First, Third], _panel.Choices.Select(choice => choice.TechId));
        Assert.Equal(["First", "Third"], _panel.Choices.Select(choice => choice.Name));
        Assert.Equal(First, _panel.Shown?.TechId);

        // A tech unlocked joins them at once, before the next summary says so.
        _panel.OnTechUnlocked(Second);
        Assert.Equal([First, Second, Third], _panel.Choices.Select(choice => choice.TechId));
        Assert.Equal(First, _panel.Shown?.TechId);
    }

    private IEnumerable<string> MarkedChoices() => _panel.Choices.Where(choice => choice.IsNew).Select(choice => choice.TechId);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_tech_unlocked_is_marked_as_new_until_it_is_opened_the_one_shown_at_the_start_is_not(bool eventsFirst)
    {
        if (!eventsFirst)
            _panel.Update(Summary(1, First, Second));
        _panel.OnTechUnlocked(First);
        _panel.OnTechUnlocked(Second);
        _panel.Update(Summary(1, First, Second));

        Assert.Equal([Second], _panel.NewTechs);
        Assert.Equal([Second], MarkedChoices());

        _localizer.Language = "fr";
        Assert.Equal([Second], MarkedChoices());

        _panel.Shown = _panel.Choices[1];
        Assert.Empty(_panel.NewTechs);
        Assert.Empty(MarkedChoices());
    }

    [Fact]
    public void Techs_already_unlocked_when_a_career_comes_back_are_not_marked()
    {
        _panel.Update(Summary(1, First, Second));

        Assert.Empty(_panel.NewTechs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_career_comes_back_showing_the_tech_left_and_its_marks_whichever_of_the_event_and_the_snapshot_comes_first(bool eventFirst)
    {
        var state = new InstructionPanelState(Second, [Third]);
        if (eventFirst)
            _panel.Restore(state);
        _panel.Update(Summary(1, First, Second, Third));
        if (!eventFirst)
            _panel.Restore(state);

        Assert.Equal(Second, _panel.TechId);
        Assert.Equal([Third], _panel.NewTechs);
        Assert.Equal([Third], MarkedChoices());
        Assert.False(_panel.TryTakeState(out _));
    }

    [Fact]
    public void A_tech_left_shown_that_no_longer_exists_gives_way_to_the_first_one_unlocked()
    {
        _panel.Restore(new InstructionPanelState("some-mod.retired", []));
        _panel.Update(Summary(1, First, Second, "some-mod.retired"));

        Assert.Equal(First, _panel.TechId);
    }

    [Fact]
    public void The_state_to_save_is_given_once_after_each_change()
    {
        _panel.Update(Summary(1, First));
        _panel.OnTechUnlocked(Second);
        Assert.True(_panel.TryTakeState(out var state));
        Assert.Equal(First, state.ShownTech);
        Assert.Equal([Second], state.NewTechs);
        Assert.False(_panel.TryTakeState(out _));

        _panel.Choose(Second);
        Assert.True(_panel.TryTakeState(out state));
        Assert.Equal(Second, state.ShownTech);
        Assert.Empty(state.NewTechs);
    }

    [Fact]
    public void The_choices_follow_the_language()
    {
        _panel.Update(Summary(1, First));

        _localizer.Language = "fr";

        Assert.Equal("Première", Assert.Single(_panel.Choices).Name);
        Assert.Equal(First, _panel.Shown?.TechId);
    }

    [Fact]
    public void Choosing_a_tech_in_the_panel_shows_its_explanation()
    {
        _panel.Update(Summary(1, First, Second));
        Assert.Equal(First, _panel.TechId);

        _panel.Shown = _panel.Choices[1];

        Assert.Equal(Second, _panel.TechId);
        Assert.Equal("Hold RESB high.", ShownText());
        Assert.Equal(Second, _panel.Shown?.TechId);
    }

    [Fact]
    public void An_unlock_after_the_player_chose_a_tech_leaves_the_tech_shown()
    {
        _panel.Update(Summary(1, First, Second));
        _panel.Choose(First);
        _notified.Clear();

        _panel.OnTechUnlocked(Third);
        _panel.Update(Summary(2, First, Second, Third));

        Assert.Equal(First, _panel.TechId);
        Assert.Equal("Seat the W65C02S.", ShownText());
        Assert.DoesNotContain(nameof(InstructionPanelViewModel.Document), _notified);
        Assert.Equal([First, Second, Third], _panel.Choices.Select(choice => choice.TechId));
    }

    [Fact]
    public void A_locked_tech_cannot_be_chosen()
    {
        _panel.Update(Summary(1, First));

        _panel.Choose(Second);
        Assert.Equal(First, _panel.TechId);
    }

    [Fact]
    public void Switching_the_language_rebuilds_the_document_in_the_new_language()
    {
        _panel.Update(Summary(1, Second));
        var english = _panel.Document;
        _notified.Clear();

        _localizer.Language = "fr";

        Assert.Equal([nameof(InstructionPanelViewModel.Document)], _notified.Where(name => name == nameof(InstructionPanelViewModel.Document)));
        Assert.NotSame(english, _panel.Document);
        Assert.Equal("Tenez RESB haut.", ShownText());
    }

    [Fact]
    public void The_explanation_left_behind_no_longer_follows_the_language()
    {
        _panel.Update(Summary(1, First, Second));
        _panel.Choose(Second);
        _notified.Clear();

        _localizer.Language = "fr";

        // Only the explanation shown tells the panel; the one left behind was let go.
        Assert.Equal([nameof(InstructionPanelViewModel.Document)], _notified.Where(name => name == nameof(InstructionPanelViewModel.Document)));
    }

    [Fact]
    public void Hovering_a_reference_highlights_what_it_points_at_and_leaving_it_lets_go()
    {
        var resb = new ReferenceTarget("core.w65c02s", 40);

        _panel.Hover(resb);
        Assert.Equal(resb, _panel.Hovered);
        _panel.Hover(resb);
        _panel.Hover(null);

        Assert.Equal([resb, null], _highlighted);
        Assert.Null(_panel.Hovered);
    }
}
