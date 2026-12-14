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
}
