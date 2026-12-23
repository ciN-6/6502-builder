using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Where a package puts its pins and its body, in thousandths of an inch from the part's origin
/// (<see cref="IPainter"/>): a DIP's pin 1 bottom left, the numbering going right along the bottom row and
/// back along the top one; a module's pins in a row, its board above them; an instrument's board from its top left
/// corner, its pins in its headers; a part with two leads from its
/// first lead; a part with holes around its holes.
/// </summary>
public static class PackageGeometry
{
    private const int Pitch = Package.PinPitchMils;

    /// <summary>How far apart the two leads of a part are drawn while they are planted nowhere.</summary>
    public const int UnplantedLeadSpan = PinLayout.UnplantedLeadSpan;

    /// <summary>Where each pin is, pin <c>n</c> at index <c>n − 1</c>, when it is planted nowhere.</summary>
    public static PaintPoint[] PinOffsets(PartData data) => PinLayout.Offsets(data);

    /// <summary>How much higher than its controls a module's board goes, for its name.</summary>
    public const int ModuleNameMargin = 160;

    /// <summary>
    /// The board of a module: above its pins, wide enough for them, and grown to hold the controls the part's data
    /// places on it with a margin around them, and its name above them.
    /// </summary>
    private static PaintRectangle ModuleBoard(PartData data, ModulePackage module)
    {
        var board = new PaintRectangle(-Pitch, -7 * Pitch, (module.PinCount + 1) * Pitch, 7 * Pitch - 60);
        var placed = false;
        foreach (var control in data.Controls)
        {
            if (control.Bounds is not { } bounds)
                continue;
            var around = bounds.Inflate(60);
            var (left, top) = (Math.Min(board.X, around.X), Math.Min(board.Y, around.Y));
            var (right, bottom) = (Math.Max(board.Right, around.Right), Math.Max(board.Bottom, around.Bottom));
            board = new PaintRectangle(left, top, right - left, bottom - top);
            placed = true;
        }

        return placed ? board with { Y = board.Y - ModuleNameMargin, Height = board.Height + ModuleNameMargin } : board;
    }

    /// <summary>
    /// The rectangle the part's body covers, from its origin; for a part with two leads, around the leads
    /// at <paramref name="pins"/>, where they are planted.
    /// </summary>
    public static PaintRectangle Body(PartData data, IReadOnlyList<PaintPoint> pins, string? grade = null)
    {
        switch (data.Package)
        {
            case DipPackage dip:
            {
                var length = (dip.PinCount / 2 - 1) * Pitch;
                var rows = dip.Width.RowSpacingMils();
                return new PaintRectangle(-Pitch / 2.0, -rows + 45, length + Pitch, rows - 90);
            }
            case ModulePackage module:
                return ModuleBoard(data, module);
            case HeaderPackage headers:
                return new PaintRectangle(0, 0, headers.WidthMils, headers.HeightMils);
            case PinPatternPackage pattern:
                return pattern.Body;
            case TwoLeadPackage when pins.Count == 2:
                return PaintRectangle.Between(pins[0], pins[1]).Inflate(60);
        }

        var holes = data.HolesAt(grade);
        if (holes.Count == 0)
            return new PaintRectangle(-Pitch, -Pitch, 2 * Pitch, 2 * Pitch);

        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var hole in holes)
        {
            left = Math.Min(left, hole.XMils);
            top = Math.Min(top, hole.YMils);
            right = Math.Max(right, hole.XMils);
            bottom = Math.Max(bottom, hole.YMils);
        }

        return new PaintRectangle(left, top, right - left, bottom - top).Inflate(1.5 * Pitch);
    }
}
