using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The icons: 8 by 8 drawings in pixels of 2, one colour, as sharp as the pixel font.</summary>
public sealed class IconViewTests
{
    private static Window Show(Control content, double width = 300, double height = 200)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static Color PixelAt(Window window, int x, int y)
    {
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame.");
        using var buffer = frame.Lock();
        var bytes = new byte[4];
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address + y * buffer.RowBytes + x * 4, bytes, 0, 4);
        return Color.FromArgb(bytes[3], bytes[0], bytes[1], bytes[2]);
    }

    [AvaloniaFact]
    public void Every_shape_is_a_grid_of_8_by_8_with_something_drawn()
    {
        foreach (var kind in Enum.GetValues<IconKind>())
            foreach (var on in new[] { false, true })
            {
                var rows = IconShapes.Rows(kind, on);
                Assert.Equal(8, rows.Count);
                Assert.All(rows, row => Assert.Equal(8, row.Length));
                Assert.Contains(rows, row => row.Contains('#'));
            }
    }

    [AvaloniaTheory]
    [InlineData(IconKind.DrawerLeft)]
    [InlineData(IconKind.DrawerRight)]
    [InlineData(IconKind.DrawerTop)]
    [InlineData(IconKind.DrawerBottom)]
    [InlineData(IconKind.Box)]
    [InlineData(IconKind.Radio)]
    [InlineData(IconKind.Section)]
    public void An_icon_with_two_states_has_two_shapes(IconKind kind) =>
        Assert.NotEqual(IconShapes.Rows(kind, false), IconShapes.Rows(kind, true));

    [AvaloniaFact]
    public void A_Drawer_open_and_a_Drawer_closed_differ_by_shape_not_only_by_colour()
    {
        var open = IconShapes.Rows(IconKind.DrawerLeft, true).Sum(row => row.Count(c => c == '#'));
        var closed = IconShapes.Rows(IconKind.DrawerLeft, false).Sum(row => row.Count(c => c == '#'));
        Assert.True(open > closed);
    }

    [AvaloniaFact]
    public void Redo_mirrors_undo_and_the_right_Drawer_mirrors_the_left_one()
    {
        Assert.Equal(IconShapes.Rows(IconKind.Undo, false).Select(row => new string(row.Reverse().ToArray())), IconShapes.Rows(IconKind.Redo, false));
        Assert.Equal(IconShapes.Rows(IconKind.DrawerLeft, true).Select(row => new string(row.Reverse().ToArray())), IconShapes.Rows(IconKind.DrawerRight, true));
    }

    [AvaloniaFact]
    public void An_icon_is_16_pixels_at_Zoom_100()
    {
        var icon = new Icon { Kind = IconKind.Undo };
        var window = Show(new StackPanel { Children = { icon } });
        try
        {
            Assert.Equal(new Size(16, 16), icon.Bounds.Size);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(50, 16)]
    [InlineData(100, 16)]
    [InlineData(150, 16)]
    [InlineData(160, 32)]
    [InlineData(200, 32)]
    public void An_icon_follows_the_sharp_size_rule_at_the_Zoom_of_its_panel(int zoom, double screenPixels)
    {
        var icon = new Icon { Kind = IconKind.Check };
        var host = new ZoomHost { Scale = zoom / 100.0, Child = icon };
        var window = Show(host, 600, 600);
        try
        {
            Assert.Equal(screenPixels, icon.Bounds.Width * zoom / 100.0, 6);
            Assert.Equal(icon.Bounds.Width, icon.Bounds.Height, 6);

            host.Scale = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(16, icon.Bounds.Width, 6);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void An_icon_takes_the_colour_of_its_button_text_and_follows_it_when_it_inverts()
    {
        var icon = new Icon { Kind = IconKind.Box, IsOn = true };
        var button = new Button { Content = icon, Foreground = Brushes.Red };
        var window = Show(button);
        try
        {
            Assert.Same(Brushes.Red, icon.Foreground);
            button.Foreground = Brushes.Blue;
            Dispatcher.UIThread.RunJobs();
            Assert.Same(Brushes.Blue, icon.Foreground);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void An_icon_draws_its_pixels_in_its_colour_and_nothing_else()
    {
        // The frame of an empty box: its top-left cell is lit (2 by 2 pixels), the cell in its middle is not.
        var icon = new Icon { Kind = IconKind.Box, Foreground = Brushes.Lime };
        var window = Show(new Border { Background = Brushes.Black, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Child = icon });
        try
        {
            Assert.Equal(Colors.Lime, PixelAt(window, 1, 1));
            Assert.Equal(Colors.Black, PixelAt(window, 8, 8));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Changing_the_Palette_recolours_an_icon_already_shown()
    {
        var icon = new Icon { Kind = IconKind.Box, Foreground = Roles.Of(PaletteRole.Accent) };
        var window = Show(new Border { Background = Brushes.Black, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Child = icon });
        try
        {
            CurrentApp.Brushes.Apply(Palettes.Resolve("atelier"));
            var before = PixelAt(window, 1, 1);
            Assert.Equal(CurrentApp.Brushes[PaletteRole.Accent].Color, before);

            CurrentApp.Brushes.Apply(Palettes.Resolve("c64"));
            var after = PixelAt(window, 1, 1);
            Assert.Equal(CurrentApp.Brushes[PaletteRole.Accent].Color, after);
            Assert.NotEqual(before, after);
        }
        finally
        {
            CurrentApp.Brushes.Apply(Palettes.Resolve("atelier"));
            window.Close();
        }
    }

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

    private static Icon IconOf(Window window, string name) => Find<Control>(window, name).GetVisualDescendants().OfType<Icon>().Single();

    [AvaloniaFact]
    public void The_buttons_of_the_career_screen_carry_icons_and_no_symbol_characters()
    {
        var (window, _) = OpenCareer();
        try
        {
            Assert.Equal(IconKind.Undo, IconOf(window, "UndoButton").Kind);
            Assert.Equal(IconKind.Redo, IconOf(window, "RedoButton").Kind);
            Assert.Equal(IconKind.Power, IconOf(window, "PowerSwitch").Kind);
            Assert.Equal(IconKind.Plus, IconOf(window, "ZoomInButton").Kind);
            Assert.Equal(IconKind.Minus, IconOf(window, "ZoomOutButton").Kind);
            Assert.Equal(IconKind.Fit, IconOf(window, "ZoomToFitButton").Kind);
            Assert.Equal(IconKind.DrawerLeft, IconOf(window, "LeftDrawerToggle").Kind);
            Assert.Equal(IconKind.DrawerRight, IconOf(window, "RightDrawerToggle").Kind);
            Assert.Equal(IconKind.DrawerTop, IconOf(window, "TopDrawerToggle").Kind);
            Assert.Equal(IconKind.DrawerBottom, IconOf(window, "BottomDrawerToggle").Kind);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_Drawer_toggle_icon_shows_open_or_closed_as_the_Drawer_does()
    {
        var (window, career) = OpenCareer();
        try
        {
            var toggle = Find<ToggleButton>(window, "LeftDrawerToggle");
            var icon = IconOf(window, "LeftDrawerToggle");
            Assert.Equal(career.Drawers.Left.IsOpen, icon.IsOn);
            Click(window, toggle);
            Assert.Equal(career.Drawers.Left.IsOpen, icon.IsOn);
            Click(window, toggle);
            Assert.Equal(career.Drawers.Left.IsOpen, icon.IsOn);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_power_toggle_still_switches_the_workbench()
    {
        var (window, career) = OpenCareer();
        try
        {
            var power = Find<ToggleButton>(window, "PowerSwitch");
            Assert.False(career.IsPowered);
            Click(window, power);
            Until(() => career.IsPowered);
            Assert.True(power.IsChecked);
        }
        finally
        {
            window.Close();
        }
    }
}
