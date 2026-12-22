using System.Collections.Immutable;
using Avalonia.Controls;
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
}
