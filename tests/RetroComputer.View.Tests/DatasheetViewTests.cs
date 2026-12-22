using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Datasheet on screen, over the core mod: the choice of a part, the generated part, the text core wrote.</summary>
public sealed class DatasheetViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s";
    private readonly DatasheetViewModel _datasheet;
    private readonly Window _window;
    private readonly DatasheetView _view;

    public DatasheetViewTests()
    {
        var mods = CurrentApp.Mods;
        _datasheet = new DatasheetViewModel(
            PartDatasheets.Load(mods, CurrentApp.Localizer), new KnownParts(mods.Parts, mods.Techs), mods.Parts, sandbox: true);
        _datasheet.Update(new CareerSummary(
            1, default, System.Collections.Immutable.ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            System.Collections.Immutable.ImmutableSortedSet.Create<string>(StringComparer.Ordinal)));
        _view = new DatasheetView { DataContext = _datasheet };
        _window = new Window { Width = 520, Height = 900, Content = _view };
        _window.Show();
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _datasheet.Dispose();
    }

    [AvaloniaFact]
    public void Nothing_is_shown_but_the_choice_until_the_player_picks_a_part()
    {
        Assert.True(Find<TextBlock>(_view, "NoPart").IsVisible);
        Assert.Empty(_view.GetVisualDescendants().OfType<FigureControl>());
        Assert.NotEmpty(Find<ComboBox>(_view, "PartChoice").Items);
    }

    [AvaloniaFact]
    public void Picking_a_part_shows_its_name_its_pinout_its_pins_and_the_text_core_wrote()
    {
        _datasheet.Choose(Cpu);
        Render();

        Assert.False(Find<TextBlock>(_view, "NoPart").IsVisible);
        Assert.Equal("W65C02S microprocessor", Find<TextBlock>(_view, "PartName").Text);
        Assert.Single(Find<ExplanationView>(_view, "Pinout").GetVisualDescendants().OfType<FigureControl>());
        Assert.Equal(40, Find<ItemsControl>(_view, "Pins").ItemCount);
        var written = Find<ExplanationView>(_view, "Written");
        Assert.NotEmpty(written.Blocks);
        Assert.Contains(written.Blocks, block => block.Classes.Contains("figure"));
    }

    [AvaloniaFact]
    public void A_part_core_wrote_no_text_for_still_shows_the_generated_part_and_its_grades()
    {
        _datasheet.Choose("core.clock-module");
        Render();

        Assert.Empty(Find<ExplanationView>(_view, "Written").Blocks);
        Assert.Equal(2, Find<ItemsControl>(_view, "Grades").ItemCount);
        Assert.Equal(3, Find<ItemsControl>(_view, "Pins").ItemCount);
    }

    [AvaloniaFact]
    public void Choosing_in_the_list_picks_the_part()
    {
        var choice = Find<ComboBox>(_view, "PartChoice");

        choice.SelectedItem = _datasheet.Choices.Single(each => each.PartId == Cpu);
        Render();

        Assert.Equal(Cpu, _datasheet.PartId);
    }
}
