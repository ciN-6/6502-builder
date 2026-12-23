using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Datasheet menu of the top bar and the panel of each part, in the real window with the core mod.</summary>
public sealed class DatasheetMenuViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Breadboard = "core.breadboard";

    private readonly SteppedLogic _logic = new SteppedLogic();
    private readonly MainWindow _window;

    public DatasheetMenuViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Buy(Career, Cpu);
        Buy(Career, Breadboard);
        Render();
    }

    public void Dispose()
    {
        CurrentApp.Localizer.Language = "en";
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private DrawerView Right => Find<DrawerView>(_window, "RightDrawer");

    private MenuItem Menu => Find<MenuItem>(_window, "DatasheetMenu");

    private MenuItem[] Lines()
    {
        Menu.IsSubMenuOpen = true;
        Render();
        return [.. Menu.GetRealizedContainers().OfType<MenuItem>()];
    }

    private MenuItem Line(string partId) => Lines().Single(line => ((DatasheetMenuItem)line.DataContext!).PartId == partId);

    private static void Choose(MenuItem line) => line.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    private static Control CloseButton(Control tab) =>
        tab.GetVisualDescendants().OfType<Control>().Single(control => control.Classes.Contains("tab-close"));

    [AvaloniaFact]
    public void The_Datasheet_menu_sits_in_the_top_bar_beside_View_and_lists_the_known_parts_by_name_with_none_ticked()
    {
        Assert.Equal("Datasheet", Menu.Header);
        Assert.True(Menu.IsEnabled);

        var lines = Lines();

        Assert.Contains(Cpu, lines.Select(line => ((DatasheetMenuItem)line.DataContext!).PartId));
        Assert.Equal("W65C02S microprocessor", ((DatasheetMenuItem)Line(Cpu).DataContext!).Name);
        Assert.All(lines, line => Assert.False(line.IsChecked));
    }

    [AvaloniaFact]
    public void The_Datasheet_menu_opens_on_a_click()
    {
        Assert.True(Menu.IsEffectivelyEnabled);

        Click(_window, Menu);
        Render();

        Assert.True(Menu.IsSubMenuOpen);
    }

    [AvaloniaFact]
    public void Datasheet_is_no_longer_a_line_of_the_View_menu()
    {
        Assert.DoesNotContain(Career.Drawers.ViewMenu, item => item.Id.StartsWith(CorePanels.DatasheetPrefix, StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void Choosing_a_part_creates_its_panel_named_after_it_and_ticks_the_line_and_choosing_it_again_highlights_it()
    {
        Choose(Line(Cpu));
        Render();

        var tab = Tab(Right, CorePanels.DatasheetOf(Cpu));
        Assert.NotNull(tab);
        Assert.Contains(tab.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "W65C02S microprocessor");
        Assert.True(Line(Cpu).IsChecked);
        Assert.Equal(CorePanels.DatasheetOf(Cpu), Career.Drawers.Right.ActiveTab?.Id);
        Assert.DoesNotContain("blink", tab.Classes);

        Career.Drawers.Right.IsOpen = false;
        Choose(Line(Cpu));
        Render();

        Assert.Single(Career.Drawers.OpenDatasheets);
        Assert.True(Career.Drawers.Right.IsOpen);
        Assert.Contains("blink", tab.Classes);
    }

    [AvaloniaFact]
    public void The_panel_shows_the_part_without_a_selector_and_its_tab_closes_and_unticks_the_line()
    {
        Choose(Line(Cpu));
        Render();
        Assert.Equal("W65C02S microprocessor", Find<TextBlock>(Right, "PartName").Text);
        Assert.Empty(Right.GetVisualDescendants().OfType<ComboBox>());

        Menu.IsSubMenuOpen = false;
        Render();
        Click(_window, CloseButton(Tab(Right, CorePanels.DatasheetOf(Cpu))!));
        Render();

        Assert.Null(Tab(Right, CorePanels.DatasheetOf(Cpu)));
        Assert.False(Line(Cpu).IsChecked);
        Assert.Empty(Career.Drawers.OpenDatasheets);
    }

    [AvaloniaFact]
    public void The_tab_is_translated_when_the_language_changes()
    {
        Choose(Line(Breadboard));
        Render();

        CurrentApp.Localizer.Language = "fr";
        Render();

        var title = Career.Drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.DatasheetOf(Breadboard)).Title.Text;
        Assert.Equal("Plaque d'essai", title);
        Assert.Contains(Tab(Right, CorePanels.DatasheetOf(Breadboard))!.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == title);
    }
}
