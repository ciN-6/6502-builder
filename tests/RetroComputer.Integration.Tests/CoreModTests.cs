using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Integration.Tests;

/// <summary>The core mod, copied beside the tests by the build and loaded by the real mod loader as any mod.</summary>
public sealed class CoreModTests
{
    private static LoadedMods Loaded => CoreMod.Loaded;

    private static string CoreFolder => Loaded.Mods.Single(mod => mod.Id == "core").Folder;

    [Fact]
    public void The_core_mod_loads_its_parts_and_its_first_tech()
    {
        Assert.Equal(["core"], Loaded.Mods.Select(mod => mod.Id));
        Assert.Empty(Loaded.Refused);
        Assert.Empty(Loaded.Conflicts);
        Assert.Equal(
            ["core.breadboard", "core.power-module", "core.w65c02s", "core.wire"],
            Loaded.Parts.Parts.Select(part => part.Data.Id));
        Assert.Equal(["core.the-bare-processor"], Loaded.Techs.Techs.Select(tech => tech.Id));
    }

    [Fact]
    public void The_core_mod_s_class_declares_the_pinout_figure_kind()
    {
        Assert.Equal(["pinout"], Loaded.FigureKinds.Keys);
        Assert.Equal("mod:core", AssemblyLoadContext.GetLoadContext(Loaded.FigureKinds["pinout"].GetType().Assembly)?.Name);
    }

    [Fact]
    public void The_core_mod_targets_the_contract_the_game_runs()
    {
        Assert.Equal(ContractVersion.Current, Loaded.Mods.Single().Contract);
    }

    [Fact]
    public void Core_chips_live_in_the_mod_s_own_load_context_and_implement_the_game_s_own_chip_interface()
    {
        Assert.True(Loaded.Parts.TryGet("core.w65c02s", out var cpu));

        var chip = cpu.CreateChip();

        Assert.NotNull(chip);
        var context = AssemblyLoadContext.GetLoadContext(chip.GetType().Assembly);
        Assert.Equal("mod:core", context?.Name);
        Assert.Contains(typeof(IChip), chip.GetType().GetInterfaces());
        Assert.NotSame(chip, cpu.CreateChip());
    }

    [Theory]
    [InlineData("RetroComputer.Mods.Core.Cpu.W65C02S")]
    [InlineData("RetroComputer.Mods.Core.Breadboard")]
    [InlineData("RetroComputer.Mods.Core.PowerModule")]
    public void A_core_part_s_data_file_and_its_class_describe_the_same_part(string type)
    {
        var assembly = Loaded.Parts.Parts.Select(part => part.CreateChip()).OfType<IChip>().First().GetType().Assembly;
        var declared = (PartData)assembly.GetType(type, throwOnError: true)!
            .GetProperty("Data", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

        Assert.True(Loaded.Parts.TryGet(declared.Id, out var loaded));
        var data = loaded.Data;
        Assert.Equal((declared.NameKey, declared.Price, declared.Package), (data.NameKey, data.Price, data.Package));
        Assert.Equal(declared.Pins, data.Pins);
        Assert.Equal(declared.Holes, data.Holes);
        Assert.Equal(declared.HoleGroups.Select(group => group.Holes), data.HoleGroups.Select(group => group.Holes));
        Assert.Same(declared.Opcodes, data.Opcodes);
        Assert.Equal(declared.Drawing?.GetType(), data.Drawing?.GetType());
    }

    [Fact]
    public void The_bare_processor_gives_the_first_parts_and_20_with_no_unlock_condition()
    {
        Assert.True(Loaded.Techs.TryGet("core.the-bare-processor", out var tech));

        Assert.Empty(tech.UnlockConditions);
        Assert.Equal(
            [new("core.w65c02s", 1), new("core.breadboard", 1), new("core.power-module", 1), new("core.wire", 60)],
            tech.Batch);
        Assert.Equal(new Money(2000), tech.Money);
        Assert.Equal(1, tech.SimulationSpeedCeiling);
        Assert.Empty(tech.Validations);
    }

    [Fact]
    public void Every_part_and_tech_of_core_has_an_English_name()
    {
        var english = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(CoreFolder, "lang", "en.json")))!;
        var keys = Loaded.Parts.Parts.Select(part => part.Data.NameKey).Concat(Loaded.Techs.Techs.Select(tech => tech.NameKey));

        Assert.All(keys, key => Assert.True(english.ContainsKey(key), $"No English text for {key}"));
    }

    [Fact]
    public void Every_explanation_of_core_reads_with_no_error()
    {
        var explanations = Explanations();

        Assert.True(explanations.Errors.Count == 0, string.Join(Environment.NewLine, explanations.Errors.Select(error => error.Error)));
    }

    [Fact]
    public void No_tech_of_core_misses_an_explanation_in_a_language_core_ships()
    {
        var explanations = Explanations();
        var languages = explanations.Languages.Append(Localizer.English).Distinct();

        var missing = languages
            .SelectMany(language => explanations.Missing(language).Select(tech => $"{language}: {tech}"))
            .ToList();

        Assert.True(missing.Count == 0, "Explanations missing: " + string.Join(", ", missing));
    }

    [Fact]
    public void The_bare_processor_s_explanation_draws_the_pinout_of_its_processor_and_references_its_parts()
    {
        var document = Explanations().Document("core.the-bare-processor")!;

        var figure = Assert.Single(document.Blocks.OfType<Figure>());
        Assert.Equal(("pinout", "core.w65c02s highlight=2,4,6,8,21,36,38"), (figure.Kind, figure.Arguments));
        Assert.Contains(new ReferenceTarget("core.w65c02s", 8), References(document.Blocks));
        Assert.Contains(new ReferenceTarget("core.power-module"), References(document.Blocks));
    }

    private static TechExplanations Explanations()
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        return TechExplanations.Load(Loaded, localizer);
    }

    private static IEnumerable<ReferenceTarget> References(IEnumerable<ExplanationBlock> blocks) => blocks.SelectMany(block => block switch
    {
        Heading heading => References(heading.Inlines),
        Paragraph paragraph => References(paragraph.Inlines),
        ExplanationList list => list.Items.SelectMany(item => References(item.Blocks)),
        Table table => table.Rows.SelectMany(row => row.Cells.SelectMany(References)),
        _ => [],
    });

    private static IEnumerable<ReferenceTarget> References(IEnumerable<ExplanationInline> inlines) => inlines.SelectMany(inline => inline switch
    {
        Reference reference => References(reference.Inlines).Prepend(reference.Target),
        Emphasis emphasis => References(emphasis.Inlines),
        _ => [],
    });
}
