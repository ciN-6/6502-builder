using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>What the LCD draws: its board to scale, and its screen from the reading, checked with a recording painter.</summary>
public sealed class LcdDrawingTests
{
    private static readonly ReadingLayout Layout = Lcd8x1.Reading;
    private static readonly LcdDrawing Drawing = new(LcdLook.Eight1, Layout);

    /// <summary>The five dots of an H, row after row, as the ROM has them.</summary>
    private static readonly int[] LetterH = [0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11, 0x00];

    /// <summary>A reading of a screen: the display on, one H in the first cell, nothing else.</summary>
    private static double[] Reading(
        double contrast = 4.4, bool on = true, int cursor = -1, bool underline = false, bool blink = false, int lines = 1,
        ReadingLayout? layout = null, int cells = 8, int[]? first = null)
    {
        layout ??= Layout;
        var reading = new double[layout.Size];
        reading[layout.Offset("on")] = on ? 1 : 0;
        reading[layout.Offset("lines")] = lines;
        reading[layout.Offset("contrast")] = contrast;
        var cursorAt = layout.Offset("cursor");
        reading[cursorAt] = cursor;
        reading[cursorAt + 1] = underline ? 1 : 0;
        reading[cursorAt + 2] = blink ? 1 : 0;
        var dots = layout.Offset("dots");
        var rows = first ?? LetterH;
        for (var row = 0; row < 8; row++)
            reading[dots + row] = rows[row];
        _ = cells;
        return reading;
    }

    private static IReadOnlyList<RectangleCall> Dots(RecordingPainter painter) =>
        [.. painter.Calls.OfType<RectangleCall>().Where(call => call.Fill is { } fill && fill.R == LcdDrawing.Ink.R && fill.G == LcdDrawing.Ink.G && fill.B == LcdDrawing.Ink.B)];

    private static (RecordingPainter Painter, IReadOnlyList<RectangleCall> Dots) Draw(double[] reading, double seconds = 0, double pixelsPerMil = 1)
    {
        var painter = new RecordingPainter(reading: reading, pixelsPerMil: pixelsPerMil) { Seconds = seconds };
        Drawing.DrawVisuals(painter);
        return (painter, Dots(painter));
    }

    private static byte Alpha(double share) => (byte)Math.Round(share * 0.94 * 255);

    [Fact]
    public void The_board_is_61_by_24_point_2_millimetres_with_a_strip_of_8_for_the_connector()
    {
        Assert.Equal(2402, Lcd8x1.Board.WidthMils);
        Assert.Equal(953, Lcd8x1.Board.HeightMils);
        var painter = new RecordingPainter(pins: PinLayout.Offsets(Lcd8x1.Data));

        Drawing.Draw(painter);

        var board = painter.Calls.OfType<RectangleCall>().First();
        Assert.Equal(61 * LcdLook.Mil, board.Rectangle.Width, 1);
        Assert.Equal(24.2 * LcdLook.Mil, board.Rectangle.Height, 1);
        // The junction: a dotted vertical line 8 mm from the left.
        var dashes = painter.Calls.OfType<LineCall>().ToList();
        Assert.NotEmpty(dashes);
        Assert.All(dashes, dash => Assert.Equal(8 * LcdLook.Mil, dash.From.X, 1e-6));
        Assert.All(dashes, dash => Assert.Equal(dash.From.X, dash.To.X));
    }

    [Fact]
    public void The_pins_are_not_named_on_the_board_and_the_connector_is_inside_the_strip()
    {
        var pins = PinLayout.Offsets(Lcd8x1.Data);
        var painter = new RecordingPainter(pins: pins);

        Drawing.Draw(painter);

        Assert.Empty(painter.Calls.OfType<TextCall>());
        Assert.All(pins, pin => Assert.InRange(pin.X, 0, 8 * LcdLook.Mil));
        Assert.All(pins, pin => Assert.InRange(pin.Y, 0, 24.2 * LcdLook.Mil));
    }

    [Fact]
    public void The_screen_draws_a_dot_where_the_reading_has_one_and_none_elsewhere_at_the_ideal_contrast()
    {
        var (_, dots) = Draw(Reading());

        Assert.Equal(LetterH.Sum(int.PopCount), dots.Count);
        Assert.All(dots, dot => Assert.Equal(Alpha(1), dot.Fill!.Value.A));
        // The top left dot of the H is at the first cell's origin.
        var first = dots.OrderBy(dot => dot.Rectangle.Y).ThenBy(dot => dot.Rectangle.X).First();
        Assert.Equal((8 + 10.07) * LcdLook.Mil, first.Rectangle.X, 1e-6);
        Assert.Equal(8.5 * LcdLook.Mil, first.Rectangle.Y, 1e-6);
    }

    [Fact]
    public void The_dots_of_the_second_cell_are_one_cell_pitch_to_the_right()
    {
        var reading = Reading();
        reading[Layout.Offset("dots") + 8] = 0x1F;

        var (_, dots) = Draw(reading);

        var secondCell = dots.Where(dot => dot.Rectangle.X > (8 + 10.07 + 4.2 - 0.01) * LcdLook.Mil).ToList();
        Assert.Equal(5, secondCell.Count);
        Assert.All(secondCell, dot => Assert.Equal(8.5 * LcdLook.Mil, dot.Rectangle.Y, 1e-6));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(3.8)]
    public void At_3_point_8_volts_or_less_the_screen_is_blank(double contrast)
    {
        var (_, dots) = Draw(Reading(contrast));

        Assert.Empty(dots);
    }

    [Fact]
    public void At_4_point_2_volts_the_dots_are_pale_but_there()
    {
        var (_, dots) = Draw(Reading(4.2));

        Assert.Equal(LetterH.Sum(int.PopCount), dots.Count);
        Assert.All(dots, dot => Assert.Equal(Alpha(0.8), dot.Fill!.Value.A));
    }

    [Fact]
    public void At_4_point_6_volts_the_unlit_dots_begin_to_show_on_the_scanned_row()
    {
        var (_, dots) = Draw(Reading(4.6));

        Assert.Equal(8 * 40, dots.Count);
        Assert.Equal(LetterH.Sum(int.PopCount), dots.Count(dot => dot.Fill!.Value.A == Alpha(1)));
        Assert.All(dots.Where(dot => dot.Fill!.Value.A != Alpha(1)), dot => Assert.Equal(Alpha(0.1), dot.Fill!.Value.A));
    }

    [Fact]
    public void At_5_volts_every_dot_of_the_scanned_row_is_a_dark_rectangle()
    {
        var (_, dots) = Draw(Reading(5.0));

        Assert.Equal(8 * 40, dots.Count);
        Assert.Equal(Alpha(0.85), dots.Min(dot => dot.Fill!.Value.A));
    }

    [Fact]
    public void Only_the_lines_the_controller_scans_show_even_at_5_volts()
    {
        var layout = new St7066U(8, 2).Layout;
        var look = LcdLook.Eight1 with { Rows = 2 };
        var drawing = new LcdDrawing(look, layout);

        var painter = new RecordingPainter(reading: Reading(5.0, lines: 1, layout: layout));
        drawing.DrawVisuals(painter);

        var rows = Dots(painter).Select(dot => dot.Rectangle.Y).Where(y => y > 8.5 * LcdLook.Mil + 8 * 0.9 * LcdLook.Mil).ToList();
        Assert.Empty(rows);
        Assert.Equal(8 * 40, Dots(painter).Count);

        painter.Clear();
        painter.Reading = Reading(5.0, lines: 2, layout: layout);
        drawing.DrawVisuals(painter);
        Assert.Equal(16 * 40, Dots(painter).Count);
    }

    [Fact]
    public void A_display_that_is_off_shows_no_dot_but_at_5_volts_still_the_rectangles_of_the_scanned_line()
    {
        var (_, ideal) = Draw(Reading(4.4, on: false));
        var (_, dark) = Draw(Reading(5.0, on: false));

        Assert.Empty(ideal);
        Assert.Equal(8 * 40, dark.Count);
        Assert.All(dark, dot => Assert.Equal(Alpha(0.85), dot.Fill!.Value.A));
    }

    [Fact]
    public void The_cursor_is_the_row_under_the_character_and_a_cursor_that_is_off_draws_nothing()
    {
        var (_, off) = Draw(Reading(cursor: 0, underline: false));
        var (_, on) = Draw(Reading(cursor: 0, underline: true));

        Assert.Equal(LetterH.Sum(int.PopCount), off.Count);
        Assert.Equal(LetterH.Sum(int.PopCount) + 5, on.Count);
        var underline = on.Where(dot => dot.Rectangle.Y > (8.5 + 7 * 0.9 - 0.01) * LcdLook.Mil).ToList();
        Assert.Equal(5, underline.Count);
    }

    [Fact]
    public void A_cursor_out_of_the_window_draws_nothing()
    {
        var (_, dots) = Draw(Reading(cursor: -1, underline: true, blink: true));

        Assert.Equal(LetterH.Sum(int.PopCount), dots.Count);
    }

    [Fact]
    public void A_blinking_cursor_turns_the_whole_cell_dark_every_other_0_point_4_seconds()
    {
        var painter = new RecordingPainter(reading: Reading(cursor: 0, blink: true));
        var letter = LetterH.Sum(int.PopCount);

        // Frames 0.1 s apart settle each state before the next one.
        var counts = new List<int>();
        for (var frame = 0; frame < 17; frame++)
        {
            painter.Clear();
            painter.Seconds = frame * 0.1;
            Drawing.DrawVisuals(painter);
            counts.Add(Dots(painter).Count(dot => dot.Fill!.Value.A >= Alpha(1) - 1));
        }

        Assert.Equal(letter, counts[1]);
        Assert.Equal(40, counts[6]);
        Assert.Equal(letter, counts[10]);
        Assert.Equal(40, counts[14]);
    }

    [Fact]
    public void A_dot_too_small_to_see_has_no_gap_around_it_and_a_larger_one_has()
    {
        var (_, small) = Draw(Reading(), pixelsPerMil: 0.05);
        var (_, large) = Draw(Reading(), pixelsPerMil: 0.5);

        Assert.All(small, dot => Assert.Equal(0.7 * LcdLook.Mil, dot.Rectangle.Width, 1e-6));
        Assert.All(large, dot => Assert.True(dot.Rectangle.Width < 0.7 * LcdLook.Mil));
        Assert.All(large, dot => Assert.True(dot.Rectangle.Width > 0.6 * LcdLook.Mil));
    }

    /// <summary>The alpha of the dot at the first cell's top left, or 0 when it is not drawn, after a drawing at this time.</summary>
    private static int FirstDotAlpha(RecordingPainter painter, double seconds)
    {
        painter.Clear();
        painter.Seconds = seconds;
        Drawing.DrawVisuals(painter);
        var dot = Dots(painter).FirstOrDefault(dot => Math.Abs(dot.Rectangle.X - (8 + 10.07) * LcdLook.Mil) < 1e-6 && Math.Abs(dot.Rectangle.Y - 8.5 * LcdLook.Mil) < 1e-6);
        return dot?.Fill!.Value.A ?? 0;
    }

    /// <summary>Plays a change of the reading, at 1 s, on a clock that ticks at this many frames a second; the alpha of a dot that appears at each frame.</summary>
    private static List<(double Seconds, int Alpha)> Play(int framesPerSecond)
    {
        var painter = new RecordingPainter(reading: Reading(first: [0, 0, 0, 0, 0, 0, 0, 0]));
        var alphas = new List<(double, int)>();
        for (var frame = 0; frame <= 2 * framesPerSecond; frame++)
        {
            var seconds = (double)frame / framesPerSecond;
            if (seconds >= 1)
                painter.Reading = Reading();
            alphas.Add((seconds, FirstDotAlpha(painter, seconds)));
        }
        return alphas;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    public void A_dot_takes_120_milliseconds_to_come_whatever_the_frame_rate(int framesPerSecond)
    {
        var alphas = Play(framesPerSecond);

        Assert.All(alphas.Where(frame => frame.Seconds < 1), frame => Assert.Equal(0, frame.Alpha));
        foreach (var (seconds, alpha) in alphas.Where(frame => frame.Seconds >= 1))
        {
            // The reading changes at the frame drawn at 1 s; the dot has come in proportion to the time since.
            var expected = Math.Min(1, (seconds - 1) / LcdDrawing.FadeSeconds);
            Assert.InRange(alpha, Alpha(expected) - 1, Alpha(expected) + 1);
        }
        Assert.Equal(Alpha(1), alphas[^1].Alpha);
    }

    [Fact]
    public void A_dot_goes_in_120_milliseconds_too()
    {
        var painter = new RecordingPainter(reading: Reading());
        Assert.Equal(Alpha(1), FirstDotAlpha(painter, 0));
        painter.Reading = Reading(first: [0, 0, 0, 0, 0, 0, 0, 0]);

        // The frame that shows the change holds the dot, the next ones take it away in 120 ms.
        Assert.Equal(Alpha(1), FirstDotAlpha(painter, 0.06));
        Assert.InRange(FirstDotAlpha(painter, 0.12), Alpha(0.5) - 1, Alpha(0.5) + 1);
        Assert.Equal(0, FirstDotAlpha(painter, 0.18));
    }

    [Fact]
    public void Two_parts_keep_their_own_fade()
    {
        var one = new RecordingPainter(reading: Reading());
        var other = new RecordingPainter(reading: Reading(first: [0, 0, 0, 0, 0, 0, 0, 0]));

        Assert.Equal(Alpha(1), FirstDotAlpha(one, 0));
        Assert.Equal(0, FirstDotAlpha(other, 0));
    }

    [Fact]
    public void A_reading_too_short_draws_nothing_instead_of_failing()
    {
        var painter = new RecordingPainter(reading: [1, 2, 3]);

        Drawing.DrawVisuals(painter);

        Assert.Empty(painter.Calls);
    }
}
