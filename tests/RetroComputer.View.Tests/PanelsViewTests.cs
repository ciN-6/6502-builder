using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The inside of the panels: the common controls and styles, with no display.</summary>
public sealed class PanelsViewTests
{
    private static Color Of(PaletteRole role) => CurrentApp.Brushes[role].Color;

    private static Color Of(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    private static Window Show(Control content, double width = 400, double height = 300)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static Color PixelAt(Window window, Control control, Point at)
    {
        var inWindow = control.TranslatePoint(at, window)!.Value;
        using var frame = window.CaptureRenderedFrame()!;
        var pixel = new byte[4];
        var pinned = GCHandle.Alloc(pixel, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect((int)inWindow.X, (int)inWindow.Y, 1, 1), pinned.AddrOfPinnedObject(), 4, 4);
        }
        finally
        {
            pinned.Free();
        }

        // The frame is read as R, G, B, A.
        return Color.FromArgb(pixel[3], pixel[0], pixel[1], pixel[2]);
    }

    [AvaloniaFact]
    public void A_section_title_is_a_title_in_the_pixel_font_followed_by_a_line_of_2_pixels_to_the_right_edge()
    {
        var title = new SectionTitle { Title = "Pins" };
        var window = Show(title);

        var text = title.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == "PART_Title");
        var line = title.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "PART_Line");
        Assert.Equal("Pins", text.Text);
        Assert.Equal(Fonts.Pixel.Name, text.FontFamily.Name);
        Assert.Equal(Of(PaletteRole.Text), Of(text.Foreground));
        Assert.Equal(2, line.Bounds.Height);
        Assert.Equal(Of(PaletteRole.SubtleBorder), Of(line.Background));
        Assert.True(line.TranslatePoint(default, title)!.Value.X >= text.Bounds.Right);
        Assert.Equal(title.Bounds.Width, line.TranslatePoint(new Point(line.Bounds.Width, 0), title)!.Value.X, 0.5);
        window.Close();
    }

    [AvaloniaFact]
    public void A_field_has_one_line_of_2_pixels_under_it_in_the_accent_while_it_has_the_keyboard()
    {
        var box = new TextBox { Text = "abc" };
        var window = Show(box);
        var border = box.GetVisualDescendants().OfType<Border>().Single(candidate => candidate.Name == "PART_BorderElement");

        Assert.Equal(new Thickness(0, 0, 0, 2), border.BorderThickness);
        Assert.Equal(new CornerRadius(0), border.CornerRadius);
        Assert.Equal(Of(PaletteRole.InputBackground), Of(border.Background));
        Assert.Equal(Of(PaletteRole.SubtleBorder), Of(border.BorderBrush));

        box.Focus();
        Render();
        Assert.Equal(new Thickness(0, 0, 0, 2), border.BorderThickness);
        Assert.Equal(Of(PaletteRole.Accent), Of(border.BorderBrush));
        window.Close();
    }

    [AvaloniaFact]
    public void A_drop_down_list_is_a_field_with_the_triangle_of_the_lists()
    {
        var combo = new ComboBox { ItemsSource = new[] { "one", "two" }, SelectedIndex = 0 };
        var window = Show(combo);

        var face = combo.GetVisualDescendants().OfType<Border>().First(candidate => candidate.Name == "Background");
        Assert.Equal(new Thickness(0, 0, 0, 2), face.BorderThickness);
        Assert.Equal(new CornerRadius(0), face.CornerRadius);
        Assert.Equal(Of(PaletteRole.InputBackground), Of(face.Background));
        window.Close();
    }

    [AvaloniaFact]
    public void A_scroll_bar_is_a_block_of_8_pixels()
    {
        var scroll = new ScrollViewer { Content = new Border { Height = 2000, Width = 50 }, AllowAutoHide = false };
        var window = Show(scroll);

        var bar = scroll.GetVisualDescendants().OfType<ScrollBar>().Single(candidate => candidate.Orientation == Avalonia.Layout.Orientation.Vertical);
        Assert.Equal(8, bar.Bounds.Width, 0.5);
        window.Close();
    }

    [AvaloniaFact]
    public void The_cells_of_a_trial_have_square_corners()
    {
        var cells = new TrialCells { Length = 2, Progress = 2, Full = Roles.Of(PaletteRole.Accent), Empty = Roles.Of(PaletteRole.SubtleBorder), Width = 100 };
        var window = Show(cells, 200, 100);
        Render();

        Assert.Equal(Of(PaletteRole.Accent), PixelAt(window, cells, new Point(0.5, 0.5)));
        Assert.Equal(Of(PaletteRole.Accent), PixelAt(window, cells, new Point(cells.Cell(0).Width - 0.5, cells.Cell(0).Height - 0.5)));
        window.Close();
    }

    [AvaloniaFact]
    public void A_list_has_square_bare_rows()
    {
        var list = new ListBox { ItemsSource = new[] { "one", "two" } };
        var window = Show(list);

        var row = list.GetVisualDescendants().OfType<ListBoxItem>().First();
        Assert.Equal(new CornerRadius(0), row.CornerRadius);
        Assert.Equal(new Thickness(0), row.BorderThickness);
        window.Close();
    }
}

/// <summary>The panels in the real window, with the core mod and the real logic thread.</summary>
public sealed class PanelsInWindowViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s";

    private readonly SteppedLogic _logic = new();
    private readonly MainWindow _window;

    public PanelsInWindowViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => Career.Announcement.IsShown);
    }

    public void Dispose()
    {
        CurrentApp.Brushes.Apply(Palettes.Default);
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private static Color Of(PaletteRole role) => CurrentApp.Brushes[role].Color;

    private static Color Of(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    private Border Line(string partId) =>
        _window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("inventory-item") && ((RetroComputer.Presentation.Panels.InventoryItemViewModel)border.DataContext!).PartId == partId);

    private static IEnumerable<Icon> Marks(Border line) =>
        line.GetVisualDescendants().OfType<Icon>().Where(icon => icon.IsEffectivelyVisible);

    [AvaloniaFact]
    public void A_part_in_hand_and_a_part_highlighted_have_a_frame_of_2_pixels_and_their_own_symbol()
    {
        Buy(Career, Cpu);
        Buy(Career, "core.wire", 2);
        Render();
        var inventory = Career.Workbench.Inventory;
        var cpu = Line(Cpu);
        var wire = Line("core.wire");
        Assert.Empty(Marks(cpu));
        Assert.Equal(new Thickness(2), cpu.BorderThickness);
        Assert.Equal(Colors.Transparent, Of(cpu.BorderBrush));

        inventory.TakeCommand.Execute(inventory.Items.Single(item => item.PartId == Cpu));
        inventory.Highlight("core.wire");
        Render();

        Assert.Equal(Of(PaletteRole.Accent), Of(cpu.BorderBrush));
        Assert.Equal([IconKind.Hand], Marks(cpu).Select(icon => icon.Kind));
        Assert.Equal(Of(PaletteRole.Highlight), Of(wire.BorderBrush));
        Assert.Equal([IconKind.Ref], Marks(wire).Select(icon => icon.Kind));
        Assert.Equal(new CornerRadius(0), cpu.CornerRadius);
    }

    [AvaloniaFact]
    public void The_clear_button_of_the_Console_sits_in_the_top_line_of_its_frame_and_never_covers_its_text()
    {
        Career.Drawers.OpenPanel(CorePanels.Console);
        Render();
        var console = _window.GetVisualDescendants().OfType<ConsoleView>().Single();
        var frame = console.GetVisualAncestors().OfType<TitledFrame>().First();
        var button = Find<Button>(frame, "ClearConsoleButton");

        Assert.True(button.IsEffectivelyVisible);
        var line = frame.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "PART_Frame");
        var lineTop = line.TranslatePoint(default, frame)!.Value.Y;
        var buttonMiddle = button.TranslatePoint(new Point(0, button.Bounds.Height / 2), frame)!.Value.Y;
        Assert.InRange(buttonMiddle, lineTop - 1, lineTop + 3);
        // On the right, inside the frame.
        Assert.True(button.TranslatePoint(new Point(button.Bounds.Width, 0), frame)!.Value.X <= frame.Bounds.Width);
        Assert.True(button.TranslatePoint(default, frame)!.Value.X > frame.Bounds.Width / 2);
        // Over no line of text.
        var buttonBottom = button.TranslatePoint(new Point(0, button.Bounds.Height), frame)!.Value.Y;
        var contentTop = console.TranslatePoint(default, frame)!.Value.Y;
        Assert.True(buttonBottom <= contentTop + 0.5, $"The button reaches {buttonBottom}, the Console starts at {contentTop}.");
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_clear_button_of_the_Console_shows_its_whole_label(string language)
    {
        CurrentApp.Localizer.Language = language;
        Career.Drawers.OpenPanel(CorePanels.Console);
        Render();
        var button = Find<Button>(_window, "ClearConsoleButton");
        var label = button.GetVisualDescendants().OfType<TextBlock>().Single();

        Assert.Equal(CurrentApp.Localizer["core.ui.console.clear"], label.Text);
        // The text is laid out, not dropped for want of height, and inside the button.
        Assert.True(label.TextLayout.WidthIncludingTrailingWhitespace > 0, "The label draws nothing.");
        var at = label.TranslatePoint(default, button)!.Value;
        Assert.True(label.Bounds.Width >= label.TextLayout.Width - 0.5, $"The label is {label.Bounds.Width} wide for {label.TextLayout.Width}.");
        Assert.True(label.Bounds.Height >= label.TextLayout.Height - 0.5, $"The label is {label.Bounds.Height} high for {label.TextLayout.Height}.");
        Assert.InRange(at.X, 0, button.Bounds.Width - label.Bounds.Width);
        Assert.InRange(at.Y, -0.5, button.Bounds.Height - label.Bounds.Height + 0.5);
        CurrentApp.Localizer.Language = "en";
    }

    [AvaloniaFact]
    public void The_clear_button_shows_only_while_the_Console_is_the_panel_shown_in_its_group()
    {
        Career.Drawers.OpenPanel(CorePanels.Console);
        Render();
        Assert.True(Find<Button>(_window, "ClearConsoleButton").IsEffectivelyVisible);

        Career.Drawers.MovePanel(CorePanels.Console, Game.Drawers.DrawerSide.Right);
        Career.Drawers.OpenPanel(CorePanels.Calculator);
        Render();
        Assert.DoesNotContain(_window.GetVisualDescendants().OfType<Button>(), button => button.Name == "ClearConsoleButton" && button.IsEffectivelyVisible);

        Career.Drawers.OpenPanel(CorePanels.Console);
        Render();
        Assert.True(Find<Button>(_window, "ClearConsoleButton").IsEffectivelyVisible);
    }

    [AvaloniaTheory]
    [InlineData("atelier", "#121314", "#8FD08A")]
    [InlineData("c64", "#100F22", "#9AE29B")]
    [InlineData("amber", "#0B0905", "#FFB000")]
    [InlineData("green", "#050B06", "#33FF66")]
    public void The_Console_wears_the_colours_of_the_palette(string palette, string background, string text)
    {
        Career.Drawers.OpenPanel(CorePanels.Console);
        CurrentApp.Brushes.Apply(Palettes.Resolve(palette));
        Render();

        var console = _window.GetVisualDescendants().OfType<ConsoleView>().Single();
        var panel = console.GetVisualDescendants().OfType<Border>().First(border => border.Name == "ConsoleBackground");
        Assert.Equal(Color.Parse(background), Of(panel.Background));
        Assert.Equal(new CornerRadius(0), panel.CornerRadius);
        Assert.Equal(Color.Parse(text), Of(Roles.Of(PaletteRole.ConsoleText)));
    }

    [AvaloniaFact]
    public void The_header_of_the_instruction_table_shows_whole_in_each_language()
    {
        Buy(Career, Cpu);
        foreach (var language in new[] { "en", "fr" })
        {
            CurrentApp.Localizer.Language = language;
            Career.Drawers.OpenPanel(CorePanels.OpcodeSheet);
            Render();
            var headers = _window.GetVisualDescendants().OfType<Border>()
                .Where(border => border.Classes.Contains("table-header") && border.IsEffectivelyVisible)
                .SelectMany(border => border.GetVisualDescendants().OfType<TextBlock>())
                .ToList();
            Assert.Contains(headers, header => header.Text == "Code");
            foreach (var header in headers)
            {
                header.Measure(Size.Infinity);
                Assert.True(header.DesiredSize.Width <= header.Bounds.Width + 0.5, $"{header.Text} is cut in {language}.");
                Assert.Equal(Of(PaletteRole.SecondaryText), Of(header.Foreground));
            }
        }

        CurrentApp.Localizer.Language = "en";
    }

    [AvaloniaFact]
    public void The_hexadecimal_follows_the_roles_of_the_code()
    {
        Assert.Equal(Of(PaletteRole.CodeNumber), Of(HexView.ByteBrush));
        Assert.Equal(Of(PaletteRole.CodeLabel), Of(HexView.AddressBrush));
    }
}
