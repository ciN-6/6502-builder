using RetroComputer.Game.Drawers;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Zoom of each panel: its steps, its bounds, who keeps it, and what it never changes.</summary>
public sealed class ZoomTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static DrawersViewModel Shown(PanelZooms? zooms = null, DrawerLayout? layout = null)
    {
        var drawers = new DrawersViewModel(new Localizer(), CorePanels.All, layout, zooms);
        foreach (var panel in CorePanels.All)
            drawers.ShowPanel(panel.Id);
        return drawers;
    }

    private static PanelViewModel Panel(DrawersViewModel drawers, string id) =>
        drawers.All.SelectMany(drawer => drawer.Tabs).Single(tab => tab.Id == id);

    [Fact]
    public void The_arithmetic_steps_by_ten_between_fifty_and_two_hundred()
    {
        Assert.Equal(110, Zoom.In(100));
        Assert.Equal(90, Zoom.Out(100));
        Assert.Equal(200, Zoom.In(200));
        Assert.Equal(50, Zoom.Out(50));
        Assert.Equal(50, Zoom.Clamp(-3));
        Assert.Equal(200, Zoom.Clamp(900));
        Assert.Equal(1.5, Zoom.Scale(150));
    }

    [Fact]
    public void A_panel_starts_at_a_hundred_percent_and_zooms_in_and_out_within_its_bounds()
    {
        var panel = Panel(Shown(), CorePanels.Inventory);
        Assert.Equal(100, panel.Zoom);
        Assert.Equal(1.0, panel.ZoomScale);

        panel.ZoomIn();
        Assert.Equal(110, panel.Zoom);
        Assert.Equal("110%", panel.ZoomText);

        for (var i = 0; i < 20; i++)
            panel.ZoomIn();
        Assert.Equal(200, panel.Zoom);

        for (var i = 0; i < 30; i++)
            panel.ZoomOut();
        Assert.Equal(50, panel.Zoom);
        Assert.Equal(0.5, panel.ZoomScale);

        panel.ResetZoom();
        Assert.Equal(100, panel.Zoom);
    }

    [Fact]
    public void Each_panel_has_its_own_zoom_and_it_is_announced()
    {
        var drawers = Shown();
        var inventory = Panel(drawers, CorePanels.Inventory);
        var shop = Panel(drawers, CorePanels.Shop);
        var changed = new List<string?>();
        inventory.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        inventory.ZoomInCommand.Execute(null);

        Assert.Equal(110, inventory.Zoom);
        Assert.Equal(100, shop.Zoom);
        Assert.Contains(nameof(PanelViewModel.Zoom), changed);
        Assert.Contains(nameof(PanelViewModel.ZoomScale), changed);
    }

    [Fact]
    public void The_zoom_follows_a_panel_moved_to_another_drawer_without_changing_the_drawer_size()
    {
        var drawers = Shown();
        Panel(drawers, CorePanels.Inventory).ZoomIn();
        var before = drawers.ToLayout().Drawers.Select(state => state.Size).ToList();

        drawers.MovePanel(CorePanels.Inventory, DrawerSide.Bottom);

        Assert.Equal(110, Panel(drawers, CorePanels.Inventory).Zoom);
        Assert.Contains(drawers.Bottom.Tabs, tab => tab.Id == CorePanels.Inventory);
        Assert.Equal(before, drawers.ToLayout().Drawers.Select(state => state.Size).ToList());
    }

    [Fact]
    public void The_zoom_survives_a_rearranged_set_of_drawers()
    {
        var zooms = new PanelZooms();
        var drawers = Shown(zooms);
        Panel(drawers, CorePanels.Shop).ZoomOut();

        var rearranged = drawers.Rearranged(drawers.ToLayout());

        Assert.Equal(90, Panel(rearranged, CorePanels.Shop).Zoom);
        Panel(rearranged, CorePanels.Shop).ZoomOut();
        Assert.Equal(80, Panel(drawers, CorePanels.Shop).Zoom);
    }

    [Fact]
    public void The_store_keeps_ids_it_does_not_know_and_clamps_nonsense()
    {
        var zooms = new PanelZooms(new Dictionary<string, int> { ["mod.gone"] = 70, ["core.shop"] = 5000 });

        Assert.Equal(70, zooms.Get("mod.gone"));
        Assert.Equal(200, zooms.Get("core.shop"));
        Assert.Equal(100, zooms.Get("never.set"));

        zooms.Set(CorePanels.Inventory, 130);
        Assert.Equal(70, zooms.ToDictionary()["mod.gone"]);
        Assert.Equal(130, zooms.ToDictionary()[CorePanels.Inventory]);
    }

    [Fact]
    public void A_tab_group_zooms_its_active_tab_and_follows_the_tab_chosen()
    {
        var drawers = Shown();
        var group = drawers.Left.Groups[0];
        Assert.Equal(CorePanels.Inventory, group.ActiveTab?.Id);
        var changed = new List<string?>();
        group.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        group.ZoomInCommand.Execute(null);
        Assert.Equal(110, group.ActiveZoom);
        Assert.Equal("110%", group.ActiveZoomText);
        Assert.Contains(nameof(TabGroupViewModel.ActiveZoomText), changed);

        changed.Clear();
        drawers.OpenPanel(CorePanels.Shop);
        Assert.Equal(100, group.ActiveZoom);
        Assert.Contains(nameof(TabGroupViewModel.ActiveZoomText), changed);

        group.ZoomOutCommand.Execute(null);
        Assert.Equal(90, group.ActiveZoom);
        Assert.Equal(110, Panel(drawers, CorePanels.Inventory).Zoom);

        group.ResetZoomCommand.Execute(null);
        Assert.Equal(100, Panel(drawers, CorePanels.Shop).Zoom);
    }

    [Fact]
    public void A_zoom_changed_in_a_career_is_saved_in_the_settings_and_kept_beside_the_language()
    {
        var data = new DataFolder(_folder.Path);
        data.SaveSettings(new GameSettings("fr", 5, new Dictionary<string, int> { ["mod.gone"] = 60 }));
        var shell = new ShellViewModel(new Localizer(), quit: () => { }, data: data);
        ((MainMenuViewModel)shell.CurrentScreen).NewCareerCommand.Execute(null);
        var career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);
        career.Drawers.ShowPanel(CorePanels.Inventory);

        Panel(career.Drawers, CorePanels.Inventory).ZoomIn();

        var saved = data.LoadSettings();
        Assert.Equal("fr", saved.Language);
        Assert.Equal(5, saved.SaveIntervalMinutes);
        Assert.Equal(110, saved.PanelZooms[CorePanels.Inventory]);
        Assert.Equal(60, saved.PanelZooms["mod.gone"]);

        // A new game on the same data folder starts from the saved zoom.
        var again = new ShellViewModel(new Localizer(), quit: () => { }, data: data);
        ((MainMenuViewModel)again.CurrentScreen).NewCareerCommand.Execute(null);
        var second = Assert.IsType<CareerViewModel>(again.CurrentScreen);
        Assert.Equal(110, Panel(second.Drawers, CorePanels.Inventory).Zoom);
    }

    [Fact]
    public void Without_a_data_folder_the_zoom_works_and_nothing_is_saved()
    {
        var shell = new ShellViewModel(new Localizer(), quit: () => { });
        ((MainMenuViewModel)shell.CurrentScreen).NewCareerCommand.Execute(null);
        var career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);

        Panel(career.Drawers, CorePanels.Inventory).ZoomIn();

        Assert.Equal(110, Panel(career.Drawers, CorePanels.Inventory).Zoom);
    }
}
