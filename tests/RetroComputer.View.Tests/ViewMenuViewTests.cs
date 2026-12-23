using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The "×" on every tab and the View menu of the top bar, in the real window with the core mod.</summary>
public sealed class ViewMenuViewTests : IDisposable
{
    private readonly SteppedLogic _logic = new SteppedLogic();
    private readonly MainWindow _window;

    public ViewMenuViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => Career.Announcement.IsShown);
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private DrawerView Left => Find<DrawerView>(_window, "LeftDrawer");

    private static Control CloseButton(Control tab) =>
        tab.GetVisualDescendants().OfType<Control>().Single(control => control.Classes.Contains("tab-close"));

    private MenuItem[] MenuLines()
    {
        var menu = Find<MenuItem>(_window, "ViewMenu");
        menu.IsSubMenuOpen = true;
        Render();
        return [.. menu.GetRealizedContainers().OfType<MenuItem>()];
    }

    private MenuItem Line(string id) => MenuLines().Single(line => ((ViewMenuItem)line.DataContext!).Id == id);

    private static void Choose(MenuItem line) => line.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    [AvaloniaFact]
    public void Every_tab_has_a_close_button_and_a_click_on_it_closes_the_panel_only()
    {
        foreach (var drawer in Career.Drawers.All)
        {
            var view = Find<DrawerView>(_window, drawer.Side + "Drawer");
            foreach (var tab in drawer.Tabs)
                Assert.NotNull(CloseButton(Tab(view, tab.Id)!));
        }

        var shop = Tab(Left, CorePanels.Shop)!;
        Click(_window, CloseButton(shop));
        Render();

        Assert.Null(Tab(Left, CorePanels.Shop));
        Assert.Equal([CorePanels.Shop], Career.Drawers.ClosedPanels);
        Assert.Equal(CorePanels.Inventory, Career.Drawers.Left.ActiveTab?.Id);
        Assert.True(Career.Drawers.Left.IsOpen);
    }

    [AvaloniaFact]
    public void The_View_menu_of_the_top_bar_opens_on_a_click()
    {
        var menu = Find<MenuItem>(_window, "ViewMenu");
        Assert.True(menu.IsEffectivelyEnabled, $"disabled; command={menu.Command}, toggle={menu.ToggleType}, lines={menu.ItemCount}");

        Click(_window, menu);
        Render();

        Assert.True(menu.IsSubMenuOpen);
    }

    [AvaloniaFact]
    public void The_View_menu_lists_the_available_panels_with_the_open_ones_ticked()
    {
        Click(_window, CloseButton(Tab(Left, CorePanels.Shop)!));
        Render();

        var lines = MenuLines();

        var ids = lines.Select(line => ((ViewMenuItem)line.DataContext!).Id).ToArray();
        Assert.Contains(CorePanels.Inventory, ids);
        Assert.DoesNotContain(ids, id => id.StartsWith(CorePanels.DatasheetPrefix, StringComparison.Ordinal));
        Assert.Contains(CorePanels.OpcodeSheet, ids);
        Assert.DoesNotContain(CorePanels.ArduinoMegaFace, ids);
        Assert.True(Line(CorePanels.Inventory).IsChecked);
        Assert.False(Line(CorePanels.Shop).IsChecked);
        Assert.Equal("Shop", ((ViewMenuItem)Line(CorePanels.Shop).DataContext!).Title.Text);
    }

    [AvaloniaFact]
    public void Choosing_a_closed_panel_in_the_menu_reopens_its_tab_where_it_was()
    {
        Click(_window, CloseButton(Tab(Left, CorePanels.Shop)!));
        Render();

        Choose(Line(CorePanels.Shop));
        Render();

        Assert.NotNull(Tab(Left, CorePanels.Shop));
        Assert.Equal(CorePanels.Shop, Career.Drawers.Left.ActiveTab?.Id);
        Assert.True(Line(CorePanels.Shop).IsChecked);
    }

    [AvaloniaFact]
    public void Choosing_an_open_panel_in_the_menu_highlights_it_and_its_tab_blinks()
    {
        var tab = Tab(Left, CorePanels.Shop)!;
        Click(_window, Tab(Left, CorePanels.Inventory)!);
        Career.Drawers.Left.IsOpen = false;
        Render();
        Assert.DoesNotContain("blink", tab.Classes);

        Choose(Line(CorePanels.Shop));
        Render();

        Assert.True(Career.Drawers.Left.IsOpen);
        Assert.Equal(CorePanels.Shop, Career.Drawers.ActivePanel?.Id);
        Assert.Contains("blink", tab.Classes);
        Assert.Contains(Career.Drawers.Left.Tabs, shown => shown.Id == CorePanels.Shop);
    }
}
