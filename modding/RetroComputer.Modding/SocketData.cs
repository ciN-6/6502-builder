namespace RetroComputer.Modding;

/// <summary>
/// A socket that holds one programmable chip apart from the circuit, such as the programmer's ZIF socket: a chip in it
/// is on no net and does not run; the game reads and writes its non-volatile memory there (<see cref="PartData.Content"/>).
/// It holds a DIP of its width with at most its pins, pin 1 bottom left as on a breadboard.
/// </summary>
public sealed record SocketData
{
    /// <param name="pinCount">How many pins it holds at most: an even number, at least 2.</param>
    /// <param name="width">The distance between its rows.</param>
    /// <param name="xMils">Where a chip's pin 1 sits, to the right of the part's origin, in thousandths of an inch.</param>
    /// <param name="yMils">Where a chip's pin 1 sits, below the part's origin, in thousandths of an inch.</param>
    /// <exception cref="ArgumentOutOfRangeException">The pin count is not even or less than 2.</exception>
    public SocketData(int pinCount, DipWidth width, int xMils, int yMils)
    {
        if (pinCount < 2 || pinCount % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(pinCount), pinCount, "A socket holds an even number of pins, at least 2.");
        PinCount = pinCount;
        Width = width;
        XMils = xMils;
        YMils = yMils;
    }

    /// <summary>How many pins it holds at most.</summary>
    public int PinCount { get; }

    /// <summary>The distance between its rows.</summary>
    public DipWidth Width { get; }

    /// <summary>Where a chip's pin 1 sits, to the right of the part's origin.</summary>
    public int XMils { get; }

    /// <summary>Where a chip's pin 1 sits, below the part's origin.</summary>
    public int YMils { get; }

    /// <summary>Whether a part fits in it: a DIP of its width with at most its pins.</summary>
    public bool Fits(PartData part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Package is DipPackage dip && dip.Width == Width && dip.PinCount <= PinCount;
    }
}
