using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using RetroComputer.Game;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.Integration.Tests;

/// <summary>The core mod, copied beside the tests by the build and loaded by the real mod loader as any mod.</summary>
public sealed class CoreModTests
{
    private static LoadedMods Loaded => CoreMod.Loaded;

    private static string CoreFolder => Loaded.Mods.Single(mod => mod.Id == "core").Folder;

    [Fact]
    public void The_core_mod_loads_its_parts_and_its_techs()
    {
        Assert.Equal(["core"], Loaded.Mods.Select(mod => mod.Id));
        Assert.Empty(Loaded.Refused);
        Assert.Empty(Loaded.Conflicts);
        Assert.Equal(
            ["core.74hc00", "core.74hc1g00", "core.arduino-mega", "core.as6c62256", "core.at28c256", "core.breadboard", "core.cable-2", "core.cable-4", "core.cable-8", "core.capacitor-100n", "core.clock-module", "core.crystal-oscillator-1mhz", "core.lcd-8x1", "core.lcd-8x2", "core.led", "core.oscilloscope", "core.potentiometer-10k", "core.power-module", "core.programmer", "core.push-button", "core.resistor-15", "core.resistor-1k", "core.resistor-220", "core.w65c02s", "core.w65c22", "core.wire"],
            Loaded.Parts.Parts.Select(part => part.Data.Id));
        Assert.Equal(
            ["core.hard-wired-nop", "core.rom-full-of-instructions", "core.assembly", "core.hello-one-line", "core.hello-two-lines", "core.subroutines-and-stack", "core.ram-for-stack", "core.quiet-power", "core.clean-clock", "core.waiting-on-lcd", "core.message-in-memory"],
            Loaded.Techs.Techs.Select(tech => tech.Id));
    }

    [Fact]
    public void The_core_parts_carry_the_provisional_prices_of_the_first_milestone()
    {
        string Price(string part, string? grade = null)
        {
            Assert.True(Loaded.Parts.TryGet(part, out var registered));
            var money = grade is null ? registered.Data.Price : registered.Data.Grade(grade)!.Price;
            return (money.Cents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        Assert.Equal("8.00", Price("core.w65c02s"));
        Assert.Equal("5.00", Price("core.breadboard"));
        Assert.Equal("3.00", Price("core.power-module"));
        Assert.Equal("0.05", Price("core.wire"));
        Assert.Equal("0.50", Price("core.cable-2"));
        Assert.Equal("0.75", Price("core.cable-4"));
        Assert.Equal("1.00", Price("core.cable-8"));
        Assert.Equal("10.00", Price("core.clock-module"));
        Assert.Equal("10.00", Price("core.clock-module", "slow"));
        Assert.Equal("30.00", Price("core.clock-module", "fast"));
        Assert.Equal("0.10", Price("core.capacitor-100n"));
        Assert.Equal("0.10", Price("core.resistor-15"));
        Assert.Equal("0.10", Price("core.resistor-1k"));
        Assert.Equal("0.10", Price("core.resistor-220"));
        Assert.Equal("0.20", Price("core.led"));
        Assert.Equal("0.50", Price("core.push-button"));
        Assert.Equal("25.00", Price("core.arduino-mega"));
        Assert.Equal("8.50", Price("core.lcd-8x1"));
        Assert.Equal("8.00", Price("core.lcd-8x2"));
        Assert.Equal("2.50", Price("core.potentiometer-10k"));
        Assert.Equal("100.00", Price("core.oscilloscope", "100-mhz"));
        Assert.Equal("250.00", Price("core.oscilloscope", "200-mhz"));
        Assert.Equal("10.00", Price("core.at28c256"));
        Assert.Equal("10.00", Price("core.as6c62256"));
        Assert.Equal("30.00", Price("core.programmer"));
        Assert.Equal("0.50", Price("core.74hc00"));
        Assert.Equal("0.25", Price("core.74hc1g00"));
        Assert.Equal("2.50", Price("core.crystal-oscillator-1mhz"));
        Assert.Equal("7.00", Price("core.w65c22"));
        Assert.True(Loaded.Values.TryGet("core.clock-module.grade.fast.price", out var fast));
        Assert.Equal(new Money(3000), fast.Amount);
    }

    [Theory]
    [InlineData("core.wire", 1)]
    [InlineData("core.cable-2", 2)]
    [InlineData("core.cable-4", 4)]
    [InlineData("core.cable-8", 8)]
    public void Wires_and_cables_are_wire_packages_with_one_two_four_or_eight_conductors(string part, int conductors)
    {
        Assert.True(Loaded.Parts.TryGet(part, out var registered));

        Assert.Equal(new WirePackage(conductors), registered.Data.Package);
        Assert.Equal(PartData.StandardGradeId, registered.Data.LowestGrade.Id);
    }

    [Fact]
    public void The_cables_go_on_sale_once_A_hard_wired_NOP_is_completed_which_is_when_A_ROM_full_of_instructions_unlocks()
    {
        string[] cables = ["core.cable-2", "core.cable-4", "core.cable-8"];
        Assert.True(Loaded.Techs.TryGet("core.hard-wired-nop", out var hardWiredNop));
        Assert.Equal([.. cables.Select(cable => new UnlockedPart(cable, null, SaleMoment.Completion)), new UnlockedPart("core.breadboard", "powered", SaleMoment.Completion)],
            hardWiredNop.UnlockedParts.Where(part => part.Sale == SaleMoment.Completion));

        var shop = new Shop(Loaded.Parts, Loaded.Techs);
        string[] untilHardWiredNop = ["core.hard-wired-nop"];

        Assert.DoesNotContain(shop.Offers(untilHardWiredNop), offer => cables.Contains(offer.PartId));
        var offers = shop.Offers([.. untilHardWiredNop, "core.rom-full-of-instructions"]);
        foreach (var (cable, price) in cables.Zip(new long[] { 50, 75, 100 }))
            Assert.Contains(new ShopOffer(cable, PartData.StandardGradeId, new Money(price), ShopOfferKind.Copies), offers);
    }

    [Fact]
    public void The_parts_of_the_old_batches_are_on_sale_from_the_unlock_at_their_lowest_grade()
    {
        var shop = new Shop(Loaded.Parts, Loaded.Techs);
        var expected = new Dictionary<string, string[]>
        {
            ["core.hard-wired-nop"] = ["core.w65c02s", "core.breadboard", "core.power-module", "core.wire", "core.clock-module", "core.resistor-1k", "core.push-button", "core.arduino-mega"],
            ["core.rom-full-of-instructions"] = ["core.at28c256", "core.74hc1g00", "core.74hc00", "core.w65c22", "core.led", "core.resistor-220", "core.wire", "core.breadboard", "core.programmer"],
        };
        foreach (var (techId, partIds) in expected)
        {
            var offers = shop.Offers([techId]);
            foreach (var partId in partIds)
            {
                Assert.True(Loaded.Parts.TryGet(partId, out var part));
                Assert.Contains(offers, offer => offer.PartId == partId && offer.Grade == part.Data.LowestGrade.Id);
            }
        }
    }

    [Fact]
    public void The_8x2_LCD_and_the_15_ohm_resistor_are_on_sale_from_the_tech_that_has_the_player_place_them_and_not_before()
    {
        var shop = new Shop(Loaded.Parts, Loaded.Techs);
        string[] untilOneLine = ["core.hard-wired-nop", "core.rom-full-of-instructions", "core.assembly", "core.hello-one-line"];

        foreach (var partId in new[] { "core.lcd-8x2", "core.resistor-15" })
        {
            Assert.DoesNotContain(shop.Offers(untilOneLine), offer => offer.PartId == partId);
            Assert.Contains(shop.Offers([.. untilOneLine, "core.hello-two-lines"]), offer => offer.PartId == partId);
        }
    }

    [Fact]
    public void The_fast_clock_module_is_on_sale_once_Assembly_is_completed_and_not_before()
    {
        var shop = new Shop(Loaded.Parts, Loaded.Techs);
        string[] untilAssembly = ["core.hard-wired-nop", "core.rom-full-of-instructions", "core.assembly"];

        Assert.DoesNotContain(shop.Offers(untilAssembly), offer => offer.PartId == "core.clock-module" && offer.Grade == "fast");
        Assert.Contains(shop.Offers(untilAssembly), offer => offer.PartId == "core.clock-module" && offer.Grade != "fast");
        Assert.Contains(shop.Offers([.. untilAssembly, "core.hello-one-line"]), offer => offer.PartId == "core.clock-module" && offer.Grade == "fast");
    }

    [Fact]
    public void The_techs_unlock_in_a_chain_from_A_hard_wired_NOP()
    {
        Assert.Equal(new[] { "core.hard-wired-nop", "core.rom-full-of-instructions", "core.assembly", "core.hello-one-line", "core.hello-two-lines", "core.subroutines-and-stack", "core.ram-for-stack", "core.quiet-power", "core.clean-clock", "core.waiting-on-lcd", "core.message-in-memory" }, Loaded.Techs.Techs.Select(tech => tech.Id));
        Assert.Empty(Loaded.Techs.PrerequisitesOf("core.hard-wired-nop"));
        Assert.Equal(["core.hard-wired-nop"], Loaded.Techs.PrerequisitesOf("core.rom-full-of-instructions"));
        Assert.Equal(["core.assembly"], Loaded.Techs.PrerequisitesOf("core.hello-one-line"));
        Assert.Equal(["core.hello-one-line"], Loaded.Techs.PrerequisitesOf("core.hello-two-lines"));
        Assert.Equal(["core.hello-two-lines"], Loaded.Techs.PrerequisitesOf("core.subroutines-and-stack"));
        Assert.Equal(["core.subroutines-and-stack"], Loaded.Techs.PrerequisitesOf("core.ram-for-stack"));
        Assert.Equal(["core.ram-for-stack"], Loaded.Techs.PrerequisitesOf("core.quiet-power"));
        Assert.Equal(["core.quiet-power"], Loaded.Techs.PrerequisitesOf("core.clean-clock"));
        Assert.Equal(["core.clean-clock"], Loaded.Techs.PrerequisitesOf("core.waiting-on-lcd"));
        Assert.Equal(["core.waiting-on-lcd"], Loaded.Techs.PrerequisitesOf("core.message-in-memory"));
    }

    [Fact]
    public void A_new_career_starts_with_an_empty_inventory_in_the_core_mod()
    {
        var career = new Career();
        career.UnlockReadyTechs(Loaded.Techs);

        Assert.Empty(career.Inventory.Copies);
    }

    [Fact]
    public void The_cables_are_not_parts_to_place_like_the_wire()
    {
        Assert.DoesNotContain(Loaded.Techs.Techs.SelectMany(tech => tech.PartsToPlace), entry => entry.PartId.StartsWith("core.cable-", StringComparison.Ordinal));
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
    [InlineData("RetroComputer.Mods.Core.ClockModule")]
    [InlineData("RetroComputer.Mods.Core.CrystalOscillator")]
    [InlineData("RetroComputer.Mods.Core.Resistor")]
    [InlineData("RetroComputer.Mods.Core.Resistor220")]
    [InlineData("RetroComputer.Mods.Core.Resistor15")]
    [InlineData("RetroComputer.Mods.Core.Led")]
    [InlineData("RetroComputer.Mods.Core.PushButton")]
    [InlineData("RetroComputer.Mods.Core.ArduinoMega")]
    [InlineData("RetroComputer.Mods.Core.Lcd8x1")]
    [InlineData("RetroComputer.Mods.Core.Lcd8x2")]
    [InlineData("RetroComputer.Mods.Core.Potentiometer")]
    [InlineData("RetroComputer.Mods.Core.At28C256")]
    [InlineData("RetroComputer.Mods.Core.Programmer")]
    [InlineData("RetroComputer.Mods.Core.Oscilloscope")]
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
        Assert.Same(declared.Assembler, data.Assembler);
        Assert.Equal(declared.Drawing?.GetType(), data.Drawing?.GetType());
        Assert.Equal(declared.IsEquipment, data.IsEquipment);
        Assert.Equal(
            declared.Grades.Select(grade => (grade.Id, grade.NameKey, grade.Price, Describe(grade.Quantities), Describe(grade.SelectorLimits))),
            data.Grades.Select(grade => (grade.Id, grade.NameKey, grade.Price, Describe(grade.Quantities), Describe(grade.SelectorLimits))));
        Assert.Equal(
            declared.Controls.Select(control => (control.Id, control.NameKey, control.Kind, Describe(control.PositionKeys), control.Bounds, control.ValueCount, control.InitialValue)),
            data.Controls.Select(control => (control.Id, control.NameKey, control.Kind, Describe(control.PositionKeys), control.Bounds, control.ValueCount, control.InitialValue)));
        Assert.Equal(
            declared.AnalogElements.Select(element => (element.GetType(), Describe(element.Pins), (element as VariableResistorData)?.OhmsAtFirstStop, (element as VariableResistorData)?.OhmsAtLastStop, (element as VariableResistorData)?.ControlId)),
            data.AnalogElements.Select(element => (element.GetType(), Describe(element.Pins), (element as VariableResistorData)?.OhmsAtFirstStop, (element as VariableResistorData)?.OhmsAtLastStop, (element as VariableResistorData)?.ControlId)));
        Assert.Equal(
            declared.Contacts.Select(contact => (Describe(contact.Pins), contact.ControlId)),
            data.Contacts.Select(contact => (Describe(contact.Pins), contact.ControlId)));
        Assert.Equal(declared.Resistors, data.Resistors);
        Assert.Equal(
            declared.AnalogElements.Select(element => (element.NameKey, element.MaxAmperes)), data.AnalogElements.Select(element => (element.NameKey, element.MaxAmperes)));
        Assert.Equal(declared.Reading, data.Reading);
        Assert.Equal(declared.Content, data.Content);
        Assert.Equal(declared.Socket, data.Socket);
        Assert.Equal(declared.VisualChannels, data.VisualChannels);
    }

    private static string Describe<T>(IEnumerable<T> items) => string.Join("; ", items);

    private static UnlockedPart AtUnlock(string partId) => new(partId, null, SaleMoment.Unlock);

    [Fact]
    public void A_hard_wired_NOP_is_unlocked_at_the_start_puts_the_first_parts_on_sale_and_pays_80()
    {
        Assert.True(Loaded.Techs.TryGet("core.hard-wired-nop", out var tech));

        Assert.Empty(tech.UnlockConditions);
        Assert.Equal(
            new[] { "core.w65c02s", "core.breadboard", "core.power-module", "core.wire", "core.clock-module", "core.resistor-1k", "core.push-button", "core.arduino-mega" }.Select(AtUnlock),
            tech.UnlockedParts.Where(part => part.Sale == SaleMoment.Unlock));
        Assert.Equal(
            new[] { "core.cable-2", "core.cable-4", "core.cable-8" }.Select(cable => new UnlockedPart(cable, null, SaleMoment.Completion))
                .Append(new UnlockedPart("core.breadboard", "powered", SaleMoment.Completion)),
            tech.UnlockedParts.Where(part => part.Sale == SaleMoment.Completion));
        Assert.Equal(new Money(8000), tech.Money);
        Assert.Equal(["core.console"], tech.Panels);
        Assert.Equal(1, tech.SimulationSpeedCeiling);
        Assert.Equal([new SuccessCondition("core.nop", "work-units-per-second", 0)], tech.SuccessConditions);
        Assert.Equal(
            ["core.tech.hard-wired-nop.hint.1", "core.tech.hard-wired-nop.hint.2", "core.tech.hard-wired-nop.hint.3", "core.tech.hard-wired-nop.hint.4", "core.tech.hard-wired-nop.hint.5"],
            tech.Hints);
    }

    /// <summary>The provisional lists, until the review of the techs: what each explanation has the player place, wires aside.</summary>
    [Fact]
    public void Each_tech_of_core_lists_its_parts_to_place()
    {
        PartToPlace[] PartsOf(string techId) => [.. Loaded.Techs.Techs.Single(tech => tech.Id == techId).PartsToPlace];

        Assert.Equal(
            [new("core.w65c02s", 1), new("core.breadboard", 1), new("core.power-module", 1), new("core.clock-module", 1),
             new("core.resistor-1k", 9), new("core.push-button", 1), new("core.arduino-mega", 1)],
            PartsOf("core.hard-wired-nop"));
        Assert.Equal(
            [new("core.breadboard", 2), new("core.at28c256", 1), new("core.74hc1g00", 2), new("core.w65c22", 1), new("core.led", 8),
             new("core.resistor-220", 8), new("core.programmer", 1)],
            PartsOf("core.rom-full-of-instructions"));
        Assert.Empty(PartsOf("core.assembly"));
        Assert.Equal([new("core.lcd-8x1", 1), new("core.potentiometer-10k", 1)], PartsOf("core.hello-one-line"));
        Assert.Equal([new("core.lcd-8x2", 1), new("core.resistor-15", 1)], PartsOf("core.hello-two-lines"));
        Assert.Empty(PartsOf("core.subroutines-and-stack"));
        Assert.Equal([new("core.as6c62256", 1)], PartsOf("core.ram-for-stack"));
        Assert.Equal([new("core.oscilloscope", 1), new("core.capacitor-100n", 1)], PartsOf("core.quiet-power"));
        Assert.Equal([new("core.crystal-oscillator-1mhz", 1)], PartsOf("core.clean-clock"));
    }

    [Fact]
    public void Every_part_and_tech_of_core_has_an_English_name()
    {
        var english = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(CoreFolder, "lang", "en.json")))!;
        var keys = Loaded.Parts.Parts.Select(part => part.Data.NameKey).Concat(Loaded.Techs.Techs.Select(tech => tech.NameKey));

        Assert.All(keys, key => Assert.True(english.ContainsKey(key), $"No English text for {key}"));
    }

    [Fact]
    public void A_ROM_full_of_instructions_unlocks_once_A_hard_wired_NOP_succeeded_and_puts_the_EEPROM_a_74HC00_a_65C22_LEDs_220_resistors_wires_a_breadboard_and_the_programmer_on_sale_and_pays_50()
    {
        Assert.True(Loaded.Techs.TryGet("core.rom-full-of-instructions", out var tech));

        Assert.Equal([new SucceededTech("core.hard-wired-nop")], tech.UnlockConditions);
        Assert.Equal(
            new[] { "core.at28c256", "core.74hc1g00", "core.74hc00", "core.w65c22", "core.led", "core.resistor-220", "core.wire", "core.breadboard", "core.programmer" }.Select(AtUnlock),
            tech.UnlockedParts);
        Assert.Equal(new Money(5000), tech.Money);
        Assert.Equal(["core.editor"], tech.Panels);
        Assert.Equal(1, tech.SimulationSpeedCeiling);
        Assert.Equal([new SuccessCondition("core.blink", "work-units-per-second", 0)], tech.SuccessConditions);
        Assert.Equal(
            ["core.tech.rom-full-of-instructions.hint.1", "core.tech.rom-full-of-instructions.hint.2", "core.tech.rom-full-of-instructions.hint.3", "core.tech.rom-full-of-instructions.hint.4", "core.tech.rom-full-of-instructions.hint.5"],
            tech.Hints);
    }

    [Fact]
    public void A_ROM_full_of_instructions_explains_the_EEPROM_s_wiring_the_reset_vector_the_first_program_and_the_65C22()
    {
        var document = Explanations().Document("core.rom-full-of-instructions")!;

        Assert.Equal(
            [("pinout", "core.at28c256 highlight=14,20,22,27,28"), ("pinout", "core.74hc1g00 highlight=1,2,3,4,5,6"),
             ("pinout", "core.w65c22 highlight=1,20,22,23,24,25,34,35,36,37,38"), ("pinout", "core.74hc00 highlight=7,14")],
            document.Blocks.OfType<Figure>().Select(figure => (figure.Kind, figure.Arguments)));
        var references = References(document.Blocks).ToList();
        foreach (var pin in new[] { 1, 10, 11, 14, 19, 20, 22, 27, 28 })
            Assert.Contains(new ReferenceTarget("core.at28c256", pin), references);
        Assert.Contains(new ReferenceTarget("core.resistor-1k"), references);
        Assert.Contains(new ReferenceTarget("core.programmer"), references);
        foreach (var pin in new[] { 1, 2, 3, 4, 5, 6 })
            Assert.Contains(new ReferenceTarget("core.74hc1g00", pin), references);
        foreach (var pin in new[] { 7, 14 })
            Assert.Contains(new ReferenceTarget("core.74hc00", pin), references);
        Assert.Contains(new ReferenceTarget("core.w65c02s", 25), references);
        foreach (var pin in new[] { 1, 10, 17, 20, 22, 23, 24, 25, 26, 33, 34, 35, 38 })
            Assert.Contains(new ReferenceTarget("core.w65c22", pin), references);
        foreach (var pin in new[] { 34 })
            Assert.Contains(new ReferenceTarget("core.w65c02s", pin), references);
        var text = TextOf(document.Blocks);
        foreach (var quoted in new[] { "$7FFC", "$7FFD", "$8000", "$EAEA", "$FF", "Editor", "programmer", "Write from Editor", "Read chip → Editor", "$0000", "$7FFF", "NAND", "$6000", "$6001", "$6002", "$6003", "DDRB", "DDRA" })
            Assert.Contains(quoted, text);
        var programs = document.Blocks.OfType<CodeListing>().Select(listing => listing.Code).ToList();
        Assert.Equal(2, programs.Count);
        Assert.Contains("A9 42", programs[0]);
        Assert.Contains("8D 00 60", programs[0]);
        // Steps 2.12 to 2.14: eight LEDs with their 220 Ω resistors on port B, then the loop closed by JMP $8005.
        Assert.Contains(new ReferenceTarget("core.led"), references);
        Assert.Contains(new ReferenceTarget("core.resistor-220"), references);
        foreach (var quoted in new[] { "A9 FF", "8D 02 60", "A9 55", "A9 AA", "4C 05 80" })
            Assert.Contains(quoted, programs[1]);
        Assert.Contains("$AA", text);
        Assert.Contains("$8005", text);
    }

    [Fact]
    public void Only_the_techs_with_a_validation_have_hints_the_tutorial_s_only_an_explanation()
    {
        Assert.All(Loaded.Techs.Techs, tech => Assert.Equal(tech.Validations.Count > 0, tech.Hints.Count > 0));
    }

    [Fact]
    public void The_core_mod_s_class_gives_the_NOP_validation_watching_the_Arduino_Mega_over_trials_of_16()
    {
        Assert.True(Loaded.Techs.TryGetValidation("core.nop", out var validation));

        Assert.Equal("core.arduino-mega", validation.InterfacePart);
        Assert.Equal(16, validation.TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
    }

    [Fact]
    public void The_core_mod_s_class_gives_the_Stack_validation_watching_the_Arduino_Mega_over_trials_of_2()
    {
        Assert.True(Loaded.Techs.TryGetValidation("core.stack", out var validation));

        Assert.Equal("core.arduino-mega", validation.InterfacePart);
        Assert.Equal(2, validation.TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
    }

    [Fact]
    public void The_core_mod_s_class_gives_the_Subroutines_validation_watching_the_Arduino_Mega_over_trials_of_8()
    {
        Assert.True(Loaded.Techs.TryGetValidation("core.subroutines", out var validation));

        Assert.Equal("core.arduino-mega", validation.InterfacePart);
        Assert.Equal(8, validation.TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
    }

    [Fact]
    public void The_core_mod_s_class_gives_the_Blink_validation_reading_every_LED_over_trials_of_8()
    {
        Assert.True(Loaded.Techs.TryGetValidation("core.blink", out var validation));

        Assert.Equal("core.led", validation.InterfacePart);
        Assert.True(validation.ReadsEveryCopy);
        Assert.Equal(8, validation.TrialLength);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
        Assert.Equal("core.validation.blink", validation.NameKey);
    }

    [Fact]
    public void A_hard_wired_NOP_s_explanation_follows_the_build_from_the_CPU_to_the_stepping_and_references_its_parts()
    {
        var document = Explanations().Document("core.hard-wired-nop")!;

        var figures = document.Blocks.OfType<Figure>().Select(figure => (figure.Kind, figure.Arguments)).ToList();
        Assert.Equal(
            [("pinout", "core.w65c02s highlight=2,4,6,8,21,36,38"), ("pinout", "core.w65c02s highlight=37"), ("pinout", "core.w65c02s highlight=40"),
             ("pinout", "core.w65c02s highlight=26,27,28,29,30,31,32,33,34")],
            figures);
        var references = References(document.Blocks).ToList();
        Assert.Contains(new ReferenceTarget("core.power-module"), references);
        foreach (var pin in new[] { 8, 25, 34, 37, 40 })
            Assert.Contains(new ReferenceTarget("core.w65c02s", pin), references);
        Assert.Contains(new ReferenceTarget("core.clock-module", 3), references);
        foreach (var pin in new[] { 2, 3, 22, 52, 39, 53, 74 })
            Assert.Contains(new ReferenceTarget("core.arduino-mega", pin), references);
        Assert.Contains(new ReferenceTarget("core.resistor-1k"), references);
        Assert.Contains(new ReferenceTarget("core.push-button"), references);
        var text = TextOf(document.Blocks);
        Assert.Contains("active low", text);
        Assert.Contains("noise", text);
        Assert.Contains("reset vector", text);
        Assert.Contains("NOP", text);
        Assert.Contains("10 Hz", text);
        Assert.Contains("500 Hz", text);
        Assert.DoesNotContain("watch A0 to A15", text);
        string[] headings = ["CPU on the breadboard", "power", "inputs high", "clock", "Arduino", "Reset, seen on the bus", "Data and R/W", "Hard-wire a NOP", "Step through it"];
        var found = document.Blocks.OfType<Heading>().Where(heading => heading.Level == 2).Select(heading => TextOf([heading])).ToList();
        Assert.Equal(headings.Length, found.Count);
        for (var i = 0; i < headings.Length; i++)
            Assert.Contains(headings[i], found[i], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Every_explanation_of_core_reads_with_no_error()
    {
        var explanations = Explanations();

        Assert.True(explanations.Errors.Count == 0, string.Join(Environment.NewLine, explanations.Errors.Select(error => error.Error)));
    }

    [Fact]
    public void Every_datasheet_text_of_core_reads_with_no_error_and_the_W65C02S_has_one_in_English()
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        var datasheets = PartDatasheets.Load(Loaded, localizer);

        Assert.True(datasheets.Errors.Count == 0, string.Join(Environment.NewLine, datasheets.Errors.Select(error => error.Error)));
        var document = datasheets.Document("core.w65c02s");
        Assert.NotNull(document);
        Assert.Contains(document.Blocks, block => block is Figure { Kind: "pinout" });
    }

    /// <summary>The parts whose generated datasheet is enough: no written part.</summary>
    private static readonly string[] PartsWithoutText =
    [
        "core.cable-2", "core.cable-4", "core.cable-8", "core.led", "core.push-button",
        "core.resistor-15", "core.resistor-1k", "core.resistor-220", "core.wire",
    ];

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void Every_part_of_core_that_needs_a_datasheet_text_has_one_that_reads_with_no_error_in_each_language(string language)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        localizer.Language = language;
        var datasheets = PartDatasheets.Load(Loaded, localizer);

        Assert.True(datasheets.Errors.Count == 0, string.Join(Environment.NewLine, datasheets.Errors.Select(error => error.Error)));
        Assert.Equal(PartsWithoutText.Order(StringComparer.Ordinal), datasheets.Missing(language));
        foreach (var part in Loaded.Parts.Parts.Select(part => part.Data.Id).Except(PartsWithoutText))
        {
            var document = datasheets.Document(part);
            Assert.NotNull(document);
            Assert.NotEmpty(document.Blocks);
            Assert.DoesNotContain(document.Blocks, block => block is RawText);
            Assert.Contains(document.Blocks, block => block is Heading);
        }
    }

    /// <summary>
    /// The explanations known to be missing: the first three techs are translated once their English text has been
    /// reviewed (#152).
    /// </summary>
    private static readonly string[] KnownMissingExplanations =
        ["fr: core.assembly", "fr: core.hard-wired-nop", "fr: core.rom-full-of-instructions"];

    [Fact]
    public void No_tech_of_core_misses_an_explanation_in_a_language_core_ships()
    {
        var explanations = Explanations();
        var languages = explanations.Languages.Append(Localizer.English).Distinct();

        var missing = languages
            .SelectMany(language => explanations.Missing(language).Select(tech => $"{language}: {tech}"))
            .Order(StringComparer.Ordinal);

        Assert.Equal(KnownMissingExplanations, missing);
    }

    [Fact]
    public void Every_hint_of_core_reads_in_English_with_no_error_and_points_at_parts_and_pins_that_exist()
    {
        var hints = Hints();

        var errors = hints.Errors(Localizer.English);

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
        Assert.Equal(
            [new ReferenceTarget("core.w65c02s", 37)],
            References([hints.Pointer("core.tech.hard-wired-nop.hint.2")]));
        Assert.Equal(
            [new ReferenceTarget("core.w65c02s", 40), new ReferenceTarget("core.resistor-1k"), new ReferenceTarget("core.push-button")],
            References([hints.Pointer("core.tech.hard-wired-nop.hint.3")]));
        var third = hints.Pointer("core.tech.hard-wired-nop.hint.5");
        Assert.Equal(
            [new ReferenceTarget("core.resistor-1k"), new ReferenceTarget("core.w65c02s", 40)],
            References([third]));
        Assert.Contains("$EA", third.Inlines.OfType<InlineCode>().Select(code => code.Code));
        Assert.Equal([new ReferenceTarget("core.w65c22")], References([hints.Pointer("core.tech.rom-full-of-instructions.hint.1")]));
        Assert.Empty(References([hints.Pointer("core.tech.rom-full-of-instructions.hint.2")]));
        Assert.Equal([new ReferenceTarget("core.74hc1g00")], References([hints.Pointer("core.tech.rom-full-of-instructions.hint.3")]));
        Assert.Contains("4C 05 80", hints.Pointer("core.tech.rom-full-of-instructions.hint.5").Inlines.OfType<InlineCode>().Select(code => code.Code));
    }

    /// <summary>What each hint of the techs of the LCD links to, in their order.</summary>
    private static readonly Dictionary<string, ReferenceTarget[][]> LcdHintTargets = new()
    {
        ["core.hello-one-line"] =
        [
            [new("core.potentiometer-10k")], [new("core.lcd-8x1", 6), new("core.w65c22", 9)],
            [new("core.lcd-8x1", 4), new("core.lcd-8x1", 5)], [], [],
        ],
        ["core.hello-two-lines"] =
        [
            [new("core.lcd-8x2", 3), new("core.potentiometer-10k")], [], [new("core.lcd-8x2", 4)], [],
            [new("core.resistor-15"), new("core.lcd-8x2", 15), new("core.lcd-8x2", 16)],
        ],
        ["core.subroutines-and-stack"] = [[], [], [], [], [new("core.arduino-mega")]],
        ["core.ram-for-stack"] =
        [
            [new("core.as6c62256")], [new("core.as6c62256", 22), new("core.as6c62256", 20)], [new("core.as6c62256", 27)], [], [],
        ],
        ["core.quiet-power"] =
        [
            [new("core.lcd-8x2", 6), new("core.oscilloscope")], [new("core.w65c22", 17)],
            [new("core.w65c22"), new("core.capacitor-100n")], [], [],
        ],
        ["core.clean-clock"] =
        [
            [new("core.oscilloscope"), new("core.w65c02s", 37), new("core.w65c22", 25)],
            [new("core.crystal-oscillator-1mhz"), new("core.crystal-oscillator-1mhz", 8), new("core.w65c02s", 37)], [], [], [],
        ],
        ["core.waiting-on-lcd"] =
        [
            [new("core.lcd-8x2"), new("core.lcd-8x2", 6)], [], [new("core.lcd-8x2", 14)], [], [],
        ],
        ["core.message-in-memory"] =
        [
            [new("core.lcd-8x2")], [], [], [new("core.lcd-8x2")], [],
        ],
    };

    [Theory]
    [InlineData("core.hello-one-line", "en")]
    [InlineData("core.hello-one-line", "fr")]
    [InlineData("core.hello-two-lines", "en")]
    [InlineData("core.hello-two-lines", "fr")]
    [InlineData("core.subroutines-and-stack", "en")]
    [InlineData("core.subroutines-and-stack", "fr")]
    [InlineData("core.ram-for-stack", "en")]
    [InlineData("core.ram-for-stack", "fr")]
    [InlineData("core.quiet-power", "en")]
    [InlineData("core.quiet-power", "fr")]
    [InlineData("core.clean-clock", "en")]
    [InlineData("core.clean-clock", "fr")]
    [InlineData("core.waiting-on-lcd", "en")]
    [InlineData("core.waiting-on-lcd", "fr")]
    [InlineData("core.message-in-memory", "en")]
    [InlineData("core.message-in-memory", "fr")]
    public void The_name_and_the_hints_of_the_techs_of_the_LCD_are_written_in_each_language_and_read_with_no_error(string techId, string language)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        localizer.Language = language;
        var hints = new TechHints(Loaded.Techs, ExplanationContext.Of(Loaded, localizer));
        var tech = Loaded.Techs.Techs.Single(tech => tech.Id == techId);
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(CoreFolder, "lang", language + ".json")))!;

        Assert.All(tech.Hints.Prepend(tech.NameKey), key => Assert.True(texts.ContainsKey(key), $"No {language} text for {key}"));
        Assert.DoesNotContain(hints.Errors(language), error => error.ToString()!.Contains(tech.Id, StringComparison.Ordinal));
        Assert.Equal(LcdHintTargets[techId], tech.Hints.Select(hint => References([hints.Pointer(hint)]).ToArray()));
    }

    [Theory]
    [InlineData("core.nop.gap.opcode", 0xEA, 0xFF, "What the judge of NOP saw: expected the opcode $EA, a NOP, and saw $FF.")]
    [InlineData("core.nop.gap.address", 0x8001, 0x8005, "What the judge of NOP saw: expected the next fetch at $8001 and saw a cycle at $8005.")]
    [InlineData("core.nop.gap.read-write", 1, 0, "What the judge of NOP saw: expected a read, R/W high, and saw a write, R/W low.")]
    [InlineData("core.nop.gap.too-fast", 0, 99, "What the judge of NOP saw: the Arduino missed 99 cycles: it takes 100 µs to read one, and the clock does not wait for it.")]
    [InlineData("core.nop.gap.missed", 64, 130, "What the judge of NOP saw: the Arduino logged 130 cycles between two reads, more than the 64 it keeps.")]
    public void What_the_NOP_judge_saw_reads_for_each_of_its_gaps(string key, long expected, long received, string text)
    {
        var seen = Hints().Seen(new WhatTheJudgeSaw("core.nop", "core.part.arduino-mega", true, false, new Gap(key, expected, received)));

        Assert.Equal(text, TextOf([seen]));
    }

    [Theory]
    [InlineData("core.stack.gap.address", 0x01FF, 0x01FD, "What the judge of Stack saw: expected a jsr to write its return address at $01FF and the address below it, and saw it write at $01FD.")]
    [InlineData("core.stack.gap.unreturned", 0x01FF, 0, "What the judge of Stack saw: the return address written at $01FF was never read back by an rts: the processor started again, or called again, first.")]
    [InlineData("core.stack.gap.too-fast", 0, 99, "What the judge of Stack saw: the Arduino missed 99 cycles: it takes 100 µs to read one, and the clock does not wait for it.")]
    [InlineData("core.stack.gap.missed", 64, 130, "What the judge of Stack saw: the Arduino logged 130 cycles between two reads, more than the 64 it keeps.")]
    public void What_the_Stack_judge_saw_reads_for_each_of_its_gaps(string key, long expected, long received, string text)
    {
        var seen = Hints().Seen(new WhatTheJudgeSaw("core.stack", "core.part.arduino-mega", true, false, new Gap(key, expected, received)));

        Assert.Equal(text, TextOf([seen]));
    }

    [Theory]
    [InlineData("en", "core.validation.stack", 0, 0, "Stack")]
    [InlineData("fr", "core.validation.stack", 0, 0, "Pile")]
    [InlineData("fr", "core.stack.gap.address", 0x01FF, 0x01FD, "une sous-routine appelée par `jsr` devait écrire son adresse de retour en `$01FF` et à l'adresse en dessous ; l'écriture vue était en `$01FD`.")]
    [InlineData("fr", "core.stack.gap.unreturned", 0x01FF, 0, "l'adresse de retour écrite en `$01FF` n'a jamais été relue par un `rts` : le processeur a redémarré, ou rappelé la sous-routine, avant.")]
    [InlineData("fr", "core.stack.gap.too-fast", 0, 99, "l'Arduino a manqué 99 cycles : il met 100 µs à en lire un, et l'horloge ne l'attend pas.")]
    [InlineData("fr", "core.stack.gap.missed", 64, 130, "l'Arduino a noté 130 cycles entre deux lectures, plus que les 64 qu'il garde.")]
    public void The_Stack_validation_speaks_in_both_languages(string language, string key, int expected, int received, string text)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        localizer.Language = language;

        Assert.Equal(text, localizer.Format(new Message(key, MessageArgument.Number("expected", expected), MessageArgument.Number("received", received))));
    }

    [Theory]
    [InlineData("core.subroutines.gap.address", 0x800E, 0x8D8D, "What the judge of Subroutines saw: expected an rts to read back the return address $800E a jsr wrote on the stack, and saw it read $8D8D.")]
    [InlineData("core.subroutines.gap.too-fast", 0, 99, "What the judge of Subroutines saw: the Arduino missed 99 cycles: it takes 100 µs to read one, and the clock does not wait for it.")]
    [InlineData("core.subroutines.gap.missed", 64, 130, "What the judge of Subroutines saw: the Arduino logged 130 cycles between two reads, more than the 64 it keeps.")]
    public void What_the_Subroutines_judge_saw_reads_for_each_of_its_gaps(string key, long expected, long received, string text)
    {
        var seen = Hints().Seen(new WhatTheJudgeSaw("core.subroutines", "core.part.arduino-mega", true, false, new Gap(key, expected, received)));

        Assert.Equal(text, TextOf([seen]));
    }

    [Theory]
    [InlineData("en", "core.validation.subroutines", 0, 0, "Subroutines")]
    [InlineData("fr", "core.validation.subroutines", 0, 0, "Sous-routines")]
    [InlineData("fr", "core.subroutines.gap.address", 0x800E, 0x8D8D, "un `rts` devait relire l'adresse de retour `$800E` qu'un `jsr` avait écrite sur la pile ; l'adresse relue était `$8D8D`.")]
    [InlineData("fr", "core.subroutines.gap.too-fast", 0, 99, "l'Arduino a manqué 99 cycles : il met 100 µs à en lire un, et l'horloge ne l'attend pas.")]
    [InlineData("fr", "core.subroutines.gap.missed", 64, 130, "l'Arduino a noté 130 cycles entre deux lectures, plus que les 64 qu'il garde.")]
    public void The_Subroutines_validation_speaks_in_both_languages(string language, string key, int expected, int received, string text)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        localizer.Language = language;

        Assert.Equal(text, localizer.Format(new Message(key, MessageArgument.Number("expected", expected), MessageArgument.Number("received", received))));
    }

    [Theory]
    [InlineData("core.blink.gap.leds", 8, 7, "What the judge of Blink saw: expected 8 LEDs on the build and found 7.")]
    [InlineData("core.blink.gap.pattern", 0xAA, 0xAB, "What the judge of Blink saw: expected the LEDs to show $AA and saw $AB, the first LED along the board as bit 0.")]
    public void What_the_Blink_judge_saw_reads_for_each_of_its_gaps(string key, long expected, long received, string text)
    {
        var seen = Hints().Seen(new WhatTheJudgeSaw("core.blink", "core.part.led", true, false, new Gap(key, expected, received)));

        Assert.Equal(text, TextOf([seen]));
    }

    [Theory]
    [InlineData("en", "core.lcd.gap.unreadable", 1, 0, "the screen is not readable: the display must be on and the contrast, `VDD − V0`, from 4.2 V to 4.6 V.")]
    [InlineData("fr", "core.lcd.gap.unreadable", 1, 0, "l'écran n'est pas lisible : l'affichage doit être allumé et le contraste, `VDD − V0`, de 4,2 V à 4,6 V.")]
    [InlineData("en", "core.lcd.gap.character", 'w', 'x', "expected the character 'w' on the screen and saw 'x'.")]
    [InlineData("fr", "core.lcd.gap.character", 'w', 'x', "caractère attendu à l'écran : 'w' ; caractère vu : 'x'.")]
    [InlineData("en", "core.lcd.gap.character", ' ', 'w', "expected the character (space) on the screen and saw 'w'.")]
    [InlineData("fr", "core.lcd.gap.character", 'w', ' ', "caractère attendu à l'écran : 'w' ; caractère vu : (espace).")]
    [InlineData("en", "core.scrolling-message.gap.duration", 250, 249, "expected each window to stay 250 ms before the next and saw 249 ms.")]
    [InlineData("fr", "core.scrolling-message.gap.duration", 250, 249, "chaque fenêtre devait rester 250 ms avant la suivante ; durée vue : 249 ms.")]
    public void What_the_Scrolling_message_judge_saw_reads_for_each_of_its_gaps_in_both_languages(string language, string key, int expected, int received, string text)
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        localizer.Language = language;

        Assert.Equal(text, localizer.Format(new Message(key, MessageArgument.Number("expected", expected), MessageArgument.Number("received", received))));
    }

    [Fact]
    public void Every_text_core_uses_exists_in_English()
    {
        var english = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(CoreFolder, "lang", "en.json")))!;
        var keys = Loaded.Parts.Parts.Select(part => part.Data.NameKey)
            .Concat(Loaded.Techs.Techs.SelectMany(tech => tech.Hints.Prepend(tech.NameKey)))
            .Concat(Loaded.Techs.Validations.Select(instance => instance.Validation).SelectMany(validation => validation.Metrics.Select(metric => metric.ValueKey).Prepend(validation.NameKey)))
            .Concat(["core.nop.gap.read-write", "core.nop.gap.address", "core.nop.gap.opcode", "core.nop.gap.missed", "core.nop.gap.too-fast"])
            .Concat(["core.validation.stack", "core.stack.gap.address", "core.stack.gap.unreturned", "core.stack.gap.missed", "core.stack.gap.too-fast"])
            .Concat(["core.validation.subroutines", "core.subroutines.gap.address", "core.subroutines.gap.missed", "core.subroutines.gap.too-fast"])
            .Concat(["core.blink.gap.leds", "core.blink.gap.pattern"])
            .Concat(["core.validation.scrolling-message", "core.validation.whole-message", "core.lcd.gap.unreadable", "core.lcd.gap.character", "core.scrolling-message.gap.duration", "core.format.character.space"])
            .Concat(RejectionKeys.All)
            .Concat(TechHints.Keys)
            .Concat(TechTreeViewModel.Keys)
            .Concat(KeysInTheViewSource());

        var missing = keys.Distinct().Where(key => !english.ContainsKey(key)).Order(StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0, "No English text for " + string.Join(", ", missing));
    }

    /// <summary>The <c>core.ui.</c> keys the view models and the screens name in their source.</summary>
    private static IEnumerable<string> KeysInTheViewSource()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "RetroComputer.slnx")))
            root = root.Parent;
        Assert.NotNull(root);

        var keys = new List<string>();
        foreach (var project in (string[])["RetroComputer.Presentation", "RetroComputer.View"])
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root.FullName, "src", project), "*.*", SearchOption.AllDirectories)
                         .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".axaml", StringComparison.Ordinal))
                         .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                     && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
            {
                foreach (System.Text.RegularExpressions.Match match in
                         System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"(?:""|l:T )(core\.ui\.[a-z0-9.-]+[a-z0-9])"))
                    keys.Add(match.Groups[1].Value);
            }
        }
        Assert.NotEmpty(keys);
        return keys;
    }

    private static TechHints Hints()
    {
        var localizer = new Localizer();
        localizer.AddModTables(CoreFolder);
        return new TechHints(Loaded.Techs, ExplanationContext.Of(Loaded, localizer));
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

    private static string TextOf(IEnumerable<ExplanationBlock> blocks) => string.Concat(blocks.Select(block => block switch
    {
        Heading heading => TextOf(heading.Inlines),
        Paragraph paragraph => TextOf(paragraph.Inlines),
        ExplanationList list => string.Concat(list.Items.Select(item => TextOf(item.Blocks))),
        Table table => string.Concat(table.Rows.SelectMany(row => row.Cells.Select(TextOf))),
        _ => "",
    }));

    private static string TextOf(IEnumerable<ExplanationInline> inlines) => string.Concat(inlines.Select(inline => inline switch
    {
        PlainText text => text.Text,
        InlineCode code => code.Code,
        Reference reference => TextOf(reference.Inlines),
        Emphasis emphasis => TextOf(emphasis.Inlines),
        _ => "",
    }));

    [Fact]
    public void Every_mnemonic_of_the_W65C02S_has_its_description_in_English_and_in_French_and_its_flags()
    {
        Assert.True(Loaded.Parts.TryGet("core.w65c02s", out var cpu));
        var table = cpu.Data.Opcodes!;
        var tables = new[] { "en", "fr" }.ToDictionary(
            language => language,
            language => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(CoreFolder, "lang", language + ".json")))!);

        Assert.Equal(98, table.Mnemonics.Count);
        foreach (var (mnemonic, data) in table.Mnemonics)
        {
            foreach (var (language, strings) in tables)
                Assert.True(strings.TryGetValue(data.DescriptionKey, out var text) && text.Length > 0, $"{mnemonic} has no {language} description {data.DescriptionKey}.");
        }

        Assert.Equal(StatusFlags.Negative | StatusFlags.Zero | StatusFlags.Carry, table.Mnemonics["ASL"].Modifies);
        Assert.Equal(StatusFlags.None, table.Mnemonics["STA"].Modifies);
        Assert.Equal(StatusFlags.Zero, table.Mnemonics["TSB"].Modifies);
    }
}
