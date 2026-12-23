using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The embedded fonts, the shipped licence, and pixel lettering: sharp sizes, no smoothing.</summary>
public sealed class FontViewTests
{
    private static Window Show(Control content)
    {
        var window = new Window { Width = 400, Height = 300, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaTheory]
    [InlineData("Pixel", "unscii")]
    [InlineData("PixelSmall", "unscii")]
    [InlineData("Reading", "JetBrains Mono")]
    public void Each_font_is_embedded_and_found_under_its_family_name(string which, string family)
    {
        var font = which switch { "Pixel" => Fonts.Pixel, "PixelSmall" => Fonts.PixelSmall, _ => Fonts.Reading };
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(font), out var glyphs));
        Assert.Equal(family, glyphs!.FamilyName);
    }

    [AvaloniaFact]
    public void The_two_pixel_fonts_are_two_different_files()
    {
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(Fonts.Pixel), out var sixteen));
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(Fonts.PixelSmall), out var eight));
        Assert.NotSame(sixteen, eight);
        Assert.NotEqual(sixteen!.Metrics.DesignEmHeight, eight!.Metrics.DesignEmHeight);
    }

    [AvaloniaFact]
    public void The_reading_font_is_the_one_of_the_resources_the_code_and_the_Console_use() =>
        Assert.Equal(Fonts.Reading.Name, ((FontFamily)CurrentApp.Resources["ReadingFont"]!).Name);

    [AvaloniaFact]
    public void The_text_of_the_OFL_is_embedded_and_shipped_beside_the_game()
    {
        using var embedded = new StreamReader(AssetLoader.Open(new Uri("avares://RetroComputer.View/Assets/Fonts/JetBrainsMono/OFL.txt")));
        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", embedded.ReadToEnd());

        var shipped = Path.Combine(AppContext.BaseDirectory, "licenses", "JetBrainsMono-OFL.txt");
        Assert.True(File.Exists(shipped), shipped);
        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", File.ReadAllText(shipped));
    }

    [AvaloniaFact]
    public void Pixel_lettering_is_not_smoothed_and_JetBrains_Mono_is()
    {
        var pixel = new TextBlock { Text = "Tab" };
        PixelFont.SetBaseSize(pixel, 16);
        var reading = new TextBlock { Text = "code", FontFamily = Fonts.Reading };
        var window = Show(new StackPanel { Children = { pixel, reading } });
        try
        {
            Assert.Equal(TextRenderingMode.Alias, TextOptions.GetTextRenderingMode(pixel));
            Assert.Equal(Fonts.Pixel.Name, pixel.FontFamily.Name);
            Assert.NotEqual(TextRenderingMode.Alias, TextOptions.GetTextRenderingMode(reading));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(1.0, 16)]
    [InlineData(1.5, 16)]
    [InlineData(1.6, 32)]
    [InlineData(2.0, 32)]
    [InlineData(0.5, 16)]
    public void Pixel_lettering_in_a_zoomed_panel_lands_on_a_sharp_size(double zoom, double shown)
    {
        var pixel = new TextBlock { Text = "Tab" };
        PixelFont.SetBaseSize(pixel, 16);
        var host = new ZoomHost { Scale = zoom, Child = pixel };
        var window = Show(host);
        try
        {
            Assert.Equal(shown, pixel.FontSize * zoom, 6);
            host.Scale = 1;
            Assert.Equal(16, pixel.FontSize, 6);
        }
        finally
        {
            window.Close();
        }
    }
}
