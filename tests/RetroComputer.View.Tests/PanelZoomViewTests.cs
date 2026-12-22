using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Drawers;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Zoom of a panel on screen: the wheel, the keys and the control in the tab strip, with no display.</summary>
public sealed class PanelZoomViewTests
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

    private static Control Host(DrawerView drawer) => drawer.GetVisualDescendants().OfType<ZoomHost>().First(host => host.IsEffectivelyVisible);

    private static Control Tab(DrawerView drawer, string id) =>
        drawer.GetVisualDescendants().OfType<Control>()
            .First(control => control.Classes.Contains("tab") && control.DataContext is PanelViewModel panel && panel.Id == id);

    private static Button StripButton(DrawerView drawer, string name) =>
        drawer.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains(name) && button.IsEffectivelyVisible);

    private static void Wheel(MainWindow window, Control over, double delta, RawInputModifiers modifiers)
    {
        window.MouseWheel(Centre(window, over), new Vector(0, delta), modifiers);
        Render();
    }

    private static void Press(MainWindow window, Key key, PhysicalKey physical, RawInputModifiers modifiers = RawInputModifiers.Control)
    {
        window.KeyPress(key, modifiers, physical, null);
        window.KeyRelease(key, modifiers, physical, null);
        Render();
    }

    private static PanelViewModel Active(DrawerViewModel drawer) => drawer.ActiveTab!;

    [AvaloniaFact]
    public void Ctrl_wheel_over_a_panel_zooms_it_one_step_per_notch_and_leaves_the_workbench_zoom()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");
        var panel = Active(career.Drawers.Right);
        var workbench = career.Workbench.Zoom;

        Wheel(window, Host(right), 1, RawInputModifiers.Control);
        var once = panel.Zoom;
        Assert.True(once > 100);
        Wheel(window, Host(right), 1, RawInputModifiers.Control);
        Assert.True(panel.Zoom > once);
        Wheel(window, Host(right), -1, RawInputModifiers.Control);
        Assert.Equal(once, panel.Zoom);
        Assert.Equal(workbench, career.Workbench.Zoom);
    }

    [AvaloniaFact]
    public void A_plain_wheel_over_a_panel_does_not_zoom_it()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");

        Wheel(window, Host(right), 1, RawInputModifiers.None);

        Assert.Equal(100, Active(career.Drawers.Right).Zoom);
    }

    [AvaloniaFact]
    public void The_workbench_still_zooms_with_its_wheel()
    {
        var (window, career) = OpenCareer();
        var view = window.GetVisualDescendants().OfType<RetroComputer.View.Workbenches.WorkbenchView>().Single();
        var before = career.Workbench.Zoom;

        Wheel(window, view, 1, RawInputModifiers.None);

        Assert.NotEqual(before, career.Workbench.Zoom);
    }

    [AvaloniaFact]
    public void Ctrl_plus_minus_and_zero_act_on_the_panel_that_has_the_focus_only()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");
        var left = Find<DrawerView>(window, "LeftDrawer");
        var focused = Active(career.Drawers.Right);
        var other = Active(career.Drawers.Left);

        // Focus inside the right panel.
        var inside = Host(right).GetVisualDescendants().OfType<InputElement>().FirstOrDefault(element => element.Focusable && element.IsEffectivelyVisible)
            ?? Host(right);
        inside.Focus();
        Render();

        Press(window, Key.OemPlus, PhysicalKey.Equal);
        var zoomed = focused.Zoom;
        Assert.True(zoomed > 100);
        Press(window, Key.Add, PhysicalKey.NumPadAdd);
        Assert.True(focused.Zoom > zoomed);
        Press(window, Key.OemMinus, PhysicalKey.Minus);
        Press(window, Key.Subtract, PhysicalKey.NumPadSubtract);
        Assert.Equal(100, focused.Zoom);
        Press(window, Key.OemPlus, PhysicalKey.Equal);
        Press(window, Key.D0, PhysicalKey.Digit0);
        Assert.Equal(100, focused.Zoom);
        Press(window, Key.OemPlus, PhysicalKey.Equal);
        Press(window, Key.NumPad0, PhysicalKey.NumPad0);
        Assert.Equal(100, focused.Zoom);

        Assert.Equal(100, other.Zoom);
        Assert.NotNull(left);
    }

    [AvaloniaFact]
    public void Without_focus_in_a_panel_the_zoom_keys_touch_no_panel()
    {
        var (window, career) = OpenCareer();
        window.Focus();
        Render();

        Press(window, Key.OemPlus, PhysicalKey.Equal);

        Assert.All(career.Drawers.All.SelectMany(drawer => drawer.Groups).SelectMany(group => group.Tabs), tab => Assert.Equal(100, tab.Zoom));
    }

    [AvaloniaFact]
    public void The_strip_control_acts_on_the_displayed_tab_follows_tab_changes_and_resets_on_the_percentage()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");
        var first = Active(career.Drawers.Right);
        Assert.Equal("100%", StripButton(right, "zoom-reset").Content);

        Click(window, StripButton(right, "zoom-in"));
        Assert.True(first.Zoom > 100);
        Assert.Equal(first.ZoomText, StripButton(right, "zoom-reset").Content);
        Click(window, StripButton(right, "zoom-out"));
        Assert.Equal(100, first.Zoom);

        Click(window, StripButton(right, "zoom-in"));
        Click(window, StripButton(right, "zoom-in"));
        var second = career.Drawers.Right.Tabs.First(tab => tab != first);
        Click(window, Tab(right, second.Id));
        Assert.Equal(second, career.Drawers.Right.ActiveTab);
        Assert.Equal("100%", StripButton(right, "zoom-reset").Content);
        Click(window, StripButton(right, "zoom-in"));
        Assert.True(second.Zoom > 100);

        Click(window, Tab(right, first.Id));
        Assert.Equal(first.ZoomText, StripButton(right, "zoom-reset").Content);
        Click(window, StripButton(right, "zoom-reset"));
        Assert.Equal(100, first.Zoom);
    }

    [AvaloniaFact]
    public void The_strip_buttons_are_disabled_at_the_bounds()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");
        var panel = Active(career.Drawers.Right);

        while (panel.CanZoomIn)
            panel.ZoomIn();
        Render();
        Assert.False(StripButton(right, "zoom-in").IsEnabled);
        Assert.True(StripButton(right, "zoom-out").IsEnabled);

        while (panel.CanZoomOut)
            panel.ZoomOut();
        Render();
        Assert.False(StripButton(right, "zoom-out").IsEnabled);
        Assert.True(StripButton(right, "zoom-in").IsEnabled);
    }

    [AvaloniaFact]
    public void The_strip_control_is_hidden_when_the_drawer_is_folded()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");
        Assert.Contains(right.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("zoom-in") && button.IsEffectivelyVisible);

        career.Drawers.Right.IsOpen = false;
        Render();

        Assert.DoesNotContain(right.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("zoom-in") && button.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void The_strip_control_works_in_a_horizontal_drawer()
    {
        var (window, career) = OpenCareer();
        var panelId = Active(career.Drawers.Left).Id;
        career.Drawers.MovePanel(panelId, DrawerSide.Bottom);
        career.Drawers.OpenPanel(panelId);
        Render();
        var bottom = Find<DrawerView>(window, "BottomDrawer");
        var panel = career.Drawers.Bottom.Tabs.Single(tab => tab.Id == panelId);

        Click(window, StripButton(bottom, "zoom-in"));

        Assert.True(panel.Zoom > 100);
        Wheel(window, Host(bottom), 1, RawInputModifiers.Control);
        Assert.True(panel.Zoom > 100);
    }

    [AvaloniaFact]
    public void Zooming_a_panel_changes_neither_its_drawer_nor_its_groups()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");
        var panel = Active(career.Drawers.Right);
        var before = (right.Bounds, Host(right).Bounds, career.Drawers.Right.Size, career.Drawers.Right.Groups.Select(group => group.Share).ToArray());

        while (panel.CanZoomIn)
        {
            panel.ZoomIn();
            Render();
        }

        Assert.Equal(before.Item1, right.Bounds);
        Assert.Equal(before.Item2.Size, Host(right).Bounds.Size);
        Assert.Equal(before.Item3, career.Drawers.Right.Size);
        Assert.Equal(before.Item4, career.Drawers.Right.Groups.Select(group => group.Share).ToArray());
    }

    [AvaloniaFact]
    public void The_content_is_scaled_like_a_magnifier()
    {
        var (window, career) = OpenCareer();
        var right = Find<DrawerView>(window, "RightDrawer");
        var panel = Active(career.Drawers.Right);
        var text = Host(right).GetVisualDescendants().OfType<TextBlock>().First(block => block.IsEffectivelyVisible && block.Bounds.Width > 0 && !string.IsNullOrEmpty(block.Text));
        var before = new Rect(text.Bounds.Size).TransformToAABB(text.TransformToVisual(window)!.Value);

        while (panel.Zoom < 200)
            panel.ZoomIn();
        Render();

        var after = new Rect(text.Bounds.Size).TransformToAABB(text.TransformToVisual(window)!.Value);
        Assert.Equal(before.Height * 2, after.Height, 1);
    }
}
