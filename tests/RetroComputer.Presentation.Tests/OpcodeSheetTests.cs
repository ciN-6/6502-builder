using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The Opcode sheet panel: the processor picked among those the player knows, the instructions by mnemonic with their
/// description, flags and addressing modes, the grid of the 256 opcodes, and what the career keeps.
/// </summary>
public sealed class OpcodeSheetTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Small = "test.small-cpu";
    private static readonly TechData Opening = new("core.opening", "core.tech.opening", [], unlockedParts: [new(Cpu, null, SaleMoment.Unlock)]);

    private readonly Localizer _localizer = Localizer();
    private readonly List<OpcodeSheetViewModel> _panels = [];

    public OpcodeSheetTests()
    {
        _localizer.AddTable("en", """
            {
              "core.opcode.lda": "Loads the accumulator.", "core.opcode.bne": "Branches if not zero.", "core.opcode.bra": "Branches always.",
              "core.opcode.sta": "Stores the accumulator.", "core.opcode.nop": "Does nothing.", "core.opcode.asl": "Shifts left.",
              "core.ui.opcode-sheet.mode.immediate": "Immediate", "core.ui.opcode-sheet.mode.absolute-x": "Absolute, X",
              "core.ui.opcode-sheet.mode.relative": "Relative", "core.ui.opcode-sheet.mode.implied": "Implied",
              "core.ui.opcode-sheet.page-crossed": "+{cycles} if a page is crossed",
              "core.ui.opcode-sheet.branch-taken": "+{taken} if taken, +{far} if it goes to another page",
              "core.ui.opcode-sheet.branch-always-page": "+{far} if it goes to another page",
              "core.ui.opcode-sheet.undefined": "Undefined: acts as a no-op of {bytes} bytes and {cycles} cycles.",
              "core.ui.opcode-sheet.bytes": "{bytes} {bytes, plural, one {byte} other {bytes}}",
              "core.ui.opcode-sheet.cycles": "{cycles} {cycles, plural, one {cycle} other {cycles}}",
              "core.ui.opcode-sheet.no-match": "No instruction matches \"{text}\".",
              "test.part.small-cpu": "Small CPU"
            }
            """);
        _localizer.AddTable("fr", """
            { "core.opcode.lda": "Charge l'accumulateur.", "core.opcode.nop": "Ne fait rien, opération élémentaire.",
              "core.ui.opcode-sheet.no-match": "Rien ne correspond à « {text} ».", "test.part.small-cpu": "Petit CPU" }
            """);
    }

    public void Dispose()
    {
        foreach (var panel in _panels)
            panel.Dispose();
    }

    private static OpcodeTable SmallTable()
    {
        var opcodes = new OpcodeData[256];
        Array.Fill(opcodes, new OpcodeData(null, AddressingMode.Implied, 1, 1));
        opcodes[0xEA] = new OpcodeData("NOP", AddressingMode.Implied, 1, 2);
        return new OpcodeTable(opcodes, new Dictionary<string, MnemonicData> { ["NOP"] = new("core.opcode.nop", StatusFlags.None) });
    }

    private static PartRegistry Registry(bool second = false)
    {
        var parts = Parts();
        if (second)
        {
            parts.Register(new PartData(
                Small, "test.part.small-cpu", [new(1, "VDD", PinKind.Power), new(2, "VSS", PinKind.Ground)], new DipPackage(2, DipWidth.Narrow),
                new Money(100), opcodes: SmallTable()));
        }
        return parts;
    }

    private OpcodeSheetViewModel Panel(bool sandbox = false, bool second = false)
    {
        var parts = Registry(second);
        var techs = new TechTree([Opening], parts);
        var panel = new OpcodeSheetViewModel(_localizer, new KnownParts(parts, techs), parts, sandbox);
        _panels.Add(panel);
        return panel;
    }

    private static CareerSummary Career(string[] unlocked, params PartAtGrade[] inventory) => new(
        1, default, ImmutableSortedDictionary.CreateRange(inventory.Select(part => KeyValuePair.Create(part, 1))),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, unlocked));

    private static TopologyPart Placed(string partId, bool second = true) =>
        new(new PlacedPart(1, partId, null, default, [], null), Registry(second).TryGet(partId, out var part) ? part.Data : Breadboard.Data,
            [], [], 0, 0, PartStanding.Installed);

    private static string[] Ids(OpcodeSheetViewModel panel) => [.. panel.Choices.Select(choice => choice.PartId)];

    [Fact]
    public void With_no_processor_known_the_panel_says_so_and_shows_nothing()
    {
        var panel = Panel();

        panel.Update(Career([]));

        Assert.False(panel.HasProcessor);
        Assert.False(panel.HasSelector);
        Assert.Empty(panel.Choices);
        Assert.Null(panel.ProcessorId);
        Assert.Empty(panel.Cards);
        Assert.Empty(panel.Cells);
    }

    [Fact]
    public void A_processor_a_tech_put_on_sale_is_known_and_a_part_with_no_opcode_table_never_is()
    {
        var panel = Panel();

        panel.Update(Career([Opening.Id], new PartAtGrade(Board, null)));

        Assert.Equal([Cpu], Ids(panel));
    }

    [Fact]
    public void A_processor_in_the_inventory_or_in_a_build_is_known_without_any_sale()
    {
        var inInventory = Panel(second: true);
        inInventory.Update(Career([], new PartAtGrade(Small, null)));
        var inBuild = Panel(second: true);
        inBuild.Update(Career([]));
        inBuild.OnPartsPlaced([Placed(Small)]);

        Assert.Equal([Small], Ids(inInventory));
        Assert.Equal([Small], Ids(inBuild));
    }

    [Fact]
    public void In_the_Sandbox_every_processor_is_known()
    {
        var panel = Panel(sandbox: true, second: true);

        panel.Update(Career([]));

        Assert.Equal([Small, Cpu], Ids(panel));
    }

    [Fact]
    public void A_single_processor_has_no_selector_and_is_shown_at_once()
    {
        var panel = Panel();

        panel.Update(Career([Opening.Id]));

        Assert.True(panel.HasProcessor);
        Assert.False(panel.HasSelector);
        Assert.Equal(Cpu, panel.ProcessorId);
        Assert.NotEmpty(panel.Cards);
    }

    [Fact]
    public void Several_processors_have_a_selector_and_the_player_picks_one()
    {
        var panel = Panel(sandbox: true, second: true);
        panel.Update(Career([]));

        Assert.True(panel.HasSelector);
        Assert.Equal(["Small CPU", "W65C02S microprocessor"], panel.Choices.Select(choice => choice.Name));

        panel.Choose(Small);

        Assert.Equal(Small, panel.ProcessorId);
        Assert.Equal(["NOP"], panel.Cards.Select(card => card.Mnemonic));
    }

    [Fact]
    public void A_processor_not_offered_cannot_be_chosen()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        panel.Choose(Small);

        Assert.Equal(Cpu, panel.ProcessorId);
        Assert.False(panel.TryTakeState(out _));
    }

    [Fact]
    public void By_mnemonic_each_instruction_has_its_description_its_flags_and_its_addressing_modes_in_the_order_of_their_opcodes()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        var lda = panel.Cards.Single(card => card.Mnemonic == "LDA");

        Assert.Equal("Loads the accumulator.", lda.Description);
        Assert.Equal(["N", "V", "B", "D", "I", "Z", "C"], lda.Flags.Select(flag => flag.Letter));
        Assert.Equal(["N", "Z"], lda.Flags.Where(flag => flag.Modified).Select(flag => flag.Letter));
        Assert.Equal([0xA1, 0xA5, 0xA9, 0xAD, 0xB1, 0xB2, 0xB5, 0xB9, 0xBD], lda.Modes.Select(row => row.Opcode));
        var immediate = lda.Modes.Single(row => row.Opcode == 0xA9);
        Assert.Equal(("$A9", "#", "Immediate", 2, 2, null), (immediate.OpcodeText, immediate.Notation, immediate.Name, immediate.Bytes, immediate.Cycles, immediate.AddedCycles));
        Assert.Equal(("2 bytes", "2 cycles"), (immediate.BytesText, immediate.CyclesText));
        Assert.Equal(panel.Cards.Select(card => card.Mnemonic).Order(StringComparer.Ordinal), panel.Cards.Select(card => card.Mnemonic));
    }

    [Fact]
    public void A_page_crossed_and_a_branch_taken_show_the_cycles_they_add()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        var lda = panel.Cards.Single(card => card.Mnemonic == "LDA");
        var sta = panel.Cards.Single(card => card.Mnemonic == "STA");
        var bne = panel.Cards.Single(card => card.Mnemonic == "BNE");
        var bra = panel.Cards.Single(card => card.Mnemonic == "BRA");

        Assert.Equal("+1 if a page is crossed", lda.Modes.Single(row => row.Opcode == 0xBD).AddedCycles);
        Assert.Null(sta.Modes.Single(row => row.Opcode == 0x9D).AddedCycles);
        Assert.Equal("+1 if taken, +2 if it goes to another page", Assert.Single(bne.Modes).AddedCycles);
        Assert.Equal("+1 if it goes to another page", Assert.Single(bra.Modes).AddedCycles);
    }

    [Fact]
    public void The_grid_has_256_cells_the_row_is_the_high_nibble_and_the_column_the_low_one()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        Assert.Equal(256, panel.Cells.Count);
        Assert.Equal(Enumerable.Range(0, 256), panel.Cells.Select(cell => cell.Opcode));
        var lda = panel.Cells[0xA9];
        Assert.Equal((0xA, 0x9), (lda.Opcode >> 4, lda.Opcode & 0xF));
        Assert.Equal(("LDA", "#", false), (lda.Mnemonic, lda.ModeText, lda.IsUndefined));
        Assert.Equal(212, panel.Cells.Count(cell => !cell.IsUndefined));
        Assert.True(panel.Cells[0x03].IsUndefined);
        Assert.Null(panel.Cells[0x03].Mnemonic);
    }

    [Fact]
    public void The_grid_is_laid_in_sixteen_rows_labelled_by_the_high_nibble_under_columns_labelled_by_the_low_one()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        Assert.Equal(16, panel.GridRows.Count);
        Assert.Equal("A", panel.GridRows[10].Label);
        Assert.Equal(Enumerable.Range(0, 16).Select(code => 0xA0 + code), panel.GridRows[10].Cells.Select(cell => cell.Opcode));
        Assert.Equal(["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "A", "B", "C", "D", "E", "F"], panel.ColumnLabels);
    }

    [Fact]
    public void Choosing_a_cell_shows_the_card_of_its_mnemonic_with_the_cell_s_mode_marked()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        panel.SelectCell(0xBD);

        Assert.Equal(0xBD, panel.SelectedOpcode);
        var card = panel.SelectedCard!;
        Assert.Equal("LDA", card.Mnemonic);
        Assert.Equal(panel.Cards.Single(each => each.Mnemonic == "LDA").Description, card.Description);
        Assert.Equal([0xBD], card.Modes.Where(row => row.IsSelected).Select(row => row.Opcode));
        Assert.Equal(panel.Cards.Single(each => each.Mnemonic == "LDA").Modes.Count, card.Modes.Count);
        Assert.Null(panel.SelectedUndefined);
    }

    [Fact]
    public void Choosing_an_undefined_cell_says_what_the_processor_does_with_it()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));

        panel.SelectCell(0x02);

        Assert.Equal(0x02, panel.SelectedOpcode);
        Assert.Null(panel.SelectedCard);
        Assert.Equal("Undefined: acts as a no-op of 2 bytes and 2 cycles.", panel.SelectedUndefined);
    }

    [Fact]
    public void Choosing_a_mnemonic_in_its_view_clears_the_cell_and_a_new_processor_clears_it_too()
    {
        var panel = Panel(sandbox: true, second: true);
        panel.Update(Career([]));
        panel.Choose(Cpu);
        panel.SelectCell(0xA9);

        panel.Choose(Small);

        Assert.Null(panel.SelectedOpcode);
        Assert.Null(panel.SelectedCard);
    }

    [Fact]
    public void A_change_of_language_translates_the_descriptions_again()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));
        var changed = new List<string?>();
        panel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _localizer.Language = "fr";

        Assert.Equal("Charge l'accumulateur.", panel.Cards.Single(card => card.Mnemonic == "LDA").Description);
        Assert.Contains(nameof(OpcodeSheetViewModel.Cards), changed);
    }

    [Fact]
    public void The_reading_starts_by_mnemonic_and_changing_it_is_kept_to_save_once_with_the_career()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));
        Assert.Equal(OpcodeSheetMode.ByMnemonic, panel.Mode);
        Assert.False(panel.TryTakeState(out _));

        panel.Mode = OpcodeSheetMode.Grid;

        Assert.True(panel.IsGrid);
        Assert.False(panel.IsByMnemonic);
        Assert.True(panel.TryTakeState(out var state));
        Assert.Equal(new OpcodeSheetPanelState(null, OpcodeSheetMode.Grid), state);
        Assert.False(panel.TryTakeState(out _));
    }

    [Fact]
    public void Choosing_a_processor_is_kept_to_save()
    {
        var panel = Panel(sandbox: true, second: true);
        panel.Update(Career([]));

        panel.Choose(Small);

        Assert.True(panel.TryTakeState(out var state));
        Assert.Equal(new OpcodeSheetPanelState(Small, OpcodeSheetMode.ByMnemonic), state);
    }

    [Fact]
    public void A_saved_career_shows_the_processor_and_the_reading_its_player_left()
    {
        var panel = Panel(sandbox: true, second: true);
        panel.Restore(new OpcodeSheetPanelState(Small, OpcodeSheetMode.Grid));

        panel.Update(Career([]));

        Assert.Equal(Small, panel.ProcessorId);
        Assert.Equal(OpcodeSheetMode.Grid, panel.Mode);
        Assert.False(panel.TryTakeState(out _));
    }

    [Fact]
    public void A_processor_whose_mod_vanished_is_not_shown_and_stays_in_the_save_until_the_player_chooses_another()
    {
        var panel = Panel(sandbox: true, second: true);
        panel.Restore(new OpcodeSheetPanelState("gone.cpu", OpcodeSheetMode.Grid));

        panel.Update(Career([]));

        Assert.DoesNotContain("gone.cpu", Ids(panel));
        Assert.NotEqual("gone.cpu", panel.ProcessorId);
        Assert.False(panel.TryTakeState(out _));

        panel.Choose(Small);
        Assert.True(panel.TryTakeState(out var state));
        Assert.Equal(new OpcodeSheetPanelState(Small, OpcodeSheetMode.Grid), state);
    }

    // ----- The search field -----

    private OpcodeSheetViewModel Searching()
    {
        var panel = Panel();
        panel.Update(Career([Opening.Id]));
        return panel;
    }

    private static string[] Mnemonics(OpcodeSheetViewModel panel) => [.. panel.Cards.Select(card => card.Mnemonic)];

    private static string[] Lit(OpcodeSheetViewModel panel) => [.. panel.Cells.Where(cell => !cell.IsDimmed).Select(cell => cell.OpcodeText)];

    [Theory]
    [InlineData("lda")]
    [InlineData("LDA")]
    [InlineData("$a9")]
    [InlineData("a9")]
    [InlineData("accumulator loads")]
    public void By_mnemonic_the_mnemonic_the_opcode_or_a_word_of_the_description_keeps_the_whole_card(string typed)
    {
        var panel = Searching();
        var all = Mnemonics(panel);
        var modes = panel.Cards.Single(card => card.Mnemonic == "LDA").Modes.Select(mode => mode.Opcode).ToList();
        Assert.True(modes.Count > 1);

        panel.Search.Text = typed;

        Assert.Contains("LDA", Mnemonics(panel));
        Assert.Equal(modes, panel.Cards.Single(card => card.Mnemonic == "LDA").Modes.Select(mode => mode.Opcode));
        Assert.Equal(all.Where(Mnemonics(panel).Contains), Mnemonics(panel));
        Assert.False(panel.Search.IsNoMatchShown);
    }

    [Fact]
    public void The_cards_that_do_not_match_go_and_the_order_does_not_change()
    {
        var panel = Searching();
        var all = Mnemonics(panel);

        panel.Search.Text = "lda";

        Assert.Equal(["LDA"], Mnemonics(panel));
        panel.Search.Text = "";
        Assert.Equal(all, Mnemonics(panel));
        panel.Search.Text = "  ";
        Assert.Equal(all, Mnemonics(panel));
        Assert.DoesNotContain(panel.Cells, cell => cell.IsDimmed);
        Assert.False(panel.Search.IsNoMatchShown);
    }

    [Theory]
    [InlineData("Immediate")]
    [InlineData("absolute")]
    [InlineData("zp,x")]
    [InlineData("#")]
    public void Neither_the_addressing_mode_nor_its_notation_make_an_instruction_match(string typed)
    {
        var panel = Searching();

        panel.Search.Text = typed;

        Assert.DoesNotContain("LDA", Mnemonics(panel));
        Assert.All(panel.Cells.Where(cell => !cell.IsUndefined), cell => Assert.True(cell.IsDimmed));
    }

    [Fact]
    public void A_flag_does_not_make_an_instruction_match()
    {
        var panel = Searching();

        panel.Search.Text = "Carry";

        Assert.Empty(panel.Cards);
        Assert.Empty(Lit(panel));
    }

    [Fact]
    public void In_the_grid_each_cell_is_judged_alone_and_none_leaves_its_place()
    {
        var panel = Searching();
        panel.Mode = OpcodeSheetMode.Grid;
        var places = panel.Cells.Select(cell => cell.Opcode).ToList();

        panel.Search.Text = "lda";
        var lda = panel.Cells.Where(cell => cell.Mnemonic == "LDA").Select(cell => cell.OpcodeText).ToList();
        Assert.NotEmpty(lda);
        Assert.Equal(lda.Order(), Lit(panel).Order());

        panel.Search.Text = "$a9";
        Assert.Equal(["$A9"], Lit(panel));
        panel.Search.Text = "a9";
        Assert.Equal(["$A9"], Lit(panel));

        panel.Search.Text = "$02";
        Assert.Equal(["$02"], Lit(panel));
        Assert.True(panel.Cells[2].IsUndefined);
        Assert.Equal(256, panel.Cells.Count);
        Assert.Equal(places, panel.Cells.Select(cell => cell.Opcode));
        Assert.Equal(16, panel.GridRows.Count);
        Assert.All(panel.GridRows, row => Assert.Equal(16, row.Cells.Count));
    }

    [Fact]
    public void The_selection_stays_while_the_player_searches_even_if_its_cell_is_dimmed()
    {
        var panel = Searching();
        panel.Mode = OpcodeSheetMode.Grid;
        panel.SelectCell(0xA9);

        panel.Search.Text = "nop";

        Assert.Equal(0xA9, panel.SelectedOpcode);
        Assert.Equal("LDA", panel.SelectedCard?.Mnemonic);
        Assert.True(panel.Cells[0xA9].IsDimmed);
    }

    [Fact]
    public void Without_a_result_the_message_quotes_the_text_in_both_views()
    {
        var panel = Searching();

        panel.Search.Text = " zzz ";
        Assert.True(panel.Search.IsNoMatchShown);
        Assert.Equal("No instruction matches \"zzz\".", panel.Search.NoMatch.Text);
        panel.Mode = OpcodeSheetMode.Grid;
        Assert.True(panel.Search.IsNoMatchShown);
        Assert.All(panel.Cells, cell => Assert.True(cell.IsDimmed));

        panel.Search.Text = "lda";
        Assert.False(panel.Search.IsNoMatchShown);
    }

    [Fact]
    public void An_undefined_opcode_found_by_its_hex_is_a_result_in_the_grid_only()
    {
        var panel = Searching();
        panel.Search.Text = "$02";
        Assert.True(panel.Search.IsNoMatchShown);

        panel.Mode = OpcodeSheetMode.Grid;
        Assert.False(panel.Search.IsNoMatchShown);
    }

    [Fact]
    public void The_text_is_kept_when_the_view_or_the_processor_changes_and_is_never_saved()
    {
        var panel = Panel(sandbox: true, second: true);
        panel.Update(Career([]));
        panel.Choose(Cpu);
        panel.TryTakeState(out _);

        panel.Search.Text = "lda";
        panel.Mode = OpcodeSheetMode.Grid;
        panel.Choose(Small);
        panel.Mode = OpcodeSheetMode.ByMnemonic;

        Assert.Equal("lda", panel.Search.Text);
        Assert.Empty(panel.Cards);
        Assert.True(panel.Search.IsNoMatchShown);
        panel.Choose(Cpu);
        Assert.Equal(["LDA"], Mnemonics(panel));
    }

    [Fact]
    public void The_field_is_hidden_while_no_processor_is_known()
    {
        var panel = Panel();
        panel.Update(Career([]));
        Assert.False(panel.Search.IsFieldVisible);

        panel.Update(Career([Opening.Id]));
        Assert.True(panel.Search.IsFieldVisible);
    }

    [Fact]
    public void A_word_typed_without_accent_finds_an_accented_description_and_a_change_of_language_filters_again()
    {
        var panel = Searching();
        panel.Search.Text = "operation elementaire";
        Assert.Empty(panel.Cards);

        _localizer.Language = "fr";
        try
        {
            Assert.Contains("NOP", Mnemonics(panel));
            panel.Search.Text = "zzz";
            Assert.Equal("Rien ne correspond à « zzz ».", panel.Search.NoMatch.Text);
            panel.Search.Text = "operation elementaire";
            Assert.Equal(["NOP"], Mnemonics(panel));
        }
        finally
        {
            _localizer.Language = "en";
        }
        Assert.Empty(panel.Cards);
    }
}
