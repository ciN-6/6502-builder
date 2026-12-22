using RetroComputer.Game.Drawers;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

/// <summary>The active panel: the panel the player last clicked or typed in, which the shortcuts of a panel act on.</summary>
public sealed class ActivePanelTests
{
    private static DrawersViewModel AllCorePanelsShown()
    {
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All);
        foreach (var panel in CorePanels.All)
            drawers.ShowPanel(panel.Id);
        return drawers;
    }

    [Fact]
    public void No_panel_is_active_until_the_player_clicks_one()
    {
        Assert.Null(AllCorePanelsShown().ActivePanel);
    }

    [Fact]
    public void The_panel_last_activated_is_the_active_one_and_activating_none_clears_it()
    {
        var drawers = AllCorePanelsShown();

        drawers.Activate(CorePanels.Inventory);
        Assert.Equal(CorePanels.Inventory, drawers.ActivePanel?.Id);

        drawers.Activate(CorePanels.Console);
        Assert.Equal(CorePanels.Console, drawers.ActivePanel?.Id);

        drawers.Activate(null);
        Assert.Null(drawers.ActivePanel);
    }

    [Fact]
    public void A_panel_whose_tab_is_no_longer_shown_is_no_longer_active()
    {
        var drawers = AllCorePanelsShown();
        drawers.Activate(CorePanels.Inventory);

        drawers.OpenPanel(CorePanels.Shop);
        Assert.Null(drawers.ActivePanel);

        drawers.OpenPanel(CorePanels.Inventory);
        Assert.Equal(CorePanels.Inventory, drawers.ActivePanel?.Id);

        drawers.Left.IsOpen = false;
        Assert.Null(drawers.ActivePanel);

        drawers.Left.IsOpen = true;
        drawers.HidePanel(CorePanels.Inventory);
        Assert.Null(drawers.ActivePanel);
    }

    [Fact]
    public void The_active_panel_is_not_part_of_the_layout_that_is_saved()
    {
        var drawers = AllCorePanelsShown();
        var before = System.Text.Json.JsonSerializer.Serialize(drawers.ToLayout());

        drawers.Activate(CorePanels.Shop);

        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(drawers.ToLayout()));
    }
}
