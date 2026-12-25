using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The 8×2 LCD, <c>core.lcd-8x2</c>, after the Newhaven NHD-0208BZ-FL-YBW: the 8×1's twin (<see cref="Lcd8x1"/>), with the
/// same ST7066U controller (<see cref="St7066U"/>) and the same 14 pins in the same order, but a window of two rows and a
/// yellow-green backlight. Its pins 15 and 16, A and K, are the backlight's two pads at the right edge of the board, out of
/// the connector.
/// </summary>
/// <remarks>
/// The backlight is a named analog element (<see cref="Backlight"/>): a one-way element from A to K with a threshold of
/// 3.8 V and 5 Ω inside, which stands 90 mA (<see cref="MaxAmperes"/>, the data sheet's maximum). It has no resistor of its
/// own: with 15 Ω in series it takes 60 mA from 5 V, with 220 Ω about 5 mA, and straight between the 5 V rails 240 mA, which
/// burns it out after 0.6 s. Burnt out it lets nothing through and stays dark, but the controller goes on: the screen keeps its
/// text and obeys. Its visual channel, <see cref="BacklightChannel"/>, follows the current (<see cref="BrightnessAt"/>).
/// </remarks>
public sealed class Lcd8x2 : IChip
{
    /// <summary>Its window: 8 columns, two rows.</summary>
    public const int Columns = 8, Rows = 2;

    /// <summary>The layout of its reading (see <see cref="St7066U"/>).</summary>
    public static ReadingLayout Reading { get; } = new St7066U(Columns, Rows).Layout;

    /// <summary>The pins of the backlight: its anode, then its cathode, after the 14 of the connector.</summary>
    public const int Anode = 15, Cathode = 16;

    /// <summary>The index of its analog element that ties V0 to VDD, as in the 8×1.</summary>
    public const int ContrastLadder = Lcd8x1.ContrastLadder;

    /// <summary>The index of its analog element that is the backlight.</summary>
    public const int Backlight = 1;

    /// <summary>The index of its one visual channel, the backlight's brightness.</summary>
    public const int BacklightChannel = 0;

    /// <summary>The voltage from A to K below which nothing goes through.</summary>
    public const double ThresholdVolts = 3.8;

    /// <summary>The resistance of the backlight inside the module, in ohms.</summary>
    public const double InternalOhms = 5;

    /// <summary>The most current the backlight stands, in amperes: 90 mA, the data sheet's maximum.</summary>
    public const double MaxAmperes = 0.090;

    /// <summary>The current at which the backlight shines fully, in amperes: 60 mA, the data sheet's typical value.</summary>
    public const double FullAmperes = 0.060;

    /// <summary>The key of the backlight's name: a whole name, which the announcement of its burn-out shows alone.</summary>
    public const string BacklightNameKey = "core.element.lcd-8x2-backlight";

    /// <summary>
    /// Its board, 58 × 32 mm. Its 2×7 header lies on the left of the screen, the odd pins in the first column and the even ones
    /// beside them, from the top; the pads A and K lie at the right edge, 2.5 mm from it, K 9.5 mm from the bottom and A 13 mm
    /// above it.
    /// </summary>
    public static HeaderPackage Board { get; } = new(LcdLook.Eight2.BoardWidthMils, LcdLook.Eight2.BoardHeightMils,
    [
        new PinHeader(69, 330, HeaderDirection.Down, [1, 3, 5, 7, 9, 11, 13]),
        new PinHeader(169, 330, HeaderDirection.Down, [2, 4, 6, 8, 10, 12, 14]),
        new PinHeader(2185, 374, HeaderDirection.Down, [Anode]),
        new PinHeader(2185, 886, HeaderDirection.Down, [Cathode]),
    ]);

    /// <summary>The data of the part, as its data file <c>parts/lcd-8x2.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.lcd-8x2",
        "core.part.lcd-8x2",
        [
            new(1, "VSS", PinKind.Ground), new(2, "VDD", PinKind.Power), new(3, "V0", PinKind.Analog),
            new(4, "RS", PinKind.Input), new(5, "R/W", PinKind.Input), new(6, "E", PinKind.Input) { Edge = St7066U.EnableThresholds },
            new(7, "DB0", PinKind.Bidirectional), new(8, "DB1", PinKind.Bidirectional),
            new(9, "DB2", PinKind.Bidirectional), new(10, "DB3", PinKind.Bidirectional),
            new(11, "DB4", PinKind.Bidirectional), new(12, "DB5", PinKind.Bidirectional),
            new(13, "DB6", PinKind.Bidirectional), new(14, "DB7", PinKind.Bidirectional),
            new(Anode, "A", PinKind.Passive), new(Cathode, "K", PinKind.Passive),
        ],
        Board,
        new Money(800),
        reading: Reading,
        visualChannels: [new VisualChannelData("backlight")],
        drawing: new LcdDrawing(LcdLook.Eight2, Reading),
        analogElements:
        [
            new SourceElementData(St7066U.V0, 1 / Lcd8x1.ContrastLadderOhms, Lcd8x1.LadderVolts),
            new OneWayElementData(Anode, Cathode, ThresholdVolts, InternalOhms) { NameKey = BacklightNameKey, MaxAmperes = MaxAmperes },
        ]);

    /// <summary>How bright the backlight is with this current through it, in amperes: 0 with none, 1 at 60 mA, in proportion between.</summary>
    public static double BrightnessAt(double amperes) => Math.Clamp(amperes / FullAmperes, 0, 1);

    private readonly St7066U _controller = new(Columns, Rows);

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context)
    {
        _controller.PowerOn(context);
        context.SetVisual(BacklightChannel, 0);
    }

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        _controller.InputsChanged(context);
        context.SetVisual(BacklightChannel, BrightnessAt(context.Current(Backlight)));
    }

    /// <inheritdoc/>
    public void OnFalsePulse(IChipContext context, int pin) => _controller.FalsePulse(context, pin);

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
