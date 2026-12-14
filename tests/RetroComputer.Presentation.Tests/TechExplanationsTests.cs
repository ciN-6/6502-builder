using System.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>The explanation files of the mods loaded: last mod wins, language fallback, errors kept, raw text.</summary>
public sealed class TechExplanationsTests : IDisposable
{
    private const string Tech = "core.first";
    private readonly TemporaryFolder _folder = new();
    private readonly List<ModManifest> _mods = [];
    private readonly Localizer _localizer = Localizer();
    private readonly NamedValues _values = Values();

    public void Dispose() => _folder.Dispose();

    private void Mod(string id) =>
        _mods.Add(new ModManifest(id, new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, id)));

    private string Explanation(string mod, string language, string tech, string markdown) =>
        _folder.Write($"{mod}/lang/{language}/techs/{tech}.md", markdown);

    private TechExplanations Load()
    {
        var parts = Parts();
        var techs = new TechTree([new TechData(Tech, "core.tech.first", []), new TechData("core.second", "core.tech.second", [])], parts);
        var mods = new LoadedMods(_mods, [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), _values);
        return TechExplanations.Load(mods, _localizer);
    }

    private static string FirstText(ExplanationDocument? document) =>
        Text(Assert.IsType<Paragraph>(Assert.Single(document!.Blocks)).Inlines);

    [Fact]
    public void An_explanation_is_read_from_the_mod_s_language_folder()
    {
        Mod("core");
        Explanation("core", "en", Tech, "Plug it in.");

        var explanations = Load();

        Assert.Equal("Plug it in.", FirstText(explanations.Document(Tech)));
        Assert.Empty(explanations.Errors);
        Assert.Null(explanations.Document("core.second"));
    }

    [Fact]
    public void A_mod_loaded_later_replaces_the_explanation_of_a_tech_in_the_same_language()
    {
        Mod("core");
        Mod("better");
        Explanation("core", "en", Tech, "Plug it in.");
        Explanation("better", "en", Tech, "Plug it in, gently.");

        Assert.Equal("Plug it in, gently.", FirstText(Load().Document(Tech)));
    }

    [Fact]
    public void The_player_s_language_is_read_first_and_a_missing_one_falls_back_to_English()
    {
        Mod("core");
        Mod("french");
        Explanation("core", "en", Tech, "Plug it in.");
        Explanation("core", "en", "core.second", "Clock it.");
        Explanation("french", "fr", Tech, "Branchez-le.");
        var explanations = Load();

        _localizer.Language = "fr";

        Assert.Equal("Branchez-le.", FirstText(explanations.Document(Tech)));
        Assert.Equal("Clock it.", FirstText(explanations.Document("core.second")));
    }

    [Fact]
    public void An_invalid_file_is_kept_as_an_error_of_its_mod_and_the_English_explanation_is_shown_instead()
    {
        Mod("core");
        Mod("french");
        Explanation("core", "en", Tech, "Plug it in.");
        var file = Explanation("french", "fr", Tech, "Branchez le\n[W65C02S](part:core.nothing).");
        var explanations = Load();

        var error = Assert.Single(explanations.Errors);
        Assert.Equal(("french", file, 2, 1), (error.ModId, error.Error.File, error.Error.Line, error.Error.Column));
        _localizer.Language = "fr";
        Assert.Equal("Plug it in.", FirstText(explanations.Document(Tech)));
    }

    [Fact]
    public void An_invalid_file_with_no_valid_English_explanation_is_shown_as_its_raw_text()
    {
        Mod("mod");
        Explanation("mod", "en", Tech, "See <b>this</b>.");
        var explanations = Load();

        var raw = Assert.IsType<RawText>(Assert.Single(explanations.Document(Tech)!.Blocks));

        Assert.Equal("See <b>this</b>.", raw.Text);
        Assert.Equal(2, explanations.Errors.Count);
    }

    [Fact]
    public void An_explanation_of_a_tech_that_does_not_exist_is_an_error()
    {
        Mod("mod");
        var file = Explanation("mod", "en", "core.nothing", "Nothing.");

        var error = Assert.Single(Load().Errors).Error;

        Assert.Equal((file, 1, 1), (error.File, error.Line, error.Column));
        Assert.Contains("core.nothing", error.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void The_techs_missing_an_explanation_are_listed_by_language()
    {
        Mod("core");
        Explanation("core", "en", Tech, "Plug it in.");
        Explanation("core", "en", "core.second", "Clock it.");
        Explanation("core", "fr", Tech, "Branchez-le.");

        var explanations = Load();

        Assert.Equal(["en", "fr"], explanations.Languages);
        Assert.Empty(explanations.Missing("en"));
        Assert.Equal(["core.second"], explanations.Missing("fr"));
        Assert.Equal(["core.first", "core.second"], explanations.Missing("de"));
    }

    [Fact]
    public void A_shown_explanation_is_read_once_then_again_only_when_the_language_or_a_named_value_changes()
    {
        Mod("core");
        Explanation("core", "en", Tech, "It costs {core.w65c02s.price}.");
        Explanation("core", "fr", Tech, "Il coûte {core.w65c02s.price}.");
        using var explanation = new TechExplanation(Load(), Tech);
        var notified = new List<string?>();
        ((INotifyPropertyChanged)explanation).PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        var first = explanation.Document;
        Assert.Same(first, explanation.Document);
        Assert.Equal("It costs $ 8.00.", FirstText(first));

        _localizer.Language = "fr";
        Assert.Equal("Il coûte 8,00 $.", FirstText(explanation.Document));

        _values.Set(NamedValue.Money("core.w65c02s.price", new Money(950)));
        Assert.Equal("Il coûte 9,50 $.", FirstText(explanation.Document));
        Assert.Equal([nameof(TechExplanation.Document), nameof(TechExplanation.Document)], notified);
    }
}
