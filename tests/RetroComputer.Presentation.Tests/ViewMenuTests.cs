using RetroComputer.Game.Drawers;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

/// <summary>Closing a panel from its tab, and the View menu that lists, highlights and reopens the available panels.</summary>
public sealed class ViewMenuTests
{
    private static DrawersViewModel Available(DrawerLayout? layout = null, params string[] ids)
    {
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All, layout);
        foreach (var id in ids.Length > 0 ? ids : [CorePanels.Inventory, CorePanels.Shop, CorePanels.Instruction, CorePanels.TechTree])
            drawers.MakeAvailable(id);
        return drawers;
    }

    private static string[] TabIds(DrawerViewModel drawer) => drawer.Tabs.Select(tab => tab.Id).ToArray();

    [Fact]
    public void The_close_button_of_a_tab_takes_the_panel_away_and_keeps_it_closed()
    {
        var drawers = Available();
        var changes = 0;
        drawers.LayoutChanged += (_, _) => changes++;

        drawers.Left.Tabs[1].CloseCommand.Execute(null);

        Assert.Equal([CorePanels.Inventory], TabIds(drawers.Left));
        Assert.Equal([CorePanels.Shop], drawers.ClosedPanels);
        Assert.Equal([CorePanels.Shop], drawers.ToLayout().ClosedPanels);
        Assert.True(changes > 0);
    }

    [Fact]
    public void A_panel_the_player_closed_does_not_come_back_when_it_is_made_available_again()
    {
        var drawers = Available();
        drawers.ClosePanel(CorePanels.Shop);

        drawers.MakeAvailable(CorePanels.Shop);

        Assert.Equal([CorePanels.Inventory], TabIds(drawers.Left));
    }

    [Fact]
    public void A_panel_not_closed_appears_by_itself_when_it_is_made_available()
    {
        var drawers = Available(ids: [CorePanels.Inventory]);
        Assert.Equal([CorePanels.Inventory], TabIds(drawers.Left));

        drawers.MakeAvailable(CorePanels.Shop);

        Assert.Equal([CorePanels.Inventory, CorePanels.Shop], TabIds(drawers.Left));
    }

    [Fact]
    public void The_View_menu_lists_only_the_available_panels_and_ticks_the_open_ones()
    {
        var drawers = Available();
        drawers.ClosePanel(CorePanels.Shop);

        Assert.Equal(
            [(CorePanels.Inventory, true), (CorePanels.Shop, false), (CorePanels.Instruction, true), (CorePanels.TechTree, true)],
            drawers.ViewMenu.Select(item => (item.Id, item.IsOpen)));
        Assert.DoesNotContain(drawers.ViewMenu, item => item.Id == CorePanels.Console);
    }

    [Fact]
    public void A_panel_that_stops_being_available_leaves_the_View_menu_and_comes_back_with_its_closed_state()
    {
        var drawers = Available(ids: [CorePanels.ArduinoMegaFace]);
        drawers.ClosePanel(CorePanels.ArduinoMegaFace);

        drawers.MakeUnavailable(CorePanels.ArduinoMegaFace);
        Assert.Empty(drawers.ViewMenu);

        drawers.MakeAvailable(CorePanels.ArduinoMegaFace);
        var item = Assert.Single(drawers.ViewMenu);
        Assert.False(item.IsOpen);
    }

    [Fact]
    public void Choosing_a_closed_panel_reopens_it_in_the_tab_group_and_place_it_had()
    {
        var drawers = Available();
        drawers.MovePanel(CorePanels.Instruction, DrawerSide.Left);
        Assert.True(drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End));
        var group = drawers.Left.Groups[1];
        Assert.Equal([CorePanels.Shop], group.Tabs.Select(tab => tab.Id));
        drawers.ClosePanel(CorePanels.Instruction);

        drawers.ViewMenu.Single(item => item.Id == CorePanels.Instruction).ChooseCommand.Execute(null);
        Assert.Equal([CorePanels.Inventory, CorePanels.Instruction], drawers.Left.Groups[0].Tabs.Select(tab => tab.Id));
        Assert.Empty(drawers.ClosedPanels);

        drawers.ClosePanel(CorePanels.Shop);
        drawers.ViewMenu.Single(item => item.Id == CorePanels.Shop).ChooseCommand.Execute(null);
        Assert.Equal([CorePanels.Shop], drawers.Left.Groups[1].Tabs.Select(tab => tab.Id));
    }

    [Fact]
    public void A_panel_closed_with_no_place_of_its_own_reopens_in_its_default_drawer()
    {
        var drawers = Available();
        drawers.ClosePanel(CorePanels.TechTree);

        drawers.ViewMenu.Single(item => item.Id == CorePanels.TechTree).ChooseCommand.Execute(null);

        Assert.Equal([CorePanels.Instruction, CorePanels.TechTree], TabIds(drawers.Right));
    }

    [Fact]
    public void Choosing_an_open_panel_highlights_it_without_closing_it()
    {
        var drawers = Available();
        drawers.Right.IsOpen = false;
        drawers.Left.SelectTabCommand.Execute(drawers.Left.Tabs[1]);
        drawers.Activate(CorePanels.Shop);
        var tech = drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.TechTree);
        Assert.NotSame(tech, drawers.Right.ActiveTab);
        var blinks = tech.BlinkCount;

        drawers.ViewMenu.Single(item => item.Id == CorePanels.TechTree).ChooseCommand.Execute(null);

        Assert.True(drawers.Right.IsOpen);
        Assert.Same(tech, drawers.Right.ActiveTab);
        Assert.Same(tech, drawers.ActivePanel);
        Assert.True(tech.BlinkCount > blinks);
        Assert.Empty(drawers.ClosedPanels);
        Assert.True(drawers.ViewMenu.Single(item => item.Id == CorePanels.TechTree).IsOpen);
    }

    [Fact]
    public void An_action_that_opens_a_closed_panel_reopens_it()
    {
        var drawers = Available();
        drawers.ClosePanel(CorePanels.Instruction);

        drawers.OpenPanel(CorePanels.Instruction);

        Assert.Same(drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.Instruction), drawers.Right.ActiveTab);
        Assert.Empty(drawers.ClosedPanels);
    }

    [Fact]
    public void Closed_panels_stay_closed_in_a_drawers_model_built_from_the_saved_layout()
    {
        var drawers = Available();
        drawers.ClosePanel(CorePanels.Shop);
        var layout = drawers.ToLayout();

        var reloaded = Available(layout);

        Assert.Equal([CorePanels.Inventory], TabIds(reloaded.Left));
        Assert.Equal([CorePanels.Shop], reloaded.ClosedPanels);
        Assert.False(reloaded.ViewMenu.Single(item => item.Id == CorePanels.Shop).IsOpen);

        var rearranged = Available().Rearranged(layout);
        Assert.Equal([CorePanels.Inventory], TabIds(rearranged.Left));
        Assert.Equal([CorePanels.Shop], rearranged.ClosedPanels);
    }
}
