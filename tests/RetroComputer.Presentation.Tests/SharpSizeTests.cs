using RetroComputer.Presentation.Look;

namespace RetroComputer.Presentation.Tests;

/// <summary>The size pixel lettering takes: the multiple of 16 screen pixels nearest to what Zoom and screen scale ask.</summary>
public sealed class SharpSizeTests
{
    [Theory]
    [InlineData(16, 50, 1.0, 16)]
    [InlineData(16, 100, 1.0, 16)]
    [InlineData(16, 150, 1.0, 16)]
    [InlineData(16, 160, 1.0, 32)]
    [InlineData(16, 200, 1.0, 32)]
    [InlineData(32, 50, 1.0, 16)]
    [InlineData(32, 100, 1.0, 32)]
    [InlineData(32, 150, 1.0, 48)]
    [InlineData(32, 160, 1.0, 48)]
    [InlineData(48, 100, 1.0, 48)]
    public void At_a_hundred_percent_screen_scale_the_size_is_a_multiple_of_sixteen_and_never_below(
        double baseSize, int zoom, double scale, double expected) =>
        Assert.Equal(expected, SharpSize.Of(baseSize, zoom, scale));

    [Theory]
    [InlineData(16, 100)]
    [InlineData(16, 150)]
    [InlineData(16, 160)]
    [InlineData(32, 70)]
    [InlineData(16, 200)]
    public void At_a_screen_scale_of_one_and_a_quarter_the_size_is_a_whole_number_of_sixteen_screen_pixels(double baseSize, int zoom)
    {
        var size = SharpSize.Of(baseSize, zoom, 1.25);

        var screenPixels = size * 1.25;
        Assert.Equal(0, screenPixels % 16, 6);
        Assert.True(screenPixels >= 16 - 1e-9);
    }

    [Fact]
    public void At_a_screen_scale_of_one_and_a_quarter_sixteen_becomes_twelve_point_eight() =>
        Assert.Equal(12.8, SharpSize.Of(16, 100, 1.25), 9);

    [Fact]
    public void A_tie_goes_to_the_size_below()
    {
        // 150% of 16 is 24 screen pixels, as far from 16 as from 32.
        Assert.Equal(16, SharpSize.Of(16, 150, 1.0));
        // 4 x 16 = 64 and 5 x 16 = 80: 72 is a tie too.
        Assert.Equal(64, SharpSize.Of(48, 150, 1.0));
    }

    [Fact]
    public void A_screen_scale_of_two_keeps_sixteen_device_independent_pixels_at_zoom_a_hundred() =>
        Assert.Equal(16, SharpSize.Of(16, 100, 2.0));
}
