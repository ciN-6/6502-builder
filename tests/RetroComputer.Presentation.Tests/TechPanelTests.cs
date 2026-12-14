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

/// <summary>The Tech panel: the explanation of the current tech, which follows the techs unlocked and the language.</summary>
public sealed class TechPanelTests : IDisposable
{
    private const string First = "core.first", Second = "core.second", Third = "core.third";
    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly List<ReferenceTarget?> _highlighted = [];
    private readonly TechPanelViewModel _panel;
    private readonly List<string?> _notified = [];

    public TechPanelTests()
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

        _panel = new TechPanelViewModel(TechExplanations.Load(mods, _localizer), _highlighted.Add);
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
        Assert.Contains(nameof(TechPanelViewModel.Document), _notified);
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
    public void A_tech_chosen_by_the_tech_tree_is_shown_until_another_unlocks()
    {
        _panel.OnTechUnlocked(Second);

        _panel.Show(First);
        Assert.Equal("Seat the W65C02S.", ShownText());

        _panel.OnTechUnlocked(Third);
        Assert.Equal("Clock it.", ShownText());
    }

    [Fact]
    public void Switching_the_language_rebuilds_the_document_in_the_new_language()
    {
        _panel.OnTechUnlocked(Second);
        var english = _panel.Document;
        _notified.Clear();

        _localizer.Language = "fr";

        Assert.Equal([nameof(TechPanelViewModel.Document)], _notified);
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
        Assert.Equal([nameof(TechPanelViewModel.Document)], _notified);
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
