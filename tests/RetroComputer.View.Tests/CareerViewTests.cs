using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The career screen's drawers driven with the mouse, with no display.</summary>
public sealed class CareerViewTests
{
    private static (MainWindow Window, CareerViewModel Career) OpenCareer()
    {
        var window = OpenMainWindow();
        Click(window, Find<Button>(window, "NewCareerButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !window.GetVisualDescendants().OfType<MainMenuView>().Any());
        var career = (CareerViewModel)window.GetVisualDescendants().OfType<CareerView>().Single().DataContext!;
        Render();
        return (window, career);
    }

    /// <summary>The tab of panel <paramref name="id"/> inside <paramref name="drawer"/>, if it is there.</summary>
    private static Control? Tab(DrawerView drawer, string id) =>
        drawer.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control.Classes.Contains("tab") && control.DataContext is PanelViewModel panel && panel.Id == id);

    [AvaloniaFact]
    public void Dragging_the_Tech_tab_from_the_right_drawer_to_the_left_one_moves_it_there()
    {
        var (window, career) = OpenCareer();
        var left = Find<DrawerView>(window, "LeftDrawer");
        var right = Find<DrawerView>(window, "RightDrawer");
        var tech = Tab(right, CorePanels.Instruction) ?? throw new InvalidOperationException("No Tech tab in the right drawer.");

        Drag(window, Centre(window, tech), Centre(window, left));
        Render();

        Assert.Contains(career.Drawers.Left.Tabs, tab => tab.Id == CorePanels.Instruction);
        Assert.Equal(CorePanels.Instruction, career.Drawers.Left.ActiveTab?.Id);
        Assert.NotNull(Tab(left, CorePanels.Instruction));
        Assert.Null(Tab(right, CorePanels.Instruction));
        Assert.Equal(CorePanels.TechTree, career.Drawers.Right.ActiveTab?.Id);

        CurrentApp.Localizer.AddTable("en", """
            { "core.test.tech.bus-monitor": "Bus monitor", "core.test.refused": "Switch the power off first" }
            """);
        career.OnTechUnlocked(new TechUnlocked("core.bus-monitor", "core.test.tech.bus-monitor"));
        career.OnCommandRefused(new Message("core.test.refused"));
        Render();
        Screenshots.Save(window, "career-tech-dragged-left.png");
    }

    [AvaloniaFact]
    public void A_click_on_a_tab_that_does_not_move_selects_it()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");

        Click(window, Tab(right, CorePanels.TechTree)!);

        Assert.Equal(CorePanels.TechTree, career.Drawers.Right.ActiveTab?.Id);
        Assert.True(career.Drawers.Right.IsOpen);
    }

    [AvaloniaFact]
    public void The_toggle_in_the_top_bar_folds_a_drawer_to_its_tabs()
    {
        var (window, career) = OpenCareer();
        var left = Find<DrawerView>(window, "LeftDrawer");
        var openWidth = left.Bounds.Width;

        Click(window, Find<ToggleButton>(window, "LeftDrawerToggle"));
        Render();

        Assert.False(career.Drawers.Left.IsOpen);
        Assert.True(left.Bounds.Width < openWidth / 4, $"The folded drawer is {left.Bounds.Width} wide, {openWidth} open.");
        Assert.NotNull(Tab(left, CorePanels.Inventory));
        Screenshots.Save(window, "career-left-drawer-folded.png");

        Click(window, Find<ToggleButton>(window, "LeftDrawerToggle"));
        Render();
        Assert.Equal(openWidth, left.Bounds.Width);
    }

    [AvaloniaFact]
    public void Dragging_a_drawer_by_its_inner_edge_resizes_it()
    {
        var (window, career) = OpenCareer();
        var grip = Find<Control>(Find<DrawerView>(window, "LeftDrawer"), "Grip");
        var before = career.Drawers.Left.Size;

        var from = Centre(window, grip);
        Drag(window, from, from + new Vector(60, 0));

        Assert.Equal(before + 60, career.Drawers.Left.Size, precision: 0);
    }

    [AvaloniaFact]
    public void Every_panel_shown_has_its_tab_in_the_default_arrangement()
    {
        var (window, career) = OpenCareer();
        foreach (var panel in CorePanels.All)
            career.Drawers.ShowPanel(panel.Id);
        career.Drawers.Top.IsOpen = true;
        Render();

        Assert.NotNull(Tab(Find<DrawerView>(window, "BottomDrawer"), CorePanels.Console));
        Assert.NotNull(Tab(Find<DrawerView>(window, "TopDrawer"), CorePanels.ProgrammerFace));
        Screenshots.Save(window, "career-every-panel.png");
    }
}
