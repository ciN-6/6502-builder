using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Arduino Mega's face in the Palette's colours, with no display: bare pins, the sketch in its own section.</summary>
public sealed class ArduinoFaceViewTests
{
    private const int Clock = ArduinoMega.Clock, Low = 22, Unread = 1;

    private static Color Of(PaletteRole role) => CurrentApp.Brushes[role].Color;

    private static Color Of(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    private static ArduinoFaceViewModel Face()
    {
        var face = new ArduinoFaceViewModel();
        Read(face, (Clock, 1), (Low, 0));
        return face;
    }

    private static void Read(ArduinoFaceViewModel face, params (int Pin, double Level)[] levels)
    {
        var values = new double[ArduinoMega.Reading.Size];
        values.AsSpan(ArduinoMega.LevelsOffset, ArduinoMega.PinCount).Fill(ArduinoMega.NotRead);
        foreach (var (pin, level) in levels)
            values[ArduinoMega.LevelsOffset + pin - 1] = level;
        face.Read(ArduinoMega.Data, new BusMonitorReading(ArduinoMega.Reading, values));
    }

    private static (Window Window, ArduinoFaceView View) Show(ArduinoFaceViewModel face, double width, double height)
    {
        var view = new ArduinoFaceView { DataContext = face };
        var window = new Window { Width = width, Height = height, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Render();
        return (window, view);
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

        return Color.FromArgb(pixel[3], pixel[0], pixel[1], pixel[2]);
    }

    private static Border Marker(ArduinoFaceView view, int pin) =>
        view.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("level") && ((FacePin)border.DataContext!).Number == pin);

    /// <summary>The marker's centre and its top-left corner, as the pixels show them.</summary>
    private static (Color Centre, Color Corner) Look(Window window, Control marker) =>
        (PixelAt(window, marker, new Point(marker.Bounds.Width / 2, marker.Bounds.Height / 2)), PixelAt(window, marker, new Point(0.5, 0.5)));

    [AvaloniaFact]
    public void The_three_levels_have_three_shapes_a_solid_square_for_high_an_empty_one_for_low_and_a_small_dot_for_unread()
    {
        var (window, view) = Show(Face(), 600, 300);

        var high = Look(window, Marker(view, Clock));
        var low = Look(window, Marker(view, Low));
        var unread = Look(window, Marker(view, Unread));

        Assert.Equal(Of(PaletteRole.Accent), high.Centre);
        Assert.Equal(Of(PaletteRole.Accent), high.Corner);
        Assert.NotEqual(Of(PaletteRole.Accent), low.Centre);
        Assert.Equal(Of(PaletteRole.Text), low.Corner);
        Assert.Equal(Of(PaletteRole.SecondaryText), unread.Centre);
        // The dot is smaller than the 8-pixel slot the other two fill: the slot's corner is bare.
        Assert.True(Marker(view, Unread).Bounds.Width < Marker(view, Low).Bounds.Width);
        Assert.NotEqual(Of(PaletteRole.SecondaryText), PixelAt(window, Marker(view, Unread), new Point(-2.5, -2.5)));
        Assert.NotEqual(low.Centre, unread.Centre);
        window.Close();
    }

    [AvaloniaFact]
    public void The_shapes_follow_the_live_reading_and_the_level_comes_before_the_name()
    {
        var face = Face();
        var (window, view) = Show(face, 600, 300);
        var marker = Marker(view, Clock);
        var name = view.GetVisualDescendants().OfType<TextBlock>().Single(block => block.DataContext == marker.DataContext && block.Text == "2");
        Assert.True(marker.Bounds.Right <= name.TranslatePoint(default, marker.GetVisualParent()!)!.Value.X + 0.5);

        Read(face, (Clock, 0));
        Render();
        Assert.NotEqual(Of(PaletteRole.Accent), Look(window, marker).Centre);
        Read(face, (Clock, ArduinoMega.NotRead));
        Render();
        Assert.Equal(Of(PaletteRole.SecondaryText), Look(window, marker).Centre);
        window.Close();
    }

    [AvaloniaFact]
    public void The_face_has_no_board_background_nor_rounded_corner_and_its_sketch_sits_in_its_own_section_on_the_input_background()
    {
        var (window, view) = Show(Face(), 600, 300);

        Assert.All(view.GetVisualDescendants().OfType<Border>(), border => Assert.Equal(new CornerRadius(0), border.CornerRadius));
        Assert.DoesNotContain(view.GetVisualDescendants().OfType<Border>(), border => border.Background is { } brush
            && Of(brush) == Of(PaletteRole.NewBackground));
        var titles = view.GetVisualDescendants().OfType<SectionTitle>().ToList();
        Assert.Equal(2, titles.Count);
        var sketch = Find<SelectableTextBlock>(view, "SketchText");
        var background = sketch.GetVisualAncestors().OfType<Border>().First(border => border.Background is not null);
        Assert.Equal(Of(PaletteRole.InputBackground), Of(background.Background));
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("atelier", "#E0C060")]
    [InlineData("c64", "#EDF171")]
    [InlineData("amber", "#FFB000")]
    [InlineData("green", "#33FF66")]
    public void A_high_pin_takes_the_accent_of_the_palette_already_shown(string palette, string accent)
    {
        var (window, view) = Show(Face(), 600, 300);

        CurrentApp.Brushes.Apply(Palettes.Resolve(palette));
        Render();

        Assert.Equal(Color.Parse(accent), Look(window, Marker(view, Clock)).Centre);
        CurrentApp.Brushes.Apply(Palettes.Default);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(260, 300)]
    [InlineData(700, 110)]
    public void It_stays_readable_in_a_narrow_drawer_and_in_a_low_one(double width, double height)
    {
        var (window, view) = Show(Face(), width, height);

        // Every pin of the first row is whole and inside the face; the rest scrolls, never clipped sideways.
        var first = Marker(view, Unread);
        var name = view.GetVisualDescendants().OfType<TextBlock>().First(block => block.DataContext == first.DataContext);
        var left = first.TranslatePoint(default, view)!.Value;
        Assert.True(left.X >= 0 && left.Y >= 0);
        Assert.True(left.X + first.Bounds.Width + name.Bounds.Width <= view.Bounds.Width + 0.5);
        Assert.True(left.Y + first.Bounds.Height <= view.Bounds.Height + 0.5);
        Assert.True(name.Bounds.Width >= name.DesiredSize.Width - 0.5);
        window.Close();
    }
}
