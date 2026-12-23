namespace RetroComputer.Presentation.Look;

/// <summary>
/// The size of pixel lettering: it is sharp only at a multiple of its 16-pixel grid, in screen pixels, so it takes the
/// multiple nearest to what the Zoom and the screen scale ask, and never less than one grid.
/// </summary>
public static class SharpSize
{
    /// <summary>The side of the pixel font's grid, in screen pixels.</summary>
    public const double Grid = 16;

    /// <summary>
    /// The font size, in device-independent pixels, that draws sharp: the multiple of 16 screen pixels nearest to
    /// <paramref name="baseSize"/> at <paramref name="zoomPercent"/> on a screen scaled by <paramref name="screenScale"/>,
    /// the lower one when two are as near, and 16 at least.
    /// </summary>
    /// <param name="baseSize">The size at Zoom 100% on a screen at 100%.</param>
    /// <param name="zoomPercent">The panel's Zoom, in percent.</param>
    /// <param name="screenScale">The screen's scale, such as 1.25 for Windows at 125%.</param>
    public static double Of(double baseSize, int zoomPercent, double screenScale)
    {
        if (screenScale <= 0)
            screenScale = 1;

        var screenPixels = baseSize * zoomPercent / 100.0 * screenScale;
        // Ceiling of (x - 1/2) rounds half down; the small margin absorbs the error of the products above.
        var grids = Math.Max(1, Math.Ceiling(screenPixels / Grid - 0.5 - 1e-9));
        return grids * Grid / screenScale;
    }
}
