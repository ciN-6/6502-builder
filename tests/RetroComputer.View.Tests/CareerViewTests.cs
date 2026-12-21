using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using RetroComputer.Game.Drawers;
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
    public void Dragging_the_handle_between_two_groups_grows_one_and_shrinks_the_other()
    {
        var (window, career) = OpenCareer();
        career.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);
        Render();
        var left = Find<DrawerView>(window, "LeftDrawer");
        var (first, second) = (career.Drawers.Left.Groups[0], career.Drawers.Left.Groups[1]);
        var handle = left.GetVisualDescendants().OfType<Control>()
            .Single(control => control.Classes.Contains("group-handle") && control.DataContext == second);
        var firstHeight = Group(left, first).Bounds.Height;
        var secondHeight = Group(left, second).Bounds.Height;
        var sharesBefore = first.Share + second.Share;

        var from = Centre(window, handle);
        Drag(window, from, from + new Vector(0, 40));
        Render();

        Assert.Equal(firstHeight + 40, Group(left, first).Bounds.Height, precision: 0);
        Assert.Equal(secondHeight - 40, Group(left, second).Bounds.Height, precision: 0);
        Assert.Equal(sharesBefore, first.Share + second.Share, 6);

        Drag(window, Centre(window, handle), Centre(window, handle) + new Vector(0, 5000));
        Render();

        Assert.True(Group(left, second).Bounds.Height >= DrawerLayout.MinimumSize - 1);
    }

    private static Control Group(DrawerView drawer, TabGroupViewModel group) =>
        drawer.GetVisualDescendants().OfType<GroupsPanel>().Single().Children[((DrawerViewModel)drawer.DataContext!).Groups.IndexOf(group)];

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

    private static Border Zone(DrawerView drawer, DrawerEnd end) =>
        Find<Border>(drawer, end == DrawerEnd.Start ? "StartDropZone" : "EndDropZone");

    private static bool IsLit(Border zone) => zone.Classes.Any(name => name == "lit");

    /// <summary>Presses on <paramref name="from"/>, moves to <paramref name="to"/> and stays there, the button held.</summary>
    private static void DragTo(Window window, Point from, Point to)
    {
        window.MouseDown(from, MouseButton.Left);
        for (var step = 1; step <= 10; step++)
        {
            window.MouseMove(from + (to - from) * (step / 10.0), RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaTheory]
    [InlineData("LeftDrawer", "RightDrawer", CorePanels.Instruction, DrawerEnd.Start)]
    [InlineData("LeftDrawer", "RightDrawer", CorePanels.Instruction, DrawerEnd.End)]
    [InlineData("RightDrawer", "LeftDrawer", CorePanels.Inventory, DrawerEnd.Start)]
    [InlineData("RightDrawer", "LeftDrawer", CorePanels.Inventory, DrawerEnd.End)]
    public void Dragging_a_tab_onto_an_end_of_an_open_drawer_makes_a_group_there(string name, string from, string panel, DrawerEnd end)
    {
        var (window, career) = OpenCareer();
        var drawer = Find<DrawerView>(window, name);
        var model = (DrawerViewModel)drawer.DataContext!;
        var tech = Tab(Find<DrawerView>(window, from), panel)!;
        var zone = Zone(drawer, end);
        Assert.False(IsLit(zone));

        DragTo(window, Centre(window, tech), Centre(window, zone));

        Assert.True(IsLit(zone));
        Assert.True(IsLit(Zone(drawer, end == DrawerEnd.Start ? DrawerEnd.End : DrawerEnd.Start)));
        window.MouseUp(Centre(window, zone), MouseButton.Left);
        Render();

        Assert.False(IsLit(zone));
        Assert.Equal(2, model.Groups.Count);
        var created = model.Groups[end == DrawerEnd.Start ? 0 : 1];
        Assert.Equal([panel], created.Tabs.Select(tab => tab.Id));
        Assert.NotNull(Tab(drawer, panel));
        Assert.Null(Tab(Find<DrawerView>(window, from), panel));
    }

    [AvaloniaFact]
    public void Dragging_a_tab_onto_the_tab_bar_of_a_group_adds_it_to_that_group_and_shows_it()
    {
        var (window, career) = OpenCareer();
        career.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);
        Render();
        var left = Find<DrawerView>(window, "LeftDrawer");
        var second = career.Drawers.Left.Groups[1];
        var bar = left.GetVisualDescendants().OfType<Control>()
            .Single(control => control.Classes.Contains("tab-bar") && control.DataContext == second);
        var tech = Tab(Find<DrawerView>(window, "RightDrawer"), CorePanels.Instruction)!;

        Drag(window, Centre(window, tech), Centre(window, bar));
        Render();

        Assert.Equal(2, career.Drawers.Left.Groups.Count);
        Assert.Equal([CorePanels.Shop, CorePanels.Instruction], second.Tabs.Select(tab => tab.Id));
        Assert.Equal(CorePanels.Instruction, second.ActiveTab?.Id);
        Assert.Equal([CorePanels.Inventory], career.Drawers.Left.Groups[0].Tabs.Select(tab => tab.Id));
    }

    [AvaloniaFact]
    public void A_folded_drawer_shows_one_strip_with_the_tabs_of_all_its_groups_and_a_separator_between_them()
    {
        var (window, career) = OpenCareer();
        career.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);
        career.Drawers.Left.IsOpen = false;
        Render();
        var left = Find<DrawerView>(window, "LeftDrawer");

        Assert.False(career.Drawers.Left.IsExpanded);
        Assert.NotNull(Tab(left, CorePanels.Inventory));
        Assert.NotNull(Tab(left, CorePanels.Shop));
        var separators = left.GetVisualDescendants().OfType<Border>()
            .Where(border => border.Classes.Contains("group-separator") && border.IsEffectivelyVisible)
            .ToList();
        Assert.Single(separators);
        var inventory = Centre(window, Tab(left, CorePanels.Inventory)!);
        var separator = Centre(window, separators[0]);
        var shop = Centre(window, Tab(left, CorePanels.Shop)!);
        var onX = Math.Abs(shop.X - inventory.X) > Math.Abs(shop.Y - inventory.Y);
        var (from, at, to) = onX ? (inventory.X, separator.X, shop.X) : (inventory.Y, separator.Y, shop.Y);
        Assert.InRange(at, Math.Min(from, to), Math.Max(from, to));
    }

    [AvaloniaFact]
    public void Clicking_the_active_tab_of_the_second_group_folds_the_drawer_and_a_tab_of_the_strip_reopens_it()
    {
        var (window, career) = OpenCareer();
        career.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);
        Render();
        var left = Find<DrawerView>(window, "LeftDrawer");

        Click(window, Tab(left, CorePanels.Shop)!);
        Render();
        Assert.False(career.Drawers.Left.IsExpanded);

        Click(window, Tab(left, CorePanels.Inventory)!);
        Render();
        Assert.True(career.Drawers.Left.IsExpanded);
        Assert.Equal(CorePanels.Inventory, career.Drawers.Left.Groups[0].ActiveTab?.Id);
        Assert.Equal(CorePanels.Shop, career.Drawers.Left.Groups[1].ActiveTab?.Id);
    }

    [AvaloniaFact]
    public void The_drop_zones_stay_dark_when_a_group_would_go_under_the_minimum_size()
    {
        var (window, career) = OpenCareer();
        var drawers = career.Drawers;
        foreach (var id in new[] { CorePanels.Console, CorePanels.ArduinoMegaFace, CorePanels.ProgrammerFace, CorePanels.Shop, CorePanels.Editor })
        {
            if (!drawers.MovePanel(id, DrawerSide.Left, DrawerEnd.End))
                break;
            Render();
        }

        var left = Find<DrawerView>(window, "LeftDrawer");
        Assert.False(drawers.CanMovePanel(CorePanels.TechTree, DrawerSide.Left, DrawerEnd.End));
        var groups = drawers.Left.Groups.Count;
        var tech = Tab(Find<DrawerView>(window, "RightDrawer"), CorePanels.TechTree)!;

        DragTo(window, Centre(window, tech), Centre(window, Zone(left, DrawerEnd.End)));

        Assert.False(IsLit(Zone(left, DrawerEnd.Start)));
        Assert.False(IsLit(Zone(left, DrawerEnd.End)));
        window.MouseUp(Centre(window, Zone(left, DrawerEnd.End)), MouseButton.Left);
        Render();
        Assert.Equal(groups, drawers.Left.Groups.Count);
    }
}
