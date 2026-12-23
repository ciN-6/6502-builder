using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Explanations;
using RetroComputer.View.Look;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>Two fonts outside the Workbench: the pixel font for what names or is clicked, JetBrains Mono for all the rest.</summary>
public sealed class ReadingFontViewTests
{
    private static string Family(FontFamily font) =>
        FontManager.Current.TryGetGlyphTypeface(new Typeface(font), out var glyphs) ? glyphs.FamilyName : font.Name;

    private static List<string> InOtherFonts(Visual root) =>
        [.. root.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible && text.FindAncestorOfType<WorkbenchView>() is null)
            .Where(text => Family(text.FontFamily) is not ("JetBrains Mono" or "unscii"))
            .Select(text => $"{Family(text.FontFamily)}: '{(text as ExplanationTextBlock)?.PlainText ?? text.Text}'")];

    [AvaloniaFact]
    public void Text_that_asks_for_no_font_reads_in_JetBrains_Mono()
    {
        var text = new TextBlock { Text = "list" };
        var field = new TextBox { Text = "field" };
        var drawn = new TextBlock { Text = "drawn", FontFamily = FontFamily.Default };
        var window = new Window { Content = new StackPanel { Children = { text, field, drawn } } };
        window.Show();
        Render();
        try
        {
            Assert.Equal("JetBrains Mono", Family(text.FontFamily));
            Assert.Equal("JetBrains Mono", Family(field.FontFamily));
            Assert.Equal("JetBrains Mono", Family(drawn.FontFamily));
            Assert.Equal(14, text.FontSize);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A figure that writes twenty narrow letters, 16 px high once drawn, and nothing else.</summary>
    private sealed class TwentyLetters : IFigure
    {
        public PaintRectangle Bounds => new(0, 0, 1500, 100);

        public void Draw(IPainter painter) =>
            painter.Text(PaintText.Raw(new string('i', 20)), new PaintPoint(0, 50), 80, new PaintColor(255, 255, 255));
    }

    [AvaloniaFact]
    public void The_text_of_a_figure_is_drawn_in_JetBrains_Mono()
    {
        var figure = new FigureControl(new TwentyLetters());
        var window = new Window { Width = 400, Height = 100, Background = Brushes.Black, Content = figure };
        window.Show();
        Render();
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            var row = new byte[frame.PixelSize.Width * frame.PixelSize.Height * 4];
            var pinned = GCHandle.Alloc(row, GCHandleType.Pinned);
            try
            {
                frame.CopyPixels(new PixelRect(frame.PixelSize), pinned.AddrOfPinnedObject(), row.Length, frame.PixelSize.Width * 4);
            }
            finally
            {
                pinned.Free();
            }

            var right = Enumerable.Range(0, row.Length / 4).Where(pixel => row[pixel * 4] > 128).Max(pixel => pixel % frame.PixelSize.Width);

            // Twenty cells of a fixed pitch, 0.6 of the size each, about 190 px; Inter's narrow letters stop before 100.
            Assert.InRange(right, 170, 200);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_text_of_the_Workbench_is_drawn_in_Inter() => Assert.Equal("Inter", Family(Fonts.Workbench));

    [AvaloniaFact]
    public void The_headings_of_an_explanation_are_in_the_pixel_font_and_its_text_in_JetBrains_Mono()
    {
        var document = new ExplanationDocument(
        [
            new Heading(1, [new PlainText("Title")]),
            new Heading(2, [new PlainText("Section")]),
            new Paragraph([new PlainText("Body")]),
        ]);
        foreach (var foldable in new[] { false, true })
        {
            var view = new ExplanationView { AreSectionsFoldable = foldable, OpenSections = [0], Document = document };
            var window = new Window { Width = 400, Height = 300, Content = view };
            window.Show();
            Render();
            var texts = view.GetVisualDescendants().OfType<ExplanationTextBlock>().ToDictionary(text => text.PlainText);

            foreach (var heading in new[] { texts["Title"], texts["Section"] })
            {
                Assert.Equal("unscii", Family(heading.FontFamily));
                Assert.Equal(16, heading.FontSize);
                Assert.Equal(FontWeight.Normal, heading.FontWeight);
                Assert.Equal(TextRenderingMode.Alias, TextOptions.GetTextRenderingMode(heading));
            }

            Assert.Equal("JetBrains Mono", Family(texts["Body"].FontFamily));
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_menu_is_in_the_pixel_font()
    {
        var item = new MenuItem { Header = "Datasheet" };
        var menu = new ContextMenu { Items = { item } };
        var target = new Border { Width = 100, Height = 50, ContextMenu = menu };
        var window = new Window { Content = target };
        window.Show();
        menu.Open(target);
        Render();
        try
        {
            Assert.Equal("unscii", Family(item.FontFamily));
        }
        finally
        {
            menu.Close();
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Every_text_of_the_menu_and_of_the_panels_is_in_one_of_the_two_fonts()
    {
        using var logic = CurrentApp.StartLogicThread();
        var window = CurrentApp.CreateMainWindow(logic);
        window.Width = 1400;
        window.Height = 900;
        window.Show();
        Render();
        try
        {
            var wrong = InOtherFonts(window);
            Click(window, Find<Button>(window, "NewCareerButton"));
            var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
            Until(() => career.Announcement.IsShown);
            Buy(career, "core.w65c02s");
            Buy(career, "core.wire", 2);
            foreach (var panel in CorePanels.All)
            {
                career.Drawers.OpenPanel(panel.Id);
                Render();
                wrong.AddRange(InOtherFonts(window));
            }

            Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong.Distinct()));
        }
        finally
        {
            window.Close();
        }
    }
}
