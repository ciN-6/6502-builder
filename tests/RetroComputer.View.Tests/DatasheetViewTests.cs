using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Datasheet panel of one part on screen, over the core mod: the generated part and the text core wrote.</summary>
public sealed class DatasheetViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s";
    private readonly List<DatasheetViewModel> _datasheets = [];
    private readonly Window _window;
    private readonly DatasheetView _view;

    public DatasheetViewTests()
    {
        _view = new DatasheetView { DataContext = Panel(Cpu) };
        _window = new Window { Width = 520, Height = 900, Content = _view };
        _window.Show();
        Render();
    }

    private DatasheetViewModel Panel(string partId)
    {
        var mods = CurrentApp.Mods;
        var panel = new DatasheetViewModel(partId, PartDatasheets.Load(mods, CurrentApp.Localizer), mods.Parts);
        _datasheets.Add(panel);
        return panel;
    }

    public void Dispose()
    {
        _window.Close();
        foreach (var datasheet in _datasheets)
            datasheet.Dispose();
    }

    [AvaloniaFact]
    public void The_panel_has_no_selector_and_shows_the_name_the_pinout_the_pins_and_the_text_core_wrote()
    {
        Assert.Empty(_view.GetVisualDescendants().OfType<ComboBox>());
        Assert.Equal("W65C02S microprocessor", Find<TextBlock>(_view, "PartName").Text);
        Assert.Single(Find<ExplanationView>(_view, "Pinout").GetVisualDescendants().OfType<FigureControl>());
        Assert.Equal(40, Find<ItemsControl>(_view, "Pins").ItemCount);
        var written = Find<ExplanationView>(_view, "Written");
        Assert.NotEmpty(written.Blocks);
        Assert.Contains(written.Blocks, block => block.Classes.Contains("figure"));
    }

    [AvaloniaFact]
    public void A_part_core_wrote_no_text_for_still_shows_the_generated_part_and_its_pins()
    {
        _view.DataContext = Panel("core.led");
        Render();

        Assert.Empty(Find<ExplanationView>(_view, "Written").Blocks);
        Assert.Equal(2, Find<ItemsControl>(_view, "Pins").ItemCount);
    }
}
