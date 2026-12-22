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
/// The Datasheet panel: the part picked among those the player knows, the part the game generates for every part, the part its
/// mod wrote (read like an explanation, English as a fallback), and what the career keeps.
/// </summary>
public sealed class DatasheetTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Clock = "core.clock-module";
    private static readonly TechData Opening = new("core.opening", "core.tech.opening", [], unlockedParts: [new(Cpu, null, SaleMoment.Unlock)]);

    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly NamedValues _values = Values();
    private readonly List<DatasheetViewModel> _panels = [];

    public DatasheetTests() =>
        _localizer.AddTable("en", """
            {
              "core.part.clock-module": "Clock module", "core.part.clock-module.grade.slow": "Slow", "core.part.clock-module.grade.fast": "Fast",
              "core.part.clock-module.frequency": "Frequency", "core.part.breadboard": "Breadboard",
              "core.ui.datasheet.direction.input": "Input", "core.ui.datasheet.direction.bidirectional": "Input and output",
              "core.quantity.frequency": "Highest frequency", "core.ui.datasheet.selector-limit": "{control}: first {positions}",
              "core.ui.money": "${amount}", "core.grade.standard": "Standard"
            }
            """);

    public void Dispose()
    {
        foreach (var panel in _panels)
            panel.Dispose();
        _folder.Dispose();
    }

    private static PartRegistry Registry()
    {
        var parts = Parts();
        parts.Register(ClockModule.Data);
        return parts;
    }

    private DatasheetViewModel Panel(bool sandbox = false, string[]? mods = null)
    {
        var parts = Registry();
        var techs = new TechTree([Opening], parts);
        var manifests = (mods ?? ["core"])
            .Select(id => new ModManifest(id, new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, id)))
            .ToList();
        var loaded = new LoadedMods(manifests, [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), _values);
        var panel = new DatasheetViewModel(PartDatasheets.Load(loaded, _localizer), new KnownParts(parts, techs), parts, sandbox);
        _panels.Add(panel);
        return panel;
    }

    private string Write(string mod, string language, string part, string markdown) =>
        _folder.Write($"{mod}/lang/{language}/parts/{part}.md", markdown);

    private static CareerSummary Career(string[] unlocked, params PartAtGrade[] inventory) => new(
        1, default, ImmutableSortedDictionary.CreateRange(inventory.Select(part => KeyValuePair.Create(part, 1))),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, unlocked));

    private static TopologyPart Placed(string partId, PartStanding standing = PartStanding.Installed) =>
        new(new PlacedPart(1, partId, null, default, [], null), Registry().TryGet(partId, out var part) ? part.Data : Breadboard.Data,
            [], [], 0, 0, standing);

    private static string[] Names(DatasheetViewModel panel) => [.. panel.Choices.Select(choice => choice.PartId)];

    [Fact]
    public void Nothing_is_offered_and_nothing_is_shown_until_the_career_knows_a_part()
    {
        var panel = Panel();

        panel.Update(Career([]));

        Assert.Empty(panel.Choices);
        Assert.Null(panel.Shown);
        Assert.Null(panel.PartId);
        Assert.Null(panel.Generated);
        Assert.Null(panel.Document);
    }

    [Fact]
    public void A_part_a_tech_put_on_sale_a_part_in_the_inventory_and_a_part_in_a_build_are_offered_and_none_is_chosen_for_the_player()
    {
        var panel = Panel();

        panel.Update(Career([Opening.Id], new PartAtGrade(Clock, "slow")));
        panel.OnPartsPlaced([Placed(Board)]);

        Assert.Equal([Board, Clock, Cpu], Names(panel));
        Assert.Equal(["Breadboard", "Clock module", "W65C02S microprocessor"], panel.Choices.Select(choice => choice.Name));
        Assert.Null(panel.Shown);
        Assert.Null(panel.Generated);
    }

    [Fact]
    public void A_ghost_part_in_a_build_is_not_offered()
    {
        var panel = Panel();

        panel.OnPartsPlaced([Placed(Board, PartStanding.Ghost)]);

        Assert.Empty(panel.Choices);
    }

    [Fact]
    public void In_the_Sandbox_every_part_is_offered()
    {
        var panel = Panel(sandbox: true);

        panel.Update(Career([]));

        Assert.Equal([Board, Clock, Cpu], Names(panel));
    }

    [Fact]
    public void A_part_not_offered_cannot_be_chosen()
    {
        var panel = Panel();
        panel.Update(Career([]));

        panel.Choose(Cpu);

        Assert.Null(panel.PartId);
        Assert.False(panel.TryTakeState(out _));
    }

    [Fact]
    public void A_part_with_no_text_still_has_the_part_the_game_generates_from_its_data()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        panel.Shown = panel.Choices.Single();

        Assert.Equal(Cpu, panel.PartId);
        Assert.Null(panel.Document);
        var generated = panel.Generated!;
        Assert.Equal("W65C02S microprocessor", generated.Name);
        Assert.Equal("$8.00", generated.Price);
        Assert.Equal(40, generated.Pins.Count);
        Assert.Equal(new DatasheetPin(1, "VPB", PinKind.PushPull, "core.ui.datasheet.direction.output"), generated.Pins[0]);
        Assert.Equal(new DatasheetPin(2, "RDY", PinKind.Input, "Input"), generated.Pins[1]);
        Assert.Equal("Input and output", generated.Pins.Single(pin => pin.Name == "D3").Direction);
        Assert.Equal(26, generated.Pins.Single(pin => pin.Name == "D7").Number);
        Assert.Empty(generated.Grades);
        var figure = Assert.IsType<Figure>(Assert.Single(generated.Pinout!.Blocks));
        Assert.Equal("pinout", figure.Kind);
        Assert.Equal(40 / 2 * 100 + 100, figure.Drawing.Bounds.Height);
    }

    [Fact]
    public void A_part_with_no_pinout_to_draw_has_no_figure_and_the_rest_stands()
    {
        var panel = Panel(sandbox: true);
        panel.Update(Career([]));

        panel.Choose(Board);

        Assert.NotNull(panel.Generated);
        Assert.Null(panel.Generated.Pinout);
    }

    [Fact]
    public void The_grades_come_with_their_price_and_what_sets_them_apart()
    {
        var panel = Panel(sandbox: true);
        panel.Update(Career([]));

        panel.Choose(Clock);

        var grades = panel.Generated!.Grades;
        Assert.Equal(["Slow", "Fast"], grades.Select(grade => grade.Name));
        Assert.Equal(["$10.00", "$30.00"], grades.Select(grade => grade.Price));
        Assert.Equal(["Highest frequency: 10 Hz", "Frequency: first 4"], grades[0].Differences);
        Assert.Equal(["Highest frequency: 500 Hz"], grades[1].Differences);
    }

    [Fact]
    public void The_text_the_mod_wrote_shows_under_the_generated_part_in_the_format_of_an_explanation()
    {
        Write("core", "en", Cpu, "# W65C02S\n\nA {core.w65c02s.name} for **you**.\n\n```pinout core.w65c02s highlight=40\n```");
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        panel.Choose(Cpu);

        Assert.NotNull(panel.Generated);
        var blocks = panel.Document!.Blocks;
        Assert.Equal(3, blocks.Count);
        Assert.Equal("A W65C02S microprocessor for you.", Text(Assert.IsType<Paragraph>(blocks[1]).Inlines));
        Assert.IsType<Figure>(blocks[2]);
    }

    [Fact]
    public void English_stands_in_when_the_player_s_language_has_no_text()
    {
        Write("core", "en", Cpu, "English text.");
        var panel = Panel();
        panel.Update(Career([Opening.Id]));
        panel.Choose(Cpu);

        _localizer.Language = "fr";

        Assert.Equal("English text.", Text(Assert.IsType<Paragraph>(Assert.Single(panel.Document!.Blocks)).Inlines));
    }

    [Fact]
    public void The_player_s_language_is_read_first()
    {
        Write("core", "en", Cpu, "English text.");
        Write("core", "fr", Cpu, "Texte français.");
        var panel = Panel();
        panel.Update(Career([Opening.Id]));
        panel.Choose(Cpu);
        Assert.Equal("English text.", Text(Assert.IsType<Paragraph>(Assert.Single(panel.Document!.Blocks)).Inlines));

        _localizer.Language = "fr";

        Assert.Equal("Texte français.", Text(Assert.IsType<Paragraph>(Assert.Single(panel.Document!.Blocks)).Inlines));
    }

    [Fact]
    public void A_change_of_language_tells_the_panel_to_read_both_parts_again()
    {
        Write("core", "en", Cpu, "English text.");
        var panel = Panel();
        panel.Update(Career([Opening.Id]));
        panel.Choose(Cpu);
        _ = panel.Document;
        var changed = new List<string?>();
        panel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _localizer.Language = "fr";

        Assert.Contains(nameof(DatasheetViewModel.Document), changed);
        Assert.Contains(nameof(DatasheetViewModel.Generated), changed);
    }

    [Fact]
    public void A_mod_loaded_later_replaces_the_text_of_a_part()
    {
        Write("core", "en", Cpu, "From core.");
        Write("better", "en", Cpu, "From better.");
        var panel = Panel(mods: ["core", "better"]);
        panel.Update(Career([Opening.Id]));

        panel.Choose(Cpu);

        Assert.Equal("From better.", Text(Assert.IsType<Paragraph>(Assert.Single(panel.Document!.Blocks)).Inlines));
    }

    [Fact]
    public void A_text_for_a_part_that_does_not_exist_is_an_error_kept_for_the_mod_list_and_the_mod_still_loads()
    {
        Write("core", "en", "core.nothing", "Nobody reads this.");
        var parts = Registry();
        var mods = new LoadedMods(
            [new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"))],
            [], [], parts, new TechTree([], parts), new Dictionary<string, IFigureKind>(), _values);

        var datasheets = PartDatasheets.Load(mods, _localizer);

        Assert.Contains("there is no part core.nothing", Assert.Single(datasheets.Errors).Error.Reason);
    }

    [Fact]
    public void Choosing_a_part_is_kept_to_save_once_with_the_career()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));
        Assert.False(panel.TryTakeState(out _));

        panel.Choose(Cpu);

        Assert.True(panel.TryTakeState(out var state));
        Assert.Equal(Cpu, state.ShownPart);
        Assert.False(panel.TryTakeState(out _));
    }

    [Fact]
    public void A_saved_career_shows_the_part_its_player_left_once_the_part_is_offered()
    {
        var panel = Panel();
        panel.Restore(new DatasheetPanelState(Cpu));
        Assert.Null(panel.PartId);

        panel.Update(Career([Opening.Id]));

        Assert.Equal(Cpu, panel.PartId);
        Assert.Equal(Cpu, panel.Shown?.PartId);
        Assert.False(panel.TryTakeState(out _));
    }

    [Fact]
    public void A_part_whose_mod_vanished_is_not_offered_nor_shown_and_stays_in_the_save_until_the_player_chooses_another()
    {
        var panel = Panel();
        panel.Restore(new DatasheetPanelState("gone.part"));

        panel.Update(Career([Opening.Id], new PartAtGrade("gone.part", null)));

        Assert.DoesNotContain("gone.part", Names(panel));
        Assert.Null(panel.PartId);
        Assert.Null(panel.Generated);
        Assert.False(panel.TryTakeState(out _));

        panel.Choose(Cpu);
        Assert.True(panel.TryTakeState(out var state));
        Assert.Equal(Cpu, state.ShownPart);
    }
}
