using RetroComputer.Game.Drawers;
using System.Text.Json;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

/// <summary>The four drawers around the workbench and the panels they hold as tabs, on the view models alone.</summary>
public sealed class DrawerTests
{
    private static DrawersViewModel AllCorePanelsShown(DrawerLayout? layout = null)
    {
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All, layout);
        foreach (var panel in CorePanels.All)
            drawers.ShowPanel(panel.Id);
        return drawers;
    }

    private static string[] TabIds(DrawerViewModel drawer) => drawer.Tabs.Select(tab => tab.Id).ToArray();

    [Fact]
    public void The_default_arrangement_puts_each_panel_in_its_drawer()
    {
        var drawers = AllCorePanelsShown();

        Assert.Equal([CorePanels.Inventory, CorePanels.Shop], TabIds(drawers.Left));
        Assert.Equal(CorePanels.Inventory, drawers.Left.ActiveTab?.Id);
        Assert.True(drawers.Left.IsOpen);

        Assert.Equal([CorePanels.Instruction, CorePanels.TechTree, CorePanels.Editor], TabIds(drawers.Right));
        Assert.Equal(CorePanels.Instruction, drawers.Right.ActiveTab?.Id);
        Assert.True(drawers.Right.IsOpen);

        Assert.Equal([CorePanels.Console], TabIds(drawers.Bottom));
        Assert.True(drawers.Bottom.IsOpen);

        Assert.Equal([CorePanels.ArduinoMegaFace, CorePanels.ProgrammerFace], TabIds(drawers.Top));
        Assert.False(drawers.Top.IsOpen);
    }

    [Fact]
    public void Dragging_a_tab_to_another_drawer_moves_it_there_and_shows_it()
    {
        var drawers = AllCorePanelsShown();

        drawers.MovePanel(CorePanels.Instruction, DrawerSide.Left);

        Assert.Equal([CorePanels.Inventory, CorePanels.Shop, CorePanels.Instruction], TabIds(drawers.Left));
        Assert.Equal(CorePanels.Instruction, drawers.Left.ActiveTab?.Id);
        Assert.True(drawers.Left.ActiveTab!.IsActive);
        Assert.False(drawers.Left.Tabs[0].IsActive);
        Assert.Equal([CorePanels.TechTree, CorePanels.Editor], TabIds(drawers.Right));
        Assert.Equal(CorePanels.TechTree, drawers.Right.ActiveTab?.Id);
    }

    [Fact]
    public void Dragging_a_tab_onto_a_folded_drawer_opens_it()
    {
        var drawers = AllCorePanelsShown();

        drawers.MovePanel(CorePanels.Console, DrawerSide.Top);

        Assert.True(drawers.Top.IsOpen);
        Assert.Equal(CorePanels.Console, drawers.Top.ActiveTab?.Id);
        Assert.Empty(drawers.Bottom.Tabs);
        Assert.False(drawers.Bottom.IsExpanded);
    }

    [Fact]
    public void A_click_on_the_active_tab_folds_the_drawer_and_another_click_opens_it_again()
    {
        var drawers = AllCorePanelsShown();
        var inventory = drawers.Left.Tabs[0];

        drawers.Left.SelectTabCommand.Execute(inventory);
        Assert.False(drawers.Left.IsOpen);
        Assert.False(drawers.Left.IsExpanded);

        drawers.Left.SelectTabCommand.Execute(inventory);
        Assert.True(drawers.Left.IsExpanded);
        Assert.Equal(inventory, drawers.Left.ActiveTab);
    }

    [Fact]
    public void A_click_on_another_tab_shows_it_and_opens_a_folded_drawer()
    {
        var drawers = AllCorePanelsShown();
        var programmer = drawers.Top.Tabs[1];

        drawers.Top.SelectTabCommand.Execute(programmer);

        Assert.True(drawers.Top.IsExpanded);
        Assert.Equal(programmer, drawers.Top.ActiveTab);
    }

    [Fact]
    public void The_toggle_folds_and_opens_a_drawer_on_the_same_tab()
    {
        var drawers = AllCorePanelsShown();

        drawers.Right.IsOpen = false;
        Assert.False(drawers.Right.IsExpanded);

        drawers.Right.IsOpen = true;
        Assert.True(drawers.Right.IsExpanded);
        Assert.Equal(CorePanels.Instruction, drawers.Right.ActiveTab?.Id);
    }

    [Fact]
    public void A_drawer_resized_by_its_inner_edge_stays_within_bounds()
    {
        var drawers = AllCorePanelsShown();

        drawers.Left.Resize(350);
        Assert.Equal(350, drawers.Left.Size);

        drawers.Left.Resize(10);
        Assert.Equal(DrawerLayout.MinimumSize, drawers.Left.Size);
    }

    [Fact]
    public void No_panel_shows_until_it_is_shown()
    {
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All);

        Assert.All(drawers.All, drawer => Assert.Empty(drawer.Tabs));
        Assert.All(drawers.All, drawer => Assert.False(drawer.IsExpanded));
    }

    [Fact]
    public void A_panel_a_tech_opens_appears_in_its_default_drawer_among_its_tabs_in_order()
    {
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All);
        drawers.ShowPanel(CorePanels.Instruction);
        drawers.ShowPanel(CorePanels.Editor);

        drawers.ShowPanel(CorePanels.TechTree);

        Assert.Equal([CorePanels.Instruction, CorePanels.TechTree, CorePanels.Editor], TabIds(drawers.Right));
        Assert.Equal(CorePanels.Instruction, drawers.Right.ActiveTab?.Id);
    }

    [Fact]
    public void A_panel_a_tech_opens_appears_where_the_player_had_put_it()
    {
        var before = AllCorePanelsShown();
        before.MovePanel(CorePanels.Editor, DrawerSide.Bottom);
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All, before.ToLayout());

        drawers.ShowPanel(CorePanels.Editor);

        Assert.Equal([CorePanels.Editor], TabIds(drawers.Bottom));
        Assert.Empty(drawers.Right.Tabs);
    }

    [Fact]
    public void A_layout_with_an_unknown_panel_id_loads_without_it_and_the_default_fills_the_gap()
    {
        var layout = new DrawerLayout([
            new DrawerState(DrawerSide.Left, ["some-mod.retired", CorePanels.Instruction], "some-mod.retired", true, 300),
            new DrawerState(DrawerSide.Right, [CorePanels.Shop, CorePanels.Instruction], CorePanels.Shop, false, 500),
        ]);

        var drawers = AllCorePanelsShown(layout);

        Assert.Equal([CorePanels.Instruction, CorePanels.Inventory], TabIds(drawers.Left));
        Assert.Equal(CorePanels.Instruction, drawers.Left.ActiveTab?.Id);
        Assert.Equal([CorePanels.Shop, CorePanels.TechTree, CorePanels.Editor], TabIds(drawers.Right));
        Assert.False(drawers.Right.IsOpen);
        Assert.Equal(500, drawers.Right.Size);
        Assert.Equal([CorePanels.Console], TabIds(drawers.Bottom));
        Assert.Equal([CorePanels.ArduinoMegaFace, CorePanels.ProgrammerFace], TabIds(drawers.Top));
        Assert.DoesNotContain(drawers.ToLayout().Drawers, drawer => drawer.Panels.Contains("some-mod.retired"));
    }

    [Fact]
    public void The_layout_survives_a_round_trip_through_json()
    {
        var drawers = AllCorePanelsShown();
        drawers.MovePanel(CorePanels.Instruction, DrawerSide.Left);
        drawers.Bottom.IsOpen = false;
        drawers.Right.Resize(333);

        var json = JsonSerializer.Serialize(drawers.ToLayout());
        var reloaded = AllCorePanelsShown(JsonSerializer.Deserialize<DrawerLayout>(json));

        Assert.Contains("\"Left\"", json);
        Assert.Equal(drawers.ToLayout().Drawers.Select(Describe), reloaded.ToLayout().Drawers.Select(Describe));
    }

    [Fact]
    public void A_panel_hidden_leaves_its_drawer_and_comes_back_in_its_place()
    {
        var drawers = AllCorePanelsShown();
        drawers.MovePanel(CorePanels.Instruction, DrawerSide.Left);
        drawers.HidePanel(CorePanels.Shop);

        Assert.Equal([CorePanels.Inventory, CorePanels.Instruction], TabIds(drawers.Left));

        drawers.ShowPanel(CorePanels.Shop);

        Assert.Equal([CorePanels.Inventory, CorePanels.Shop, CorePanels.Instruction], TabIds(drawers.Left));
    }

    [Fact]
    public void Hiding_the_tab_shown_shows_another_and_leaves_no_hole_in_the_saved_layout()
    {
        var drawers = AllCorePanelsShown();
        drawers.OpenPanel(CorePanels.ArduinoMegaFace);
        drawers.HidePanel(CorePanels.ArduinoMegaFace);

        Assert.Equal(CorePanels.ProgrammerFace, drawers.Top.ActiveTab?.Id);
        var top = drawers.ToLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Top);
        Assert.Equal(CorePanels.ProgrammerFace, top.ActivePanel);

        drawers.HidePanel(CorePanels.ProgrammerFace);
        drawers.HidePanel(CorePanels.ProgrammerFace);

        Assert.Empty(drawers.Top.Tabs);
        Assert.Null(drawers.Top.ActiveTab);
        Assert.False(drawers.Top.IsExpanded);
        Assert.Null(drawers.ToLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Top).ActivePanel);
        Assert.Throws<ArgumentException>(() => drawers.HidePanel("some-mod.unknown"));
    }

    private static string Describe(DrawerState state) =>
        $"{state.Side}: {string.Join(",", state.Panels)} active {state.ActivePanel} open {state.IsOpen} size {state.Size}";
}
