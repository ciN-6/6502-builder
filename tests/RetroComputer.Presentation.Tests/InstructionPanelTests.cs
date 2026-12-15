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
/// of the last one unlocked; it follows the language.
/// </summary>
public sealed class InstructionPanelTests : IDisposable
{
    private const string First = "core.first", Second = "core.second", Third = "core.third";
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

        var parts = Parts();
        var techs = new TechTree(
            [new TechData(First, "core.tech.first", []), new TechData(Second, "core.tech.second", []), new TechData(Third, "core.tech.third", [])],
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
        version, default, ImmutableSortedDictionary.Create<string, int>(StringComparer.Ordinal),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, unlocked), ImmutableSortedDictionary.Create<string, string>(StringComparer.Ordinal));

    [Fact]
    public void Before_any_tech_unlocks_the_panel_shows_no_explanation()
    {
        Assert.Null(_panel.TechId);
        Assert.Null(_panel.Document);
    }

    [Fact]
    public void The_tech_shown_follows_the_techs_unlocked_the_last_one_shown()
    {
        _panel.OnTechUnlocked(First);
        Assert.Equal(First, _panel.TechId);
        Assert.Equal("Seat the W65C02S.", ShownText());

        _notified.Clear();
        _panel.OnTechUnlocked(Second);

        Assert.Equal(Second, _panel.TechId);
        Assert.Equal("Hold RESB high.", ShownText());
        Assert.Contains(nameof(InstructionPanelViewModel.Document), _notified);
    }

    [Fact]
    public void A_career_shown_with_techs_already_unlocked_shows_the_last_one_in_the_tree_s_order()
    {
        _panel.Update(Summary(1, Second, First));
        Assert.Equal(Second, _panel.TechId);

        // Once a tech is shown, the summary changes nothing: the unlocks do.
        _panel.Update(Summary(2, First, Second, Third));
        Assert.Equal(Second, _panel.TechId);
        _panel.OnTechUnlocked(Third);
        Assert.Equal(Third, _panel.TechId);
    }

    [Fact]
    public void The_choices_are_the_techs_unlocked_in_the_tree_s_order_by_name_the_one_shown_selected()
    {
        Assert.Empty(_panel.Choices);
        Assert.Null(_panel.Shown);

        _panel.Update(Summary(1, Third, First));

        Assert.Equal([First, Third], _panel.Choices.Select(choice => choice.TechId));
        Assert.Equal(["First", "Third"], _panel.Choices.Select(choice => choice.Name));
        Assert.Equal(Third, _panel.Shown?.TechId);

        // A tech unlocked joins them at once, before the next summary says so.
        _panel.OnTechUnlocked(Second);
        Assert.Equal([First, Second, Third], _panel.Choices.Select(choice => choice.TechId));
        Assert.Equal(Second, _panel.Shown?.TechId);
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
        Assert.Equal(Second, _panel.TechId);

        _panel.Shown = _panel.Choices[0];

        Assert.Equal(First, _panel.TechId);
        Assert.Equal("Seat the W65C02S.", ShownText());
        Assert.Equal(First, _panel.Shown?.TechId);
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

        // Refused, it is no choice: the next unlock is still shown.
        _panel.OnTechUnlocked(Third);
        Assert.Equal(Third, _panel.TechId);
    }

    [Fact]
    public void Switching_the_language_rebuilds_the_document_in_the_new_language()
    {
        _panel.OnTechUnlocked(Second);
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
        _panel.OnTechUnlocked(Second);
        _panel.OnTechUnlocked(First);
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
