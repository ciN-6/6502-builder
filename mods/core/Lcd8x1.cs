using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The 8×1 LCD, <c>core.lcd-8x1</c>, after the Newhaven NHD-0108BZ-RN-GBW: a small board with its ST7066U controller
/// (<see cref="St7066U"/>) behind a 2×7 header, wired by its pins like the Arduino Mega. Its pins, in the order of the
/// data sheet: VSS, VDD, V0 (the contrast), RS, R/W, E, DB0 to DB7. It shows the first 8 of the 80 characters of the
/// controller's memory, moved by the display shift.
/// </summary>
public sealed class Lcd8x1 : IChip
{
    /// <summary>Its window: 8 columns, one row.</summary>
    public const int Columns = 8, Rows = 1;

    /// <summary>The layout of its reading (see <see cref="St7066U"/>).</summary>
    public static ReadingLayout Reading { get; } = new St7066U(Columns, Rows).Layout;

    /// <summary>
    /// The resistance of the ladder that ties V0 to VDD inside the module, in ohms: with V0 left in the air the contrast is
    /// 0 and the screen is blank; a potentiometer to the ground sets the contrast against it.
    /// </summary>
    public const double ContrastLadderOhms = 11_000;

    /// <summary>The voltage the contrast ladder is tied to: VDD, which is 5 V in the game.</summary>
    public const double LadderVolts = 5;

    /// <summary>The index of its one analog element, the contrast ladder.</summary>
    public const int ContrastLadder = 0;

    /// <summary>
    /// Its board, 61 × 24.2 mm, and its 2×7 header in the strip of 8 mm on the left that carries the connector: the odd pins
    /// in the first column, the even ones beside them, from the top.
    /// </summary>
    public static HeaderPackage Board { get; } = new(LcdLook.Eight1.BoardWidthMils, LcdLook.Eight1.BoardHeightMils,
    [
        new PinHeader(80, 177, HeaderDirection.Down, [1, 3, 5, 7, 9, 11, 13]),
        new PinHeader(180, 177, HeaderDirection.Down, [2, 4, 6, 8, 10, 12, 14]),
    ]);


    /// <summary>The data of the part, as its data file <c>parts/lcd-8x1.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.lcd-8x1",
        "core.part.lcd-8x1",
        [
            new(1, "VSS", PinKind.Ground), new(2, "VDD", PinKind.Power), new(3, "V0", PinKind.Analog),
            new(4, "RS", PinKind.Input), new(5, "R/W", PinKind.Input), new(6, "E", PinKind.Input) { Edge = St7066U.EnableThresholds },
            new(7, "DB0", PinKind.Bidirectional), new(8, "DB1", PinKind.Bidirectional),
            new(9, "DB2", PinKind.Bidirectional), new(10, "DB3", PinKind.Bidirectional),
            new(11, "DB4", PinKind.Bidirectional), new(12, "DB5", PinKind.Bidirectional),
            new(13, "DB6", PinKind.Bidirectional), new(14, "DB7", PinKind.Bidirectional),
        ],
        Board,
        new Money(850),
        reading: Reading,
        drawing: new LcdDrawing(LcdLook.Eight1, Reading),
        analogElements: [new SourceElementData(St7066U.V0, 1 / ContrastLadderOhms, LadderVolts)]);

    private readonly St7066U _controller = new(Columns, Rows);

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context) => _controller.PowerOn(context);

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context) => _controller.InputsChanged(context);

    /// <inheritdoc/>
    public void OnFalsePulse(IChipContext context, int pin) => _controller.FalsePulse(context, pin);

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
