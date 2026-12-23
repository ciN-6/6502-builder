using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The Datasheets: the menu of the parts the player knows, one panel for each part with the part the game generates for every
/// part and the part its mod wrote (read like an explanation, English as a fallback).
/// </summary>
public sealed class DatasheetTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Clock = "core.clock-module";
    private static readonly TechData Opening = new("core.opening", "core.tech.opening", [], unlockedParts: [new(Cpu, null, SaleMoment.Unlock)]);

    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly NamedValues _values = Values();
    private readonly List<DatasheetsViewModel> _catalogs = [];
    private readonly List<string> _opened = [];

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
        foreach (var catalog in _catalogs)
            catalog.Dispose();
        _folder.Dispose();
    }

    private static PartRegistry Registry()
    {
        var parts = Parts();
        parts.Register(ClockModule.Data);
        return parts;
    }

    private DatasheetsViewModel Panel(bool sandbox = false, string[]? mods = null)
    {
        var parts = Registry();
        var techs = new TechTree([Opening], parts);
        var manifests = (mods ?? ["core"])
            .Select(id => new ModManifest(id, new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, id)))
            .ToList();
        var loaded = new LoadedMods(manifests, [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), _values);
        var catalog = new DatasheetsViewModel(PartDatasheets.Load(loaded, _localizer), new KnownParts(parts, techs), parts, _opened.Add, sandbox);
        _catalogs.Add(catalog);
        return catalog;
    }

    private string Write(string mod, string language, string part, string markdown) =>
        _folder.Write($"{mod}/lang/{language}/parts/{part}.md", markdown);

    private static CareerSummary Career(string[] unlocked, params PartAtGrade[] inventory) => new(
        1, default, ImmutableSortedDictionary.CreateRange(inventory.Select(part => KeyValuePair.Create(part, 1))),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, unlocked));

    private static TopologyPart Placed(string partId, PartStanding standing = PartStanding.Installed) =>
        new(new PlacedPart(1, partId, null, default, [], null), Registry().TryGet(partId, out var part) ? part.Data : Breadboard.Data,
            [], [], 0, 0, standing);

    private static string[] Names(DatasheetsViewModel panel) => [.. panel.Menu.Select(choice => choice.PartId)];

    private DatasheetViewModel Shown(DatasheetsViewModel catalog, string partId) => catalog.Panel(partId)!;

    [Fact]
    public void Nothing_is_offered_and_the_menu_is_disabled_until_the_career_knows_a_part()
    {
        var panel = Panel();

        panel.Update(Career([]));

        Assert.Empty(panel.Menu);
        Assert.False(panel.HasParts);
    }

    [Fact]
    public void A_part_a_tech_put_on_sale_a_part_in_the_inventory_and_a_part_in_a_build_are_listed_by_name_with_no_search()
    {
        var panel = Panel();

        panel.Update(Career([Opening.Id], new PartAtGrade(Clock, "slow")));
        panel.OnPartsPlaced([Placed(Board)]);

        Assert.True(panel.HasParts);
        Assert.Equal([Board, Clock, Cpu], Names(panel));
        Assert.Equal(["Breadboard", "Clock module", "W65C02S microprocessor"], panel.Menu.Select(choice => choice.Name));
        Assert.All(panel.Menu, item => Assert.False(item.IsOpen));
    }

    [Fact]
    public void The_menu_is_in_the_order_of_the_names_of_the_player_s_language_and_is_translated_with_it()
    {
        _localizer.AddTable("fr", """{ "core.part.breadboard": "Plaque", "core.part.clock-module": "Module d'horloge" }""");
        var panel = Panel(sandbox: true);
        panel.Update(Career([]));

        _localizer.Language = "fr";

        Assert.Contains("Plaque", panel.Menu.Select(item => item.Name));
        Assert.Equal(panel.Menu.Select(item => item.Name).Order(StringComparer.Create(_localizer.Culture, ignoreCase: true)), panel.Menu.Select(item => item.Name));
    }

    [Fact]
    public void A_ghost_part_in_a_build_is_not_offered()
    {
        var panel = Panel();

        panel.OnPartsPlaced([Placed(Board, PartStanding.Ghost)]);

        Assert.Empty(panel.Menu);
    }

    [Fact]
    public void In_the_Sandbox_every_part_is_offered()
    {
        var panel = Panel(sandbox: true);

        panel.Update(Career([]));

        Assert.Equal([Board, Clock, Cpu], Names(panel));
    }

    [Fact]
    public void Choosing_a_line_asks_to_open_the_Datasheet_of_its_part()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        panel.Menu.Single().ChooseCommand.Execute(null);

        Assert.Equal([Cpu], _opened);
    }

    [Fact]
    public void The_lines_of_the_Datasheets_open_are_ticked()
    {
        var panel = Panel(sandbox: true);
        panel.Update(Career([]));

        panel.SetOpen([Clock]);

        Assert.Equal([(Board, false), (Clock, true), (Cpu, false)], panel.Menu.Select(item => (item.PartId, item.IsOpen)));
        panel.Update(Career([Opening.Id]));
        Assert.True(panel.Menu.Single(item => item.PartId == Clock).IsOpen);
    }

    [Fact]
    public void A_panel_exists_for_a_part_a_mod_gives_and_not_for_a_part_no_mod_gives()
    {
        var panel = Panel();

        Assert.Equal(Cpu, panel.Panel(Cpu)!.PartId);
        Assert.Same(panel.Panel(Cpu), panel.Panel(Cpu));
        Assert.Null(panel.Panel("gone.part"));
    }

    [Fact]
    public void The_panel_of_a_part_is_defined_by_the_part_s_name_in_the_right_drawer_with_one_zoom_for_all_Datasheets()
    {
        var panel = Panel();

        var definition = panel.Define(CorePanels.DatasheetOf(Cpu))!;

        Assert.Equal(CorePanels.DatasheetOf(Cpu), definition.Id);
        Assert.Equal("core.part.w65c02s", definition.TitleKey, ignoreCase: false);
        Assert.Equal(DrawerSide.Right, definition.DefaultDrawer);
        Assert.Equal(CorePanels.DatasheetZoom, definition.ZoomId);
        Assert.Null(panel.Define(CorePanels.DatasheetOf("gone.part")));
        Assert.Null(panel.Define(CorePanels.Calculator));
    }

    [Fact]
    public void A_part_with_no_text_still_has_the_part_the_game_generates_from_its_data()
    {
        var panel = Shown(Panel(), Cpu);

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
        var panel = Shown(Panel(), Board);

        Assert.NotNull(panel.Generated);
        Assert.Null(panel.Generated.Pinout);
    }

    [Fact]
    public void The_grades_come_with_their_price_and_what_sets_them_apart()
    {
        var grades = Shown(Panel(), Clock).Generated!.Grades;

        Assert.Equal(["Slow", "Fast"], grades.Select(grade => grade.Name));
        Assert.Equal(["$10.00", "$30.00"], grades.Select(grade => grade.Price));
        Assert.Equal(["Highest frequency: 10 Hz", "Frequency: first 4"], grades[0].Differences);
        Assert.Equal(["Highest frequency: 500 Hz"], grades[1].Differences);
    }

    [Fact]
    public void The_text_the_mod_wrote_shows_under_the_generated_part_in_the_format_of_an_explanation()
    {
        Write("core", "en", Cpu, "# W65C02S\n\nA {core.w65c02s.name} for **you**.\n\n```pinout core.w65c02s highlight=40\n```");
        var panel = Shown(Panel(), Cpu);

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
        var panel = Shown(Panel(), Cpu);

        _localizer.Language = "fr";

        Assert.Equal("English text.", Text(Assert.IsType<Paragraph>(Assert.Single(panel.Document!.Blocks)).Inlines));
    }

    [Fact]
    public void The_player_s_language_is_read_first()
    {
        Write("core", "en", Cpu, "English text.");
        Write("core", "fr", Cpu, "Texte français.");
        var panel = Shown(Panel(), Cpu);
        Assert.Equal("English text.", Text(Assert.IsType<Paragraph>(Assert.Single(panel.Document!.Blocks)).Inlines));

        _localizer.Language = "fr";

        Assert.Equal("Texte français.", Text(Assert.IsType<Paragraph>(Assert.Single(panel.Document!.Blocks)).Inlines));
    }

    [Fact]
    public void A_change_of_language_tells_the_panel_to_read_both_parts_again()
    {
        Write("core", "en", Cpu, "English text.");
        var panel = Shown(Panel(), Cpu);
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
        var panel = Shown(Panel(mods: ["core", "better"]), Cpu);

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
}
