using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using RetroComputer.Modding;
using RetroComputer.Presentation.Look;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Palette on screen: one brush per role, changed in place, reaching what is already shown.</summary>
public sealed class PaletteViewTests
{
    private static void Choose(string id) => CurrentApp.Brushes.Apply(Palettes.Resolve(id));

    private static Color ColorOf(PaletteRole role) => CurrentApp.Brushes[role].Color;

    private static Color ColorOf(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    private static Window Show(Control content, double width = 300, double height = 200)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaTheory]
    [InlineData("atelier", PaletteRole.PanelBackground, "#212224")]
    [InlineData("atelier", PaletteRole.Accent, "#E0C060")]
    [InlineData("atelier", PaletteRole.CodeComment, "#84878E")]
    [InlineData("c64", PaletteRole.PanelBackground, "#1C1B3A")]
    [InlineData("c64", PaletteRole.TroubleFrame, "#F07080")]
    [InlineData("c64", PaletteRole.CodeDirective, "#E0A0F0")]
    [InlineData("amber", PaletteRole.InputBackground, "#0B0905")]
    [InlineData("amber", PaletteRole.Highlight, "#FFFF70")]
    [InlineData("amber", PaletteRole.ConsoleText, "#FFB000")]
    [InlineData("green", PaletteRole.InputBackground, "#050B06")]
    [InlineData("green", PaletteRole.Highlight, "#F0FF80")]
    [InlineData("green", PaletteRole.ConsoleText, "#33FF66")]
    public void Each_palette_gives_each_role_the_value_of_the_table(string palette, PaletteRole role, string hex)
    {
        Choose(palette);
        try
        {
            Assert.Equal(Color.Parse(hex), ColorOf(role));
        }
        finally
        {
            Choose("atelier");
        }
    }

    [AvaloniaFact]
    public void Every_role_has_a_colour_in_every_palette_and_the_application_declares_its_brush()
    {
        foreach (var palette in Palettes.All)
            foreach (var role in Enum.GetValues<PaletteRole>())
                Assert.True(PaletteColors.Of(palette.Id).ContainsKey(role), $"{palette.Id} has no {role}");
        foreach (var role in Enum.GetValues<PaletteRole>())
            Assert.Same(CurrentApp.Brushes[role], CurrentApp.Resources[PaletteBrushes.KeyOf(role)]);
    }

    [AvaloniaFact]
    public void The_game_opens_in_Atelier()
    {
        var window = OpenMainWindow();
        Assert.Equal(Color.Parse("#212224"), ColorOf(PaletteRole.PanelBackground));
        window.Close();
    }

    [AvaloniaFact]
    public void A_field_on_screen_takes_the_new_palette_without_a_restart()
    {
        var box = new TextBox { Text = "abc" };
        var window = Show(box);
        try
        {
            Assert.Equal(Color.Parse("#121314"), ColorOf(box.Background));
            Assert.Equal(Color.Parse("#E6E4DC"), ColorOf(box.Foreground));

            Choose("c64");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(Color.Parse("#100F22"), ColorOf(box.Background));
            Assert.Equal(Color.Parse("#D9D6FF"), ColorOf(box.Foreground));
        }
        finally
        {
            Choose("atelier");
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_scroll_bar_on_screen_is_a_block_in_the_colour_of_the_frames_and_follows_the_palette()
    {
        var scroll = new ScrollViewer { Content = new Border { Height = 2000, Width = 50 }, AllowAutoHide = false };
        var window = Show(scroll);
        try
        {
            var thumb = scroll.GetVisualDescendants().OfType<Thumb>().First(candidate => candidate.IsEffectivelyVisible);
            Color Block() => thumb.GetVisualDescendants().OfType<Border>().Select(border => border.Background).OfType<ISolidColorBrush>()
                .Select(brush => brush.Color).First(color => color.A > 0);

            Assert.Equal(Color.Parse("#84878E"), Block());
            Choose("amber");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Color.Parse("#A8741A"), Block());
        }
        finally
        {
            Choose("atelier");
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_code_editor_is_drawn_again_with_the_colours_of_the_new_palette()
    {
        var editor = new TextEditor { Text = "LDA #$01" };
        var colorizer = new SourceColorizer
        {
            Segments = [new SourceSegment(1, 1, 3, SegmentKind.Mnemonic)],
        };
        editor.TextArea.TextView.LineTransformers.Add(colorizer);
        Roles.RedrawOnChange(editor);
        var window = Show(editor);
        try
        {
            Dispatcher.UIThread.RunJobs();
            var before = editor.TextArea.TextView.VisualLines.First();
            Assert.Equal(Color.Parse("#7FC4DA"), ColorOf(SourceColorizer.BrushOf(SegmentKind.Mnemonic)));

            Choose("amber");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(Color.Parse("#FFB000"), ColorOf(SourceColorizer.BrushOf(SegmentKind.Mnemonic)));
            Assert.NotSame(before, editor.TextArea.TextView.VisualLines.First());
        }
        finally
        {
            Choose("atelier");
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_shell_choosing_a_palette_recolours_the_window()
    {
        var window = OpenMainWindow();
        try
        {
            var shell = (RetroComputer.Presentation.Screens.ShellViewModel)window.DataContext!;
            shell.Palette.Next();
            Assert.Equal(Color.Parse("#1C1B3A"), ColorOf(PaletteRole.PanelBackground));
        }
        finally
        {
            Choose("atelier");
            window.Close();
        }
    }
}
