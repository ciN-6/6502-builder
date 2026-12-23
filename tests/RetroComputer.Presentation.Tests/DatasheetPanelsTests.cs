using RetroComputer.Game.Drawers;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

/// <summary>One Datasheet panel for each part, in the drawers: where it appears, closing it, keeping it with the career, its Zoom.</summary>
public sealed class DatasheetPanelsTests
{
    private const string A = "core.a", B = "core.b", C = "core.c";

    private readonly Localizer _localizer = new();

    private static readonly DynamicPanels Dynamic = new(
        id => CorePanels.PartOfDatasheet(id) is { } part && part != "gone.part"
            ? new PanelDefinition(id, "core.part." + part, DrawerSide.Right, CorePanels.DatasheetZoom)
            : null,
        id => "content of " + id);

    private DrawersViewModel Drawers(DrawerLayout? layout = null, PanelZooms? zooms = null)
    {
        var drawers = new DrawersViewModel(_localizer, CorePanels.All, layout, zooms, Dynamic);
        drawers.MakeAvailable(CorePanels.Instruction);
        drawers.MakeAvailable(CorePanels.TechTree);
        return drawers;
    }

    private static string[] TabIds(TabGroupViewModel group) => [.. group.Tabs.Select(tab => tab.Id)];

    [Fact]
    public void A_Datasheet_opens_as_a_tab_named_after_its_part_in_the_default_drawer_which_opens_on_it()
    {
        var drawers = Drawers();
        drawers.Right.IsOpen = false;

        drawers.OpenDatasheet(A);

        var tab = drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.DatasheetOf(A));
        Assert.Equal("core.part.core.a", tab.Title.Message.Key);
        Assert.Equal("content of " + CorePanels.DatasheetOf(A), tab.Content);
        Assert.True(drawers.Right.IsOpen);
        Assert.Equal(tab, drawers.Right.ActiveTab);
        Assert.Equal(tab, drawers.ActivePanel);
        Assert.Equal([A], drawers.OpenDatasheets);
    }

    [Fact]
    public void A_part_has_one_panel_at_most_and_opening_it_again_highlights_it()
    {
        var drawers = Drawers();
        drawers.OpenDatasheet(A);
        drawers.OpenDatasheet(B);
        Assert.Equal(CorePanels.DatasheetOf(B), drawers.Right.ActiveTab?.Id);
        drawers.Right.IsOpen = false;

        drawers.OpenDatasheet(A);

        Assert.Equal(1, drawers.Right.Tabs.Count(tab => tab.Id == CorePanels.DatasheetOf(A)));
        var tab = drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.DatasheetOf(A));
        Assert.Equal(1, tab.BlinkCount);
        Assert.True(drawers.Right.IsOpen);
        Assert.Equal(tab, drawers.ActivePanel);
        Assert.Equal([A, B], drawers.OpenDatasheets.Order());
    }

    [Fact]
    public void A_new_panel_goes_to_the_tab_group_of_the_last_Datasheet_used()
    {
        var drawers = Drawers();
        drawers.OpenDatasheet(A);
        drawers.MovePanel(CorePanels.DatasheetOf(A), DrawerSide.Right, DrawerEnd.End);
        Assert.Equal(2, drawers.Right.Groups.Count);

        drawers.OpenDatasheet(B);

        Assert.Equal([CorePanels.DatasheetOf(A), CorePanels.DatasheetOf(B)], TabIds(drawers.Right.Groups[1]));
        Assert.DoesNotContain(drawers.Right.Groups[0].Tabs, tab => tab.Id == CorePanels.DatasheetOf(B));
    }

    [Fact]
    public void The_last_Datasheet_used_is_the_one_the_player_last_selected()
    {
        var drawers = Drawers();
        drawers.OpenDatasheet(A);
        drawers.OpenDatasheet(B);
        drawers.MovePanel(CorePanels.DatasheetOf(A), DrawerSide.Right, DrawerEnd.End);
        drawers.OpenDatasheet(B);
        drawers.Right.Groups[0].Tabs.Single(tab => tab.Id == CorePanels.DatasheetOf(B));
        drawers.MovePanel(CorePanels.DatasheetOf(B), DrawerSide.Right, DrawerEnd.Start);
        Assert.Equal(3, drawers.Right.Groups.Count);

        drawers.Activate(CorePanels.DatasheetOf(A));
        drawers.OpenDatasheet(C);

        Assert.Contains(CorePanels.DatasheetOf(C), TabIds(drawers.Right.Groups[2]));
    }

    [Fact]
    public void With_no_Datasheet_used_yet_a_new_panel_goes_to_the_first_group_of_the_default_drawer()
    {
        var drawers = Drawers();
        drawers.MovePanel(CorePanels.Instruction, DrawerSide.Right, DrawerEnd.End);

        drawers.OpenDatasheet(A);

        Assert.Contains(CorePanels.DatasheetOf(A), TabIds(drawers.Right.Groups[0]));
    }

    [Fact]
    public void A_Datasheet_closes_from_its_tab_and_is_neither_kept_nor_listed_as_a_closed_panel()
    {
        var drawers = Drawers();
        drawers.OpenDatasheet(A);
        var changes = 0;
        drawers.LayoutChanged += (_, _) => changes++;

        drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.DatasheetOf(A)).CloseCommand.Execute(null);

        Assert.DoesNotContain(drawers.Right.Tabs, tab => tab.Id == CorePanels.DatasheetOf(A));
        Assert.Empty(drawers.OpenDatasheets);
        Assert.Empty(drawers.ClosedPanels);
        Assert.DoesNotContain(CorePanels.DatasheetOf(A), drawers.ToLayout().Drawers.SelectMany(drawer => drawer.Groups).SelectMany(group => group.Panels));
        Assert.True(changes > 0);
    }

    [Fact]
    public void A_closed_Datasheet_opens_again_like_a_new_one_in_the_group_of_the_last_one_used()
    {
        var drawers = Drawers();
        drawers.OpenDatasheet(A);
        drawers.OpenDatasheet(B);
        drawers.MovePanel(CorePanels.DatasheetOf(B), DrawerSide.Right, DrawerEnd.End);
        drawers.ClosePanel(CorePanels.DatasheetOf(A));

        drawers.OpenDatasheet(A);

        Assert.Equal([CorePanels.DatasheetOf(B), CorePanels.DatasheetOf(A)], TabIds(drawers.Right.Groups[1]));
    }

    [Fact]
    public void The_Datasheets_open_and_their_place_come_back_with_the_career_and_a_part_whose_mod_vanished_is_ignored()
    {
        var first = Drawers();
        first.OpenDatasheet(A);
        first.OpenDatasheet(B);
        first.MovePanel(CorePanels.DatasheetOf(B), DrawerSide.Right, DrawerEnd.End);
        var saved = first.ToLayout();
        var withGone = saved with
        {
            Drawers = [.. saved.Drawers.Select(drawer => drawer.Side != DrawerSide.Right ? drawer : drawer with
            {
                Groups = [.. drawer.Groups.Select((group, index) => index == 0 ? group with { Panels = [.. group.Panels, CorePanels.DatasheetOf("gone.part")] } : group)],
            })],
        };

        var again = Drawers(withGone);

        Assert.Equal([A, B], again.OpenDatasheets.Order());
        Assert.Contains(CorePanels.DatasheetOf(A), TabIds(again.Right.Groups[0]));
        Assert.Equal([CorePanels.DatasheetOf(B)], TabIds(again.Right.Groups[1]));
        Assert.Equal("content of " + CorePanels.DatasheetOf(B), again.Right.Groups[1].Tabs.Single().Content);
        Assert.DoesNotContain(CorePanels.DatasheetOf("gone.part"), again.ToLayout().Drawers.SelectMany(drawer => drawer.Groups).SelectMany(group => group.Panels));
    }

    [Fact]
    public void Rearranged_after_a_saved_career_shows_the_Datasheets_the_layout_holds()
    {
        var first = Drawers();
        first.OpenDatasheet(A);
        var layout = first.ToLayout();
        var fresh = Drawers();

        var rearranged = fresh.Rearranged(layout);

        Assert.Equal([A], rearranged.OpenDatasheets);
    }

    [Fact]
    public void The_Datasheets_share_one_Zoom_that_no_other_panel_has()
    {
        var zooms = new PanelZooms();
        var drawers = Drawers(zooms: zooms);
        drawers.OpenDatasheet(A);
        drawers.OpenDatasheet(B);
        var a = drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.DatasheetOf(A));
        var b = drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.DatasheetOf(B));

        a.ZoomIn();

        Assert.Equal(b.Zoom, a.Zoom);
        Assert.NotEqual(Zoom.Default, b.Zoom);
        Assert.Equal(Zoom.Default, drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.Instruction).Zoom);
        Assert.Equal(a.Zoom, zooms.Get(CorePanels.DatasheetZoom));
    }

    [Fact]
    public void The_View_menu_does_not_list_the_Datasheets()
    {
        var drawers = Drawers();
        drawers.OpenDatasheet(A);

        Assert.DoesNotContain(drawers.ViewMenu, item => item.Id.StartsWith(CorePanels.DatasheetPrefix, StringComparison.Ordinal));
        Assert.Equal(2, drawers.ViewMenu.Count);
    }

    [Fact]
    public void The_drawers_say_when_the_Datasheets_open_change()
    {
        var drawers = Drawers();
        var told = 0;
        drawers.DatasheetsChanged += (_, _) => told++;

        drawers.OpenDatasheet(A);
        Assert.Equal(1, told);
        drawers.ClosePanel(CorePanels.DatasheetOf(A));
        Assert.Equal(2, told);
    }
}
