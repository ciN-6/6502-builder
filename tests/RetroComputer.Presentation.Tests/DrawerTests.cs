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
        // Every panel but the oscilloscope's face, which only the default arrangement's test shows: the others move the
        // Console about as the one panel of the bottom drawer.
        foreach (var panel in CorePanels.All.Where(panel => panel.Id != CorePanels.OscilloscopeFace))
            drawers.ShowPanel(panel.Id);
        return drawers;
    }

    private static string[] TabIds(DrawerViewModel drawer) => drawer.Tabs.Select(tab => tab.Id).ToArray();

    [Fact]
    public void The_default_arrangement_puts_each_panel_in_its_drawer()
    {
        var drawers = AllCorePanelsShown();
        drawers.ShowPanel(CorePanels.OscilloscopeFace);

        Assert.Equal([CorePanels.Inventory, CorePanels.Shop], TabIds(drawers.Left));
        Assert.Equal(CorePanels.Inventory, drawers.Left.ActiveTab?.Id);
        Assert.True(drawers.Left.IsOpen);

        Assert.Equal([CorePanels.Instruction, CorePanels.TechTree, CorePanels.Editor, CorePanels.Calculator, CorePanels.OpcodeSheet], TabIds(drawers.Right));
        Assert.Equal(CorePanels.Instruction, drawers.Right.ActiveTab?.Id);
        Assert.True(drawers.Right.IsOpen);

        Assert.Equal([CorePanels.Console, CorePanels.OscilloscopeFace], TabIds(drawers.Bottom));
        Assert.True(drawers.Bottom.IsOpen);

        Assert.Equal([CorePanels.ControlPanel, CorePanels.ArduinoMegaFace], TabIds(drawers.Top));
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
        Assert.Equal([CorePanels.TechTree, CorePanels.Editor, CorePanels.Calculator, CorePanels.OpcodeSheet], TabIds(drawers.Right));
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

    private static DrawersViewModel LeftSplitInTwoGroups()
    {
        var drawers = AllCorePanelsShown();
        drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);
        drawers.MovePanel(CorePanels.Instruction, drawers.Left.Groups[1]);
        return drawers;
    }

    [Fact]
    public void A_click_on_the_active_tab_of_any_group_folds_the_whole_drawer()
    {
        var drawers = LeftSplitInTwoGroups();
        var left = drawers.Left;
        Assert.Equal(2, left.Groups.Count);
        Assert.True(left.IsExpanded);

        left.SelectTabCommand.Execute(left.Groups[1].ActiveTab);

        Assert.False(left.IsOpen);
        Assert.False(left.IsExpanded);

        left.IsOpen = true;
        left.SelectTabCommand.Execute(left.Groups[0].ActiveTab);

        Assert.False(left.IsOpen);
    }

    [Fact]
    public void A_click_on_a_tab_of_the_folded_drawer_opens_it_on_that_tab_in_its_group()
    {
        var drawers = LeftSplitInTwoGroups();
        var left = drawers.Left;
        var firstGroupTab = left.Groups[0].ActiveTab;
        var shop = left.Groups[1].Tabs.Single(tab => tab.Id == CorePanels.Shop);
        left.IsOpen = false;

        left.SelectTabCommand.Execute(shop);

        Assert.True(left.IsExpanded);
        Assert.Equal(shop, left.Groups[1].ActiveTab);
        Assert.Equal(firstGroupTab, left.Groups[0].ActiveTab);
        Assert.Equal(2, left.Groups.Count);
    }

    [Fact]
    public void The_toggle_folds_and_opens_a_drawer_with_all_its_groups()
    {
        var left = LeftSplitInTwoGroups().Left;
        var active = left.Groups.Select(group => group.ActiveTab).ToList();

        left.IsOpen = false;
        Assert.False(left.IsExpanded);
        left.IsOpen = true;

        Assert.True(left.IsExpanded);
        Assert.Equal(active, left.Groups.Select(group => group.ActiveTab));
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
    public void A_layout_saved_with_the_programmer_s_old_face_loads_without_its_tab_and_keeps_the_other_panels()
    {
        var layout = new DrawerLayout([
            DrawerState.Single(DrawerSide.Top, ["core.face.programmer", CorePanels.ArduinoMegaFace], "core.face.programmer", true, 300),
        ]);

        var drawers = AllCorePanelsShown(layout);

        Assert.DoesNotContain("core.face.programmer", TabIds(drawers.Top));
        Assert.Contains(CorePanels.ArduinoMegaFace, TabIds(drawers.Top));
        Assert.DoesNotContain(drawers.ToLayout().Drawers, drawer => drawer.Groups.Any(group => group.Panels.Contains("core.face.programmer")));
    }

    [Fact]
    public void A_layout_with_an_unknown_panel_id_loads_without_it_and_the_default_fills_the_gap()
    {
        var layout = new DrawerLayout([
            DrawerState.Single(DrawerSide.Left, ["some-mod.retired", CorePanels.Instruction], "some-mod.retired", true, 300),
            DrawerState.Single(DrawerSide.Right, [CorePanels.Shop, CorePanels.Instruction], CorePanels.Shop, false, 500),
        ]);

        var drawers = AllCorePanelsShown(layout);

        Assert.Equal([CorePanels.Instruction, CorePanels.Inventory], TabIds(drawers.Left));
        Assert.Equal(CorePanels.Instruction, drawers.Left.ActiveTab?.Id);
        Assert.Equal([CorePanels.Shop, CorePanels.TechTree, CorePanels.Editor, CorePanels.Calculator, CorePanels.OpcodeSheet], TabIds(drawers.Right));
        Assert.False(drawers.Right.IsOpen);
        Assert.Equal(500, drawers.Right.Size);
        Assert.Equal([CorePanels.Console], TabIds(drawers.Bottom));
        Assert.Equal([CorePanels.ControlPanel, CorePanels.ArduinoMegaFace], TabIds(drawers.Top));
        Assert.DoesNotContain(drawers.ToLayout().Drawers, drawer => drawer.Groups[0].Panels.Contains("some-mod.retired"));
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

        Assert.Equal(CorePanels.ControlPanel, drawers.Top.ActiveTab?.Id);
        var top = drawers.ToLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Top);
        Assert.Equal(CorePanels.ControlPanel, top.Groups[0].ActivePanel);

        drawers.HidePanel(CorePanels.ArduinoMegaFace);
        drawers.HidePanel(CorePanels.ArduinoMegaFace);
        drawers.HidePanel(CorePanels.ControlPanel);

        Assert.Empty(drawers.Top.Tabs);
        Assert.Null(drawers.Top.ActiveTab);
        Assert.False(drawers.Top.IsExpanded);
        Assert.Null(drawers.ToLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Top).Groups[0].ActivePanel);
        Assert.Throws<ArgumentException>(() => drawers.HidePanel("some-mod.unknown"));
    }

    [Fact]
    public void A_new_career_has_one_tab_group_per_drawer_with_the_whole_share()
    {
        var drawers = AllCorePanelsShown();

        Assert.All(drawers.All, drawer => Assert.Single(drawer.Groups));
        Assert.All(drawers.ToLayout().Drawers, drawer => Assert.Equal(1, Assert.Single(drawer.Groups).Share));
        Assert.Same(drawers.Left.Groups[0].Tabs, drawers.Left.Tabs);
        Assert.Same(drawers.Left.Groups[0].ActiveTab, drawers.Left.ActiveTab);
    }

    [Fact]
    public void A_panel_not_yet_shown_appears_in_the_group_the_player_left_it_at_its_rank_among_the_tabs()
    {
        var layout = new DrawerLayout([
            new DrawerState(DrawerSide.Right,
            [
                new TabGroupState([CorePanels.Instruction], CorePanels.Instruction, 1),
                new TabGroupState([CorePanels.Shop, CorePanels.TechTree, CorePanels.Editor], CorePanels.Shop, 1),
            ], true, 300),
        ]);
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All, layout);
        drawers.ShowPanel(CorePanels.Shop);
        drawers.ShowPanel(CorePanels.Editor);

        drawers.ShowPanel(CorePanels.TechTree);

        Assert.Empty(drawers.Right.Groups[0].Tabs);
        Assert.Equal([CorePanels.Shop, CorePanels.TechTree, CorePanels.Editor], drawers.Right.Groups[1].Tabs.Select(tab => tab.Id));
    }

    [Fact]
    public void A_panel_never_placed_and_not_yet_shown_appears_at_the_end_of_the_first_group_of_its_default_drawer()
    {
        var layout = new DrawerLayout([
            new DrawerState(DrawerSide.Left,
            [
                new TabGroupState([CorePanels.Shop], CorePanels.Shop, 1),
                new TabGroupState(["some-mod.retired"], null, 1),
            ], true, 300),
        ]);
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All, layout);
        drawers.ShowPanel(CorePanels.Shop);

        drawers.ShowPanel(CorePanels.Inventory);

        var group = Assert.Single(drawers.Left.Groups);
        Assert.Equal([CorePanels.Shop, CorePanels.Inventory], group.Tabs.Select(tab => tab.Id));
    }

    [Fact]
    public void A_saved_layout_with_several_groups_keeps_them_in_order_with_their_shares_as_proportions()
    {
        var layout = new DrawerLayout([
            new DrawerState(DrawerSide.Bottom,
            [
                new TabGroupState([CorePanels.Console], CorePanels.Console, 3),
                new TabGroupState([CorePanels.Editor], CorePanels.Editor, 1),
            ], true, 200),
        ]);

        var bottom = AllCorePanelsShown(layout).Bottom;

        Assert.Equal(2, bottom.Groups.Count);
        Assert.Equal([CorePanels.Console], bottom.Groups[0].Tabs.Select(tab => tab.Id));
        Assert.Equal([CorePanels.Editor], bottom.Groups[1].Tabs.Select(tab => tab.Id));
        Assert.Equal([0.75, 0.25], bottom.Groups.Select(group => group.Share));
    }

    [Fact]
    public void A_group_left_empty_by_an_unknown_id_is_dropped_and_a_panel_never_placed_goes_to_the_end_of_the_first_group()
    {
        var layout = new DrawerLayout([
            new DrawerState(DrawerSide.Left,
            [
                new TabGroupState([CorePanels.Shop], CorePanels.Shop, 1),
                new TabGroupState(["some-mod.retired"], null, 1),
            ], true, 300),
        ]);

        var left = AllCorePanelsShown(layout).Left;

        var group = Assert.Single(left.Groups);
        Assert.Equal([CorePanels.Shop, CorePanels.Inventory], group.Tabs.Select(tab => tab.Id));
        Assert.Equal(1, group.Share);
    }

    [Fact]
    public void A_split_layout_survives_a_round_trip_through_json()
    {
        var layout = new DrawerLayout([
            new DrawerState(DrawerSide.Right,
            [
                new TabGroupState([CorePanels.Shop, CorePanels.TechTree], CorePanels.TechTree, 0.6),
                new TabGroupState([CorePanels.Instruction], CorePanels.Instruction, 0.4),
            ], true, 350),
        ]);

        var reloaded = JsonSerializer.Deserialize<DrawerLayout>(JsonSerializer.Serialize(layout));
        var drawers = AllCorePanelsShown(reloaded);

        var right = drawers.ToLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Right);
        Assert.Equal([[CorePanels.Shop, CorePanels.TechTree, CorePanels.Editor, CorePanels.Calculator, CorePanels.OpcodeSheet], [CorePanels.Instruction]], right.Groups.Select(group => group.Panels));
        Assert.Equal([CorePanels.TechTree, CorePanels.Instruction], right.Groups.Select(group => group.ActivePanel));
        Assert.Equal([0.6, 0.4], right.Groups.Select(group => group.Share));
    }

    private static (DrawersViewModel Drawers, DrawerViewModel Right) ThreeGroupsRight(double length)
    {
        var drawers = AllCorePanelsShown();
        drawers.MovePanel(CorePanels.Console, DrawerSide.Right, DrawerEnd.Start);
        drawers.MovePanel(CorePanels.Shop, DrawerSide.Right, DrawerEnd.End);
        drawers.Right.Length = length;
        return (drawers, drawers.Right);
    }

    [Fact]
    public void Moving_the_handle_between_two_groups_grows_one_and_shrinks_the_other_by_the_same_share()
    {
        var (drawers, right) = ThreeGroupsRight(900);
        var shares = right.Groups.Select(group => group.Share).ToArray();

        right.MoveGroupHandle(0, shares[0] + 0.1);

        Assert.Equal(shares[0] + 0.1, right.Groups[0].Share, 6);
        Assert.Equal(shares[1] - 0.1, right.Groups[1].Share, 6);
        Assert.Equal(shares[2], right.Groups[2].Share, 6);
        Assert.Equal(1, right.Groups.Sum(group => group.Share), 6);
    }

    [Fact]
    public void The_handle_stops_where_a_group_would_get_shorter_than_the_minimum_size()
    {
        var (drawers, right) = ThreeGroupsRight(600);
        var minimum = DrawerLayout.MinimumSize / 600;
        var pair = right.Groups[0].Share + right.Groups[1].Share;

        right.MoveGroupHandle(0, 0);
        Assert.Equal(minimum, right.Groups[0].Share, 6);
        Assert.Equal(pair - minimum, right.Groups[1].Share, 6);

        right.MoveGroupHandle(0, 1);
        Assert.Equal(pair - minimum, right.Groups[0].Share, 6);
        Assert.Equal(minimum, right.Groups[1].Share, 6);
        Assert.Equal(1, right.Groups.Sum(group => group.Share), 6);
    }

    [Fact]
    public void Shares_are_proportions_so_a_resized_drawer_keeps_them()
    {
        var (drawers, right) = ThreeGroupsRight(900);
        right.MoveGroupHandle(0, 0.5);
        var shares = right.Groups.Select(group => group.Share).ToArray();

        right.Length = 600;
        right.Resize(500);

        Assert.Equal(shares, right.Groups.Select(group => group.Share));
        Assert.Equal(shares, drawers.ToLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Right).Groups.Select(group => group.Share));
    }

    [Fact]
    public void Shares_moved_by_a_handle_survive_a_round_trip_through_json()
    {
        var (drawers, right) = ThreeGroupsRight(900);
        right.MoveGroupHandle(1, 0.8);
        var layout = drawers.ToLayout();

        var reloaded = AllCorePanelsShown(JsonSerializer.Deserialize<DrawerLayout>(JsonSerializer.Serialize(layout)));

        Assert.Equal(right.Groups.Select(group => group.Share), reloaded.Right.Groups.Select(group => group.Share));
    }

    private static string[][] GroupIds(DrawerViewModel drawer) =>
        drawer.Groups.Select(group => group.Tabs.Select(tab => tab.Id).ToArray()).ToArray();

    [Theory]
    [InlineData(DrawerSide.Left, DrawerEnd.Start)]
    [InlineData(DrawerSide.Left, DrawerEnd.End)]
    [InlineData(DrawerSide.Right, DrawerEnd.Start)]
    [InlineData(DrawerSide.Right, DrawerEnd.End)]
    [InlineData(DrawerSide.Top, DrawerEnd.Start)]
    [InlineData(DrawerSide.Top, DrawerEnd.End)]
    [InlineData(DrawerSide.Bottom, DrawerEnd.Start)]
    [InlineData(DrawerSide.Bottom, DrawerEnd.End)]
    public void Dropping_a_tab_on_an_end_of_a_drawer_makes_a_new_group_there_which_shows_it(DrawerSide side, DrawerEnd end)
    {
        var drawers = AllCorePanelsShown();
        var drawer = drawers[side];
        var before = drawer.Groups[0].Tabs.Select(tab => tab.Id).ToArray();
        var moved = drawers.All.First(other => other != drawer).Groups[0].Tabs[0].Id;

        Assert.True(drawers.MovePanel(moved, side, end));

        Assert.Equal(2, drawer.Groups.Count);
        var created = drawer.Groups[end == DrawerEnd.Start ? 0 : 1];
        var kept = drawer.Groups[end == DrawerEnd.Start ? 1 : 0];
        Assert.Equal([moved], created.Tabs.Select(tab => tab.Id));
        Assert.Equal(before, kept.Tabs.Select(tab => tab.Id));
        Assert.Equal(moved, created.ActiveTab?.Id);
        Assert.True(created.ActiveTab!.IsActive);
        Assert.True(drawer.IsOpen);
        Assert.Equal(1, drawer.Groups.Sum(group => group.Share), 6);
        Assert.Equal(0.5, created.Share, 6);
    }

    [Fact]
    public void Dropping_a_tab_on_a_group_of_another_drawer_adds_it_to_that_group_and_shows_it()
    {
        var drawers = AllCorePanelsShown();

        drawers.MovePanel(CorePanels.Instruction, drawers.Left.Groups[0]);

        Assert.Equal([CorePanels.Inventory, CorePanels.Shop, CorePanels.Instruction], TabIds(drawers.Left));
        Assert.Equal(CorePanels.Instruction, drawers.Left.Groups[0].ActiveTab?.Id);
        Assert.Equal([CorePanels.TechTree, CorePanels.Editor, CorePanels.Calculator, CorePanels.OpcodeSheet], TabIds(drawers.Right));
    }

    [Fact]
    public void Dropping_a_tab_on_another_group_of_the_same_drawer_moves_it_between_groups()
    {
        var drawers = AllCorePanelsShown();
        drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);

        drawers.MovePanel(CorePanels.Inventory, drawers.Left.Groups[1]);

        Assert.Equal([[CorePanels.Shop, CorePanels.Inventory]], GroupIds(drawers.Left));
    }

    [Fact]
    public void A_group_left_without_a_tab_disappears_and_its_neighbours_take_its_share()
    {
        var drawers = AllCorePanelsShown();
        drawers.MovePanel(CorePanels.Console, DrawerSide.Right, DrawerEnd.Start);
        drawers.MovePanel(CorePanels.Shop, DrawerSide.Right, DrawerEnd.End);
        Assert.Equal(3, drawers.Right.Groups.Count);
        var middle = drawers.Right.Groups[1];
        var shares = drawers.Right.Groups.Select(group => group.Share).ToArray();

        drawers.MovePanel(CorePanels.Instruction, drawers.Right.Groups[0]);
        drawers.MovePanel(CorePanels.TechTree, drawers.Right.Groups[0]);
        drawers.MovePanel(CorePanels.Editor, drawers.Right.Groups[0]);
        drawers.MovePanel(CorePanels.Calculator, drawers.Right.Groups[0]);
        drawers.MovePanel(CorePanels.OpcodeSheet, drawers.Right.Groups[0]);

        Assert.Equal(2, drawers.Right.Groups.Count);
        Assert.DoesNotContain(middle, drawers.Right.Groups);
        Assert.Equal(1, drawers.Right.Groups.Sum(group => group.Share), 6);
        Assert.Equal(shares[0] + shares[1] / 2, drawers.Right.Groups[0].Share, 6);
        Assert.Equal(shares[2] + shares[1] / 2, drawers.Right.Groups[1].Share, 6);
    }

    [Fact]
    public void The_only_group_of_a_drawer_stays_when_it_loses_its_last_tab()
    {
        var drawers = AllCorePanelsShown();

        drawers.MovePanel(CorePanels.Console, DrawerSide.Left);

        Assert.Single(drawers.Bottom.Groups);
        Assert.Empty(drawers.Bottom.Tabs);
    }

    [Fact]
    public void A_group_cannot_be_made_where_one_would_go_under_the_minimum_size()
    {
        var drawers = AllCorePanelsShown();
        drawers.Left.Length = 2 * DrawerLayout.MinimumSize - 1;

        Assert.False(drawers.CanMovePanel(CorePanels.Instruction, DrawerSide.Left, DrawerEnd.Start));
        Assert.False(drawers.MovePanel(CorePanels.Instruction, DrawerSide.Left, DrawerEnd.End));
        Assert.Single(drawers.Left.Groups);
        Assert.Contains(drawers.Right.Tabs, tab => tab.Id == CorePanels.Instruction);

        drawers.Left.Length = 2 * DrawerLayout.MinimumSize;

        Assert.True(drawers.CanMovePanel(CorePanels.Instruction, DrawerSide.Left, DrawerEnd.End));
        Assert.True(drawers.MovePanel(CorePanels.Instruction, DrawerSide.Left, DrawerEnd.End));
        Assert.False(drawers.CanMovePanel(CorePanels.TechTree, DrawerSide.Left, DrawerEnd.End));
    }

    [Fact]
    public void A_layout_split_by_the_player_survives_a_round_trip_through_json()
    {
        var drawers = AllCorePanelsShown();
        drawers.MovePanel(CorePanels.Instruction, DrawerSide.Right, DrawerEnd.Start);
        drawers.MovePanel(CorePanels.Console, DrawerSide.Top, DrawerEnd.End);
        drawers.MovePanel(CorePanels.TechTree, drawers.Right.Groups[0]);
        drawers.OpenPanel(CorePanels.Editor);

        var json = JsonSerializer.Serialize(drawers.ToLayout());
        var reloaded = AllCorePanelsShown(JsonSerializer.Deserialize<DrawerLayout>(json));

        Assert.Equal(GroupIds(drawers.Right), GroupIds(reloaded.Right));
        Assert.Equal(GroupIds(drawers.Top), GroupIds(reloaded.Top));
        Assert.Equal(2, reloaded.Right.Groups.Count);
        Assert.Equal(drawers.Right.Groups.Select(group => group.Share), reloaded.Right.Groups.Select(group => group.Share));
        Assert.Equal(drawers.Right.Groups.Select(group => group.ActiveTab?.Id), reloaded.Right.Groups.Select(group => group.ActiveTab?.Id));
    }

    private static string Describe(DrawerState state) =>
        $"{state.Side}: {string.Join(",", state.Groups[0].Panels)} active {state.Groups[0].ActivePanel} open {state.IsOpen} size {state.Size}";
}
