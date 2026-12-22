using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>What the 8×2 LCD draws: its board to scale, its backlight from its current and its overload, the stain a burnt one leaves.</summary>
public sealed class Lcd8x2DrawingTests
{
    private static readonly ReadingLayout Layout = Lcd8x2.Reading;
    private static readonly LcdDrawing Drawing = new(LcdLook.Eight2, Layout);
    private static readonly PaintRectangle Window = new(
        (LcdLook.Eight2.StripWidth + LcdLook.Eight2.Window.X) * LcdLook.Mil, LcdLook.Eight2.Window.Y * LcdLook.Mil,
        LcdLook.Eight2.Window.Width * LcdLook.Mil, LcdLook.Eight2.Window.Height * LcdLook.Mil);

    private static double[] Reading(int lines = 2, double contrast = 4.4)
    {
        var reading = new double[Layout.Size];
        reading[Layout.Offset("on")] = 1;
        reading[Layout.Offset("lines")] = lines;
        reading[Layout.Offset("contrast")] = contrast;
        reading[Layout.Offset("cursor")] = -1;
        return reading;
    }

    /// <summary>What a drawing of the electrical state adds over the glass, with this backlight brightness and overload.</summary>
    private static RecordingPainter Backlit(double brightness, double overload = 0)
    {
        var painter = new RecordingPainter(
            reading: Reading(), visuals: [brightness], overloads: [0, overload]);
        Drawing.DrawVisuals(painter);
        return painter;
    }

    private static IReadOnlyList<RectangleCall> Tints(RecordingPainter painter) =>
        [.. painter.Calls.OfType<RectangleCall>().Where(call => call.Fill is { } fill && fill.R != LcdDrawing.Ink.R)];

    private static RectangleCall Glow(RecordingPainter painter) =>
        Tints(painter).Single(call => call.Rectangle == Window);

    private static double Reach(RecordingPainter painter) =>
        Tints(painter).Max(call => Window.X - call.Rectangle.X);

    [Fact]
    public void The_board_is_58_by_32_millimetres_with_no_strip_and_the_connector_on_the_left_of_the_screen()
    {
        var painter = new RecordingPainter(pins: PinLayout.Offsets(Lcd8x2.Data));

        Drawing.Draw(painter);

        var board = painter.Calls.OfType<RectangleCall>().First();
        Assert.Equal(58 * LcdLook.Mil, board.Rectangle.Width, 1);
        Assert.Equal(32 * LcdLook.Mil, board.Rectangle.Height, 1);
        Assert.Empty(painter.Calls.OfType<LineCall>());
        var connector = painter.Pins.Take(14).ToList();
        Assert.All(connector, pin => Assert.InRange(pin.X, 0, Window.X - 1.5 * LcdLook.Mil));
    }

    [Fact]
    public void The_pads_A_and_K_are_named_on_the_board_at_its_right_edge_and_the_other_pins_are_not()
    {
        var painter = new RecordingPainter(pins: PinLayout.Offsets(Lcd8x2.Data));

        Drawing.Draw(painter);

        var names = painter.Calls.OfType<TextCall>().ToList();
        Assert.Equal(["A", "K"], names.Select(call => call.Text.Text));
        var (a, k) = (painter.Pins[14], painter.Pins[15]);
        Assert.InRange(a.X, 55.5 * LcdLook.Mil - 1, 55.5 * LcdLook.Mil + 1);
        Assert.Equal(a.X, k.X);
        Assert.InRange(k.Y - a.Y, 13 * LcdLook.Mil - 2, 13 * LcdLook.Mil + 2);
        Assert.InRange(k.Y, 22.5 * LcdLook.Mil - 1, 22.5 * LcdLook.Mil + 1);
    }

    [Fact]
    public void Unlit_the_glass_is_dull_olive_and_the_screen_adds_no_tint()
    {
        var plain = new RecordingPainter(pins: PinLayout.Offsets(Lcd8x2.Data));
        Drawing.Draw(plain);
        var glass = plain.Calls.OfType<RectangleCall>().Single(call => call.Rectangle == Window);

        Assert.InRange(glass.Fill!.Value.G, 0x60, 0x80);
        Assert.True(glass.Fill.Value.G > glass.Fill.Value.B + 0x20);
        Assert.Empty(Tints(Backlit(0)));
    }

    [Fact]
    public void With_220_ohms_it_is_barely_lighter_and_has_no_halo()
    {
        var painter = Backlit(Lcd8x2.BrightnessAt(0.005));

        var tint = Glow(painter);
        Assert.InRange(tint.Fill!.Value.A, 1, 40);
        Assert.Single(Tints(painter));
    }

    [Fact]
    public void With_15_ohms_it_is_bright_yellow_green_with_a_slight_halo()
    {
        var painter = Backlit(1);

        var tint = Glow(painter).Fill!.Value;
        Assert.True(tint.A > 0xC0);
        Assert.True(tint.G > tint.R && tint.R > tint.B + 0x60);
        var halo = Tints(painter).Where(call => call.Rectangle != Window).ToList();
        Assert.NotEmpty(halo);
        Assert.All(halo, call => Assert.True(call.Fill!.Value.A < 0x40));
    }

    [Fact]
    public void In_overload_it_is_almost_white_with_a_wide_halo()
    {
        var bright = Backlit(1);
        var burning = Backlit(1, overload: 0.35);

        var tint = Glow(burning).Fill!.Value;
        Assert.True(tint.R > 0xF0 && tint.B > 0xD0);
        Assert.True(Reach(burning) > 3 * Reach(bright));
        Assert.True(Tints(burning).Where(call => call.Rectangle != Window).Max(call => call.Fill!.Value.A) > Tints(bright).Where(call => call.Rectangle != Window).Max(call => call.Fill!.Value.A));
    }

    [Fact]
    public void The_backlight_is_drawn_under_the_dots()
    {
        var reading = Reading();
        reading[Layout.Offset("dots")] = 0x1F;
        var painter = new RecordingPainter(reading: reading, visuals: [1], overloads: [0, 0]);

        Drawing.DrawVisuals(painter);

        var calls = painter.Calls.OfType<RectangleCall>().ToList();
        var lastTint = calls.FindLastIndex(call => call.Fill!.Value.R != LcdDrawing.Ink.R);
        var firstDot = calls.FindIndex(call => call.Fill!.Value.R == LcdDrawing.Ink.R);
        Assert.InRange(firstDot, lastTint + 1, calls.Count);
    }

    [Fact]
    public void A_burnt_backlight_is_drawn_as_unlit_with_a_dark_stain_at_the_right_edge_that_leaves_the_text_alone()
    {
        var painter = new RecordingPainter(reading: Reading(), visuals: [0], overloads: [0, 0], burntElements: [Lcd8x2.Backlight]);

        Assert.True(Drawing.DrawBurntMark(painter));
        Drawing.DrawVisuals(painter);

        Assert.Empty(Tints(painter));
        var stains = painter.Calls.OfType<EllipseCall>().ToList();
        Assert.NotEmpty(stains);
        var lastCellRight = (LcdLook.Eight2.StripWidth + LcdLook.Eight2.FirstCell.X + 7 * LcdLook.Eight2.CellPitch + 5 * LcdLook.Eight2.DotWidth) * LcdLook.Mil;
        Assert.All(stains, stain =>
        {
            Assert.True(stain.Centre.X - stain.RadiusX >= lastCellRight - 1e-6);
            Assert.True(stain.Fill!.Value.A > 0x30);
            Assert.True(stain.Fill.Value.R < 0x20);
            Assert.InRange(stain.Centre.X, Window.Right - 0.5 * LcdLook.Mil, Window.Right + 0.5 * LcdLook.Mil);
        });
    }

    [Fact]
    public void Only_a_burnt_backlight_has_the_stain_not_another_element_and_not_the_8x1()
    {
        var other = new RecordingPainter(burntElements: [Lcd8x2.ContrastLadder]);
        var eight1 = new RecordingPainter(burntElements: [Lcd8x2.Backlight]);

        Assert.False(Drawing.DrawBurntMark(other));
        Assert.False(new LcdDrawing(LcdLook.Eight1, Lcd8x1.Reading).DrawBurntMark(eight1));
        Assert.Empty(other.Calls);
        Assert.Empty(eight1.Calls);
    }

    [Fact]
    public void A_pixel_takes_150_milliseconds_to_come_and_200_to_go()
    {
        var reading = Reading();
        var painter = new RecordingPainter(reading: reading, visuals: [0], overloads: [0, 0]) { Seconds = 0 };
        double FirstAlpha(double seconds)
        {
            painter.Clear();
            painter.Seconds = seconds;
            Drawing.DrawVisuals(painter);
            return painter.Calls.OfType<RectangleCall>()
                .Where(call => call.Fill is { } fill && fill.R == LcdDrawing.Ink.R)
                .Where(call => Math.Abs(call.Rectangle.X - (LcdLook.Eight2.FirstCell.X * LcdLook.Mil)) < 1e-6)
                .Select(call => call.Fill!.Value.A / 255.0 / 0.94).DefaultIfEmpty(0).First();
        }

        // Frames 10 ms apart, as at 100 frames a second: the change shows at the frame drawn at 1 s, then the dot moves.
        double Play(double from, double to)
        {
            var alpha = 0.0;
            for (var seconds = from; seconds <= to + 1e-9; seconds += 0.01)
                alpha = FirstAlpha(seconds);
            return alpha;
        }

        Play(0, 0.99);
        reading[Layout.Offset("dots")] = 0x10;
        painter.Reading = reading;
        Assert.Equal(0, Play(1, 1), 0.01);
        Assert.Equal(0.5, Play(1.01, 1.075), 0.1);
        Assert.Equal(1, Play(1.085, 1.99), 0.01);

        reading[Layout.Offset("dots")] = 0;
        painter.Reading = reading;
        Assert.Equal(1, Play(2, 2), 0.01);
        Assert.Equal(0.5, Play(2.01, 2.1), 0.1);
        Assert.Equal(0, Play(2.11, 2.5), 0.01);
    }
}
