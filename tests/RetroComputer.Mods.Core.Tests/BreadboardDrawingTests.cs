using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The Breadboard draws, over its package, the colours of its rails and the names of its rows and columns.</summary>
public sealed class BreadboardDrawingTests
{
    private static RecordingPainter Drawn()
    {
        var painter = new RecordingPainter();
        Breadboard.Data.Drawing!.Draw(painter);
        return painter;
    }

    [Fact]
    public void Each_rail_has_a_line_of_its_colour_along_it_red_for_plus_and_blue_for_minus()
    {
        var lines = Drawn().Calls.OfType<LineCall>().ToList();

        Assert.Equal(4, lines.Count);
        Assert.Equal(2, lines.Count(line => line.Stroke.Colour == BreadboardDrawing.PlusRail));
        Assert.Equal(2, lines.Count(line => line.Stroke.Colour == BreadboardDrawing.MinusRail));
        Assert.All(lines, line => Assert.Equal(line.From.Y, line.To.Y));
    }

    [Fact]
    public void Rows_and_columns_are_named_as_printed_never_translated()
    {
        var texts = Drawn().Calls.OfType<TextCall>().Select(call => call.Text).ToList();

        Assert.All(texts, text => Assert.False(text.IsKey));
        Assert.Contains(texts, text => text.Text == "a");
        Assert.Contains(texts, text => text.Text == "j");
        Assert.Contains(texts, text => text.Text == "1");
        Assert.Contains(texts, text => text.Text == "60");
    }

    private static RecordingPainter DrawnPowered()
    {
        var painter = new RecordingPainter(grade: Breadboard.Data.Grade(Breadboard.PoweredGradeId));
        Breadboard.Data.Drawing!.Draw(painter);
        return painter;
    }

    [Fact]
    public void The_powered_grade_is_drawn_like_the_standard_with_two_more_rows_and_names_its_rails_at_their_ends()
    {
        var painter = DrawnPowered();
        var texts = painter.Calls.OfType<TextCall>().ToList();

        Assert.Equal(4, painter.Calls.OfType<LineCall>().Count());
        foreach (var row in "abcdefghijkl")
            Assert.Contains(texts, text => text.Text.Text == row.ToString());
        Assert.Equal(4, texts.Count(text => text.Text.Text == "+5V"));
        Assert.Equal(4, texts.Count(text => text.Text.Text == "GND"));
        Assert.All(texts, text => Assert.False(text.Text.IsKey));
    }

    [Fact]
    public void The_rail_names_are_printed_on_the_board_before_the_first_and_after_the_last_hole_of_their_rail()
    {
        var holes = Breadboard.Data.HolesAt(Breadboard.PoweredGradeId);
        var texts = DrawnPowered().Calls.OfType<TextCall>().Where(text => text.Text.Text is "+5V" or "GND").ToList();
        var (railFirst, railLast) = (holes.Where(hole => hole.Name.StartsWith("tp", StringComparison.Ordinal)).Min(hole => hole.XMils), holes.Where(hole => hole.Name.StartsWith("tp", StringComparison.Ordinal)).Max(hole => hole.XMils));

        Assert.Equal(8, texts.Count);
        Assert.All(texts, text => Assert.InRange(text.At.X, 0, (Breadboard.Columns - 1) * Package.PinPitchMils));
        Assert.All(texts.Where(text => text.At.X < 3000), text => Assert.True(text.At.X + 60 < railFirst));
        Assert.All(texts.Where(text => text.At.X > 3000), text => Assert.True(text.At.X - 60 > railLast));
    }

    [Fact]
    public void The_powered_grade_draws_no_led_and_the_standard_names_no_rail_level()
    {
        Assert.DoesNotContain(DrawnPowered().Calls, call => call is EllipseCall);
        Assert.DoesNotContain(Drawn().Calls.OfType<TextCall>(), text => text.Text.Text is "+5V" or "GND");
    }

    [Fact]
    public void The_powered_rows_sit_on_the_holes_of_the_grade()
    {
        var texts = DrawnPowered().Calls.OfType<TextCall>().ToList();
        var holes = Breadboard.Data.HolesAt(Breadboard.PoweredGradeId);

        foreach (var row in "abcdefghijkl")
        {
            var hole = holes.Single(hole => hole.Name == $"{row}1");
            Assert.Contains(texts, text => text.Text.Text == row.ToString() && text.At.Y == hole.YMils);
        }
    }
}
