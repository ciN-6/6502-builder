using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The frames of the Tab groups, the tabs, the buttons and the top bar, with no display.</summary>
public sealed class FramesViewTests
{
    private static Color Of(PaletteRole role) => CurrentApp.Brushes[role].Color;

    private static Color Of(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    private static Window Show(Control content)
    {
        var window = new Window { Width = 400, Height = 300, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static ContentPresenter Face(Button button) =>
        button.GetVisualDescendants().OfType<ContentPresenter>().Single(presenter => presenter.Name == "PART_ContentPresenter");

    [AvaloniaFact]
    public void A_titled_frame_has_a_frame_of_2_pixels_with_its_title_in_the_top_line()
    {
        var frame = new TitledFrame { Title = "Console", Content = new TextBlock { Text = "body" } };
        var window = Show(frame);

        var line = frame.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "PART_Frame");
        Assert.Equal(new Thickness(2), line.BorderThickness);
        Assert.Equal(Of(PaletteRole.FrameStroke), Of(line.BorderBrush));
        var title = frame.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_Title");
        Assert.Equal("Console", title.Text);
        Assert.Equal(Of(PaletteRole.FrameStroke), Of(title.Foreground));
        // The title sits across the top line: its middle is the middle of the line's 2 pixels.
        var middle = title.TranslatePoint(new Point(0, title.Bounds.Height / 2), frame)!.Value.Y;
        Assert.InRange(middle, line.TranslatePoint(default, frame)!.Value.Y, line.TranslatePoint(default, frame)!.Value.Y + 2);

        frame.IsAccent = true;
        Render();
        Assert.Equal(Of(PaletteRole.Accent), Of(line.BorderBrush));
        Assert.Equal(Of(PaletteRole.Accent), Of(title.Foreground));
        window.Close();
    }

    [AvaloniaFact]
    public void A_titled_frame_follows_the_palette_without_rounded_corners()
    {
        var frame = new TitledFrame { Title = "Shop" };
        var window = Show(frame);
        var line = frame.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "PART_Frame");
        Assert.Equal(new CornerRadius(0), line.CornerRadius);

        CurrentApp.Brushes.Apply(RetroComputer.Presentation.Look.Palettes.Resolve("c64"));
        try
        {
            Assert.Equal(Color.Parse("#7C70DA"), Of(line.BorderBrush));
        }
        finally
        {
            CurrentApp.Brushes.Apply(RetroComputer.Presentation.Look.Palettes.Resolve("atelier"));
        }

        window.Close();
    }

    [AvaloniaFact]
    public void A_button_is_an_outline_of_2_pixels_with_square_corners_and_the_pixel_font()
    {
        var button = new Button { Content = "Go" };
        var window = Show(button);

        var face = Face(button);
        Assert.Equal(new Thickness(2), face.BorderThickness);
        Assert.Equal(new CornerRadius(0), face.CornerRadius);
        Assert.Equal(Of(PaletteRole.FrameStroke), Of(face.BorderBrush));
        Assert.Equal(Of(PaletteRole.Text), Of(face.Foreground));
        Assert.Null(face.Background is ISolidColorBrush { Color.A: > 0 } ? face.Background : null);
        Assert.Equal(Fonts.Pixel.Name, button.FontFamily.Name);
        window.Close();
    }

    [AvaloniaFact]
    public void A_button_inverts_its_colours_under_the_pointer_and_takes_the_accent_when_pressed()
    {
        var button = new Button { Content = "Go", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        var window = Show(button);
        var at = Centre(window, button);

        window.MouseMove(at);
        Render();
        Assert.Equal(Of(PaletteRole.FrameStroke), Of(Face(button).Background));
        Assert.Equal(Of(PaletteRole.OnAccent), Of(Face(button).Foreground));

        window.MouseDown(at, MouseButton.Left);
        Render();
        Assert.Equal(Of(PaletteRole.Accent), Of(Face(button).Background));
        Assert.Equal(Of(PaletteRole.OnAccent), Of(Face(button).Foreground));
        window.MouseUp(at, MouseButton.Left);
        window.Close();
    }

    [AvaloniaFact]
    public void A_checked_toggle_button_takes_the_accent()
    {
        var toggle = new ToggleButton { Content = "On" };
        var window = Show(toggle);

        toggle.IsChecked = true;
        Render();

        Assert.Equal(Of(PaletteRole.Accent), Of(Face(toggle).Background));
        Assert.Equal(Of(PaletteRole.OnAccent), Of(Face(toggle).Foreground));
        window.Close();
    }

    [AvaloniaFact]
    public void A_disabled_button_has_the_disabled_text_and_the_subtle_border_and_no_transparency()
    {
        var button = new Button { Content = "Go", IsEnabled = false };
        var window = Show(button);

        Assert.Equal(Of(PaletteRole.DisabledText), Of(Face(button).Foreground));
        Assert.Equal(Of(PaletteRole.SubtleBorder), Of(Face(button).BorderBrush));
        Assert.Equal(1, Face(button).Opacity);
        Assert.Equal(1, button.Opacity);
        window.Close();
    }

    private sealed class Career : IDisposable
    {
        private readonly LogicThread _logic = CurrentApp.StartLogicThread();

        public Career()
        {
            Window = CurrentApp.CreateMainWindow(_logic);
            Window.Width = 1400;
            Window.Height = 900;
            Window.Show();
            Click(Window, Find<Button>(Window, "NewCareerButton"));
            Until(() => Window.GetVisualDescendants().OfType<CareerView>().Any());
            Until(() => Model.Announcement.IsShown);
            Render();
        }

        public MainWindow Window { get; }

        public CareerViewModel Model => (CareerViewModel)((ShellViewModel)Window.DataContext!).CurrentScreen;

        public DrawerView Left => Find<DrawerView>(Window, "LeftDrawer");

        public IReadOnlyList<TitledFrame> Frames(DrawerView drawer) =>
            [.. drawer.GetVisualDescendants().OfType<TitledFrame>().Where(frame => frame.IsEffectivelyVisible)];

        public void Dispose()
        {
            Window.Close();
            _logic.Dispose();
        }
    }

    [AvaloniaFact]
    public void Two_tab_groups_in_a_drawer_each_have_their_frame_and_title()
    {
        using var career = new Career();
        Assert.True(career.Model.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End));
        Render();

        var frames = career.Frames(career.Left);

        Assert.Equal(2, frames.Count);
        Assert.Equal(["Inventory", "Shop"], frames.Select(frame => frame.Title));
        Assert.All(frames, frame => Assert.True(frame.Bounds.Width > 0 && frame.Bounds.Height > 0));
    }

    [AvaloniaFact]
    public void Choosing_another_tab_changes_the_title_of_the_frame()
    {
        using var career = new Career();
        var frame = Assert.Single(career.Frames(career.Left));
        Assert.Equal("Inventory", frame.Title);

        Click(career.Window, Tab(career.Left, CorePanels.Shop)!);
        Render();

        Assert.Equal("Shop", frame.Title);
    }

    [AvaloniaFact]
    public void The_title_is_no_longer_repeated_in_the_content_of_a_panel()
    {
        using var career = new Career();

        var inContent = career.Left.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible && text.Text == "Inventory" && text.Name != "PART_Title"
                && text.FindAncestorOfType<Border>() is { } border && !border.Classes.Contains("tab"));

        Assert.DoesNotContain(inContent, _ => true);
    }

    [AvaloniaFact]
    public void A_click_in_a_panel_puts_its_frame_in_the_accent_and_a_click_on_the_workbench_leaves_none()
    {
        using var career = new Career();
        var frame = Assert.Single(career.Frames(career.Left));
        Assert.False(frame.IsAccent);

        Click(career.Window, career.Left.TranslatePoint(new Point(career.Left.Bounds.Width / 2, career.Left.Bounds.Height - 20), career.Window)!.Value);
        Render();
        Assert.True(frame.IsAccent);

        var workbench = Find<Control>(career.Window, "Workbench");
        Click(career.Window, workbench.TranslatePoint(new Point(workbench.Bounds.Width / 2, workbench.Bounds.Height - 10), career.Window)!.Value);
        Render();
        Assert.All(career.Window.GetVisualDescendants().OfType<TitledFrame>(), other => Assert.False(other.IsAccent));
    }

    [AvaloniaFact]
    public void Only_the_group_of_the_active_panel_is_in_the_accent()
    {
        using var career = new Career();
        career.Model.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);
        Render();

        career.Model.Drawers.Activate(CorePanels.Shop);
        Render();

        var frames = career.Frames(career.Left);
        Assert.Equal([false, true], frames.Select(frame => frame.IsAccent));
    }

    [AvaloniaFact]
    public void The_shown_tab_is_in_inverted_colours_and_the_others_are_not()
    {
        using var career = new Career();
        var shown = Tab(career.Left, CorePanels.Inventory)!;
        var other = Tab(career.Left, CorePanels.Shop)!;

        Assert.Equal(Of(PaletteRole.FrameStroke), Of(((Border)shown).Background));
        Assert.Equal(Of(PaletteRole.OnAccent), Of(shown.GetVisualDescendants().OfType<TextBlock>().Single().Foreground));
        Assert.NotEqual(Of(PaletteRole.FrameStroke), Of(((Border)other).Background is ISolidColorBrush ? ((Border)other).Background : Brushes.Transparent));
        Assert.Equal(Of(PaletteRole.SecondaryText), Of(other.GetVisualDescendants().OfType<TextBlock>().Single().Foreground));
        Assert.Equal(Fonts.Pixel.Name, shown.GetVisualDescendants().OfType<TextBlock>().Single().FontFamily.Name);
    }

    [AvaloniaFact]
    public void The_handle_between_two_groups_is_invisible_and_lights_up_under_the_pointer()
    {
        using var career = new Career();
        career.Model.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Left, DrawerEnd.End);
        Render();
        var handle = career.Left.GetVisualDescendants().OfType<GroupHandle>().Single(candidate => candidate.IsEffectivelyVisible);
        Assert.Equal(0, Of(handle.Background).A);

        career.Window.MouseMove(Centre(career.Window, handle));
        Render();

        Assert.NotEqual(0, Of(handle.Background).A);
    }

    [AvaloniaFact]
    public void The_top_bar_and_the_drawers_have_no_rounded_corner_and_no_shadow()
    {
        using var career = new Career();
        var views = new List<Visual> { Find<Control>(career.Window, "MainMenuButton").FindAncestorOfType<Border>()! };
        views.AddRange(career.Window.GetVisualDescendants().OfType<DrawerView>());

        var offenders = new List<string>();
        foreach (var view in views)
        {
            foreach (var border in view.GetVisualDescendants().OfType<Border>().Concat(view is Border self ? [self] : []))
            {
                // What a panel draws inside its frame is for the panels' own look.
                var inPanel = border.Name != "PART_Frame" && border.FindAncestorOfType<TitledFrame>() is not null;
                if (!inPanel && (border.CornerRadius != new CornerRadius(0) || border.BoxShadow.Count > 0))
                    offenders.Add($"{border.Name} {string.Join(' ', border.Classes)} {border.CornerRadius} in {border.FindAncestorOfType<ContentControl>()?.GetType().Name} {border.DataContext?.GetType().Name}");
            }
        }

        Assert.Empty(offenders);

        foreach (var presenter in career.Window.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.FindAncestorOfType<Button>() is not null))
        {
            Assert.Equal(new CornerRadius(0), presenter.CornerRadius);
            Assert.Equal(0, presenter.BoxShadow.Count);
        }
    }

    [AvaloniaFact]
    public void The_top_bar_uses_the_pixel_font()
    {
        using var career = new Career();
        var bar = Find<Control>(career.Window, "MainMenuButton");
        Assert.Equal(Fonts.Pixel.Name, ((Button)bar).FontFamily.Name);
        Assert.Equal(Fonts.Pixel.Name, Find<TextBlock>(career.Window, "WorkbenchName").FontFamily.Name);
        var money = Find<TextBlock>(career.Window, "Money");
        Assert.Equal(Fonts.Pixel.Name, money.FontFamily.Name);
        Assert.Equal(Of(PaletteRole.Accent), Of(money.Foreground));
    }

    [AvaloniaFact]
    public void Dragging_a_tab_to_another_drawer_still_moves_it()
    {
        using var career = new Career();
        var right = Find<DrawerView>(career.Window, "RightDrawer");

        Drag(career.Window, Centre(career.Window, Tab(right, CorePanels.Instruction)!), Centre(career.Window, career.Left));
        Render();

        Assert.Contains(career.Model.Drawers.Left.Tabs, tab => tab.Id == CorePanels.Instruction);
    }
}
