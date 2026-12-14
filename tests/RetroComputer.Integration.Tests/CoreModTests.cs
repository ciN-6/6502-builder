using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>The core mod, copied beside the tests by the build and loaded by the real mod loader as any mod.</summary>
public sealed partial class CoreModTests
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
    public void Every_tech_of_core_has_an_English_explanation_whose_references_name_known_parts_and_pins()
    {
        foreach (var tech in Loaded.Techs.Techs)
        {
            var file = Path.Combine(CoreFolder, "lang", "en", "techs", tech.Id["core.".Length..] + ".md");
            Assert.True(File.Exists(file), $"No English explanation for {tech.Id}: {file}");

            var references = Reference().Matches(File.ReadAllText(file));
            Assert.NotEmpty(references);
            foreach (Match reference in references)
            {
                var partId = reference.Groups["part"].Value;
                Assert.True(Loaded.Parts.TryGet(partId, out var part), $"{file}: unknown part {partId}");
                if (reference.Groups["pin"].Success)
                    Assert.InRange(int.Parse(reference.Groups["pin"].Value, System.Globalization.CultureInfo.InvariantCulture), 1, part.Data.Pins.Count);
            }
        }
    }

    [GeneratedRegex(@"\]\((?:part:(?<part>[^)\s]+)|pin:(?<part>[^)/\s]+)/(?<pin>\d+))\)")]
    private static partial Regex Reference();
}
