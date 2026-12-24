using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>What the oscilloscope's front draws of a capture.</summary>
public sealed class OscilloscopeDrawingTests
{
    private const int Ms1 = 18;

    /// <summary>A square wave of CH1 from 0 to 5 V, its rising edges in the columns 0, 100, 200…</summary>
    private static RecordingPainter Drawn()
    {
        var reading = new double[Oscilloscope.Reading.Size];
        reading[Oscilloscope.Reading.Offset("capture")] = 1;
        var (low, high) = (Oscilloscope.Reading.Offset("ch1-min"), Oscilloscope.Reading.Offset("ch1-max"));
        for (var k = 0; k < Oscilloscope.Columns; k++)
        {
            reading[low + k] = k % 100 is > 0 and <= 50 ? 5 : 0;
            reading[high + k] = k % 100 < 51 ? 5 : 0;
        }

        var controls = Oscilloscope.Data.Controls.Select(control => control.InitialValue).ToArray();
        controls[Oscilloscope.TimeBase] = Ms1;
        var painter = new RecordingPainter(controls: controls, reading: reading);
        new OscilloscopeDrawing().DrawVisuals(painter);
        return painter;
    }

    private static List<PaintPoint> Trace(RecordingPainter painter, PaintColor colour) =>
    [
        .. painter.Calls.OfType<PathCall>().First(call => call.Stroke?.Colour == colour).Path.Segments
            .Select(segment => segment is MoveTo move ? move.To : ((LineTo)segment).To),
    ];

    [Fact]
    public void An_edge_in_the_first_column_is_drawn_from_the_level_before_it_to_the_level_after_it()
    {
        var points = Trace(Drawn(), OscilloscopeDrawing.Channel1);

        // It rises and stays up: it starts low, and never goes back down to come up again.
        var (start, end) = (points[0], points[1]);
        Assert.True(start.Y > end.Y, "a rising edge starts at its low level");
        Assert.All(points.Skip(1).Take(90), point => Assert.Equal(end.Y, point.Y));
    }

    [Fact]
    public void The_0_V_markers_are_beside_the_screen_where_they_cannot_be_taken_for_a_trace()
    {
        var painter = Drawn();

        Assert.DoesNotContain(painter.Calls.OfType<LineCall>(), line =>
            (line.Stroke.Colour == OscilloscopeDrawing.Channel1 || line.Stroke.Colour == OscilloscopeDrawing.Channel2)
            && Math.Max(line.From.X, line.To.X) > OscilloscopeDrawing.Screen.X);
        foreach (var colour in new[] { OscilloscopeDrawing.Channel1, OscilloscopeDrawing.Channel2 })
        {
            var marker = painter.Calls.OfType<PathCall>().Single(call => call.Fill == colour);
            Assert.All(marker.Path.Segments.OfType<LineTo>(), line => Assert.True(line.To.X <= OscilloscopeDrawing.Screen.X));
        }
    }
}
