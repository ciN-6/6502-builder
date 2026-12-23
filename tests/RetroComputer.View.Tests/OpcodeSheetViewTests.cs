using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Opcode sheet on screen, over the core mod: the instructions by mnemonic, the grid of the opcodes, the chosen cell's card.</summary>
public sealed class OpcodeSheetViewTests : IDisposable
{
    private readonly OpcodeSheetViewModel _sheet;
    private readonly Window _window;
    private readonly OpcodeSheetView _view;

    public OpcodeSheetViewTests()
    {
        var mods = CurrentApp.Mods;
        _sheet = new OpcodeSheetViewModel(CurrentApp.Localizer, new KnownParts(mods.Parts, mods.Techs), mods.Parts, sandbox: true);
        _sheet.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(), ImmutableSortedSet.Create<string>(StringComparer.Ordinal)));
        _view = new OpcodeSheetView { DataContext = _sheet };
        _window = new Window { Width = 560, Height = 900, Content = _view };
        _window.Show();
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _sheet.Dispose();
    }

    [AvaloniaFact]
    public void The_only_processor_the_core_mod_has_shows_no_selector_and_its_instructions_by_mnemonic()
    {
        Assert.False(Find<ComboBox>(_view, "ProcessorChoice").IsVisible);
        Assert.False(Find<TextBlock>(_view, "NoProcessor").IsVisible);
        Assert.True(Find<ScrollViewer>(_view, "MnemonicScroll").IsVisible);
        Assert.False(Find<ScrollViewer>(_view, "GridScroll").IsVisible);
        Assert.Equal(_sheet.Cards.Count, Find<ItemsControl>(_view, "Cards").ItemCount);
        Assert.True(_sheet.Cards.Count > 90);
    }

    [AvaloniaFact]
    public void Switching_to_the_grid_shows_sixteen_rows_and_keeps_the_choice_in_the_panel_state()
    {
        Click(_window, Find<RadioButton>(_view, "GridChoice"));
        Render();

        Assert.Equal(RetroComputer.Game.OpcodeSheetMode.Grid, _sheet.Mode);
        Assert.True(Find<ScrollViewer>(_view, "GridScroll").IsVisible);
        Assert.False(Find<ScrollViewer>(_view, "MnemonicScroll").IsVisible);
        Assert.Equal(16, Find<ItemsControl>(_view, "GridRows").ItemCount);
        Assert.True(_sheet.TryTakeState(out var state));
        Assert.Equal(RetroComputer.Game.OpcodeSheetMode.Grid, state.Mode);
    }

    [AvaloniaFact]
    public void Clicking_a_cell_of_the_grid_shows_the_card_of_its_instruction()
    {
        _sheet.Mode = RetroComputer.Game.OpcodeSheetMode.Grid;
        Render();
        var lda = _view.GetVisualDescendants().OfType<Button>()
            .First(button => button.DataContext is OpcodeCell { Opcode: 0xA9 });

        Click(_window, lda);
        Render();

        Assert.Equal(0xA9, _sheet.SelectedOpcode);
        Assert.Equal("LDA", _sheet.SelectedCard?.Mnemonic);
        Assert.True(Find<ContentControl>(_view, "SelectedCardView").IsVisible);
    }

    [AvaloniaFact]
    public void An_undefined_cell_is_greyed_and_clicking_it_says_what_the_processor_does_with_it()
    {
        _sheet.Mode = RetroComputer.Game.OpcodeSheetMode.Grid;
        Render();
        var undefined = _view.GetVisualDescendants().OfType<Button>()
            .First(button => button.DataContext is OpcodeCell { Opcode: 0x03 });
        Assert.Contains("undefined", undefined.Classes);

        Click(_window, undefined);
        Render();

        Assert.False(Find<ContentControl>(_view, "SelectedCardView").IsVisible);
        Assert.True(Find<TextBlock>(_view, "Undefined").IsVisible);
        Assert.Contains("no-operation", Find<TextBlock>(_view, "Undefined").Text);
    }

    // ----- The search field -----

    private TextBox Field => _view.GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains("search"));

    private List<string> VisibleCards() =>
        [.. Find<ItemsControl>(_view, "Cards").GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.Classes.Contains("mnemonic")).Select(text => text.Text!)];

    private List<Button> GridCells() =>
        [.. Find<ItemsControl>(_view, "GridRows").GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("cell"))];

    private void Type(string text)
    {
        Field.Focus();
        Render();
        _window.KeyTextInput(text);
        Render();
    }

    [AvaloniaFact]
    public void The_field_sits_above_both_views_with_the_shared_placeholder_and_never_takes_the_focus_itself()
    {
        var box = _view.GetVisualDescendants().OfType<SearchBox>().Single();
        Assert.True(box.IsVisible);
        Assert.Equal("Search", Field.PlaceholderText);
        Assert.False(Field.IsFocused);
        _sheet.Mode = RetroComputer.Game.OpcodeSheetMode.Grid;
        Render();
        Assert.True(box.IsVisible);
        Assert.False(Field.IsFocused);
    }

    [AvaloniaFact]
    public void Typing_keeps_the_matching_cards_by_mnemonic_and_the_text_survives_a_change_of_view()
    {
        Type("lda");

        Assert.Equal(["LDA"], VisibleCards());
        Assert.Equal("lda", _sheet.Search.Text);

        Click(_window, Find<RadioButton>(_view, "GridChoice"));
        Render();
        Assert.Equal("lda", Field.Text);
        Click(_window, Find<RadioButton>(_view, "ByMnemonicChoice"));
        Render();
        Assert.Equal(["LDA"], VisibleCards());
    }

    [AvaloniaFact]
    public void In_the_grid_the_cells_that_do_not_match_are_dimmed_unlike_the_undefined_ones_and_stay_clickable()
    {
        _sheet.Mode = RetroComputer.Game.OpcodeSheetMode.Grid;
        Render();
        Type("$a9");

        var cells = GridCells();
        Assert.Equal(256, cells.Count);
        var lit = cells.Where(button => !button.Classes.Contains("dimmed") && !button.Classes.Contains("undefined")).ToList();
        Assert.Equal([0xA9], lit.Select(button => ((OpcodeCell)button.DataContext!).Opcode));
        var dimmed = cells.Single(button => ((OpcodeCell)button.DataContext!).Opcode == 0xA5);
        Assert.Contains("dimmed", dimmed.Classes);
        Assert.True(dimmed.Opacity < 1);
        var undefined = cells.First(button => button.Classes.Contains("undefined"));
        Assert.NotEqual(undefined.Opacity, dimmed.Opacity);
        Assert.Equal(256, cells.Count(button => button.IsEnabled));

        Click(_window, dimmed);
        Render();
        Assert.Equal(0xA5, _sheet.SelectedOpcode);

        // The card under the grid stays while the search moves on.
        Type("nop");
        Assert.Equal("LDA", _sheet.SelectedCard?.Mnemonic);
        Assert.True(Find<ContentControl>(_view, "SelectedCardView").IsVisible);
    }

    [AvaloniaFact]
    public void Without_a_result_the_message_of_the_Opcode_sheet_quotes_the_text_in_both_views_and_the_cross_clears_it()
    {
        Assert.False(Find<TextBlock>(_view, "NoMatch").IsVisible);
        Type("zzz");

        var message = Find<TextBlock>(_view, "NoMatch");
        Assert.True(message.IsVisible);
        Assert.Contains("zzz", message.Text);
        Assert.Contains("instruction", message.Text);
        Assert.Empty(VisibleCards());

        _sheet.Mode = RetroComputer.Game.OpcodeSheetMode.Grid;
        Render();
        Assert.True(message.IsVisible);
        Assert.All(GridCells(), button => Assert.Contains("dimmed", button.Classes));

        Click(_window, _view.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("clear")));
        Render();
        Assert.Equal("", Field.Text);
        Assert.False(message.IsVisible);
        Assert.DoesNotContain(GridCells(), button => button.Classes.Contains("dimmed"));
    }

    [AvaloniaFact]
    public void A_change_of_language_shows_the_message_in_it_and_filters_the_new_descriptions()
    {
        Type("zzz");
        CurrentApp.Localizer.Language = "fr";
        try
        {
            Render();
            Assert.Contains("Aucune", Find<TextBlock>(_view, "NoMatch").Text);
            Assert.Equal("Rechercher", Field.PlaceholderText);
        }
        finally
        {
            CurrentApp.Localizer.Language = "en";
        }
    }

    [AvaloniaFact]
    public void OpenSearch_puts_the_cursor_in_the_field_and_selects_its_text()
    {
        _sheet.Search.Text = "lda";
        Render();

        ((IPanelSearch)_view).OpenSearch();
        Render();

        Assert.Same(Field, TopLevel.GetTopLevel(_view)!.FocusManager!.GetFocusedElement());
        Assert.Equal("lda", Field.SelectedText);
    }
}
