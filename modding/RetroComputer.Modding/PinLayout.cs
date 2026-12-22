namespace RetroComputer.Modding;

/// <summary>
/// Where a package puts its pins, in thousandths of an inch from the part's origin (<see cref="IPainter"/>), when the part
/// is planted nowhere: a DIP's pin 1 bottom left, the numbering going right along the bottom row and back along the top
/// one; a module's pins in a row; an instrument's pins in its headers; a part with two leads from its first lead. The rules
/// layer reads it to check that the ends of a cable are straight rows, and the view draws the pins there.
/// </summary>
public static class PinLayout
{
    private const int Pitch = Package.PinPitchMils;

    /// <summary>How far apart the two leads of a part are drawn while they are planted nowhere.</summary>
    public const int UnplantedLeadSpan = 4 * Pitch;

    /// <summary>Where each pin is, pin <c>n</c> at index <c>n − 1</c>, when it is planted nowhere.</summary>
    public static PaintPoint[] Offsets(PartData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var pins = new PaintPoint[data.Pins.Count];
        switch (data.Package)
        {
            case DipPackage dip:
                var half = dip.PinCount / 2;
                var rows = dip.Width.RowSpacingMils();
                for (var pin = 1; pin <= dip.PinCount; pin++)
                    pins[pin - 1] = pin <= half ? new PaintPoint((pin - 1) * Pitch, 0) : new PaintPoint((dip.PinCount - pin) * Pitch, -rows);
                break;
            case ModulePackage:
                for (var pin = 1; pin <= pins.Length; pin++)
                    pins[pin - 1] = new PaintPoint((pin - 1) * Pitch, 0);
                break;
            case HeaderPackage headers:
                for (var pin = 1; pin <= pins.Length; pin++)
                    pins[pin - 1] = headers.PinOffset(pin);
                break;
            case PinPatternPackage pattern:
                for (var pin = 1; pin <= pins.Length; pin++)
                    pins[pin - 1] = pattern.Offsets[pin - 1];
                break;
            case TwoLeadPackage:
                pins[0] = new PaintPoint(0, 0);
                pins[1] = new PaintPoint(UnplantedLeadSpan, 0);
                break;
        }

        return pins;
    }
}
