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

    /// <summary>Its board, and its 2×7 header on the left: the odd pins in the first column, the even ones beside them.</summary>
    public static HeaderPackage Board { get; } = new(2300, 1300,
    [
        new PinHeader(100, 300, HeaderDirection.Down, [1, 3, 5, 7, 9, 11, 13]),
        new PinHeader(200, 300, HeaderDirection.Down, [2, 4, 6, 8, 10, 12, 14]),
    ]);

    /// <summary>The data of the part, as its data file <c>parts/lcd-8x1.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.lcd-8x1",
        "core.part.lcd-8x1",
        [
            new(1, "VSS", PinKind.Ground), new(2, "VDD", PinKind.Power), new(3, "V0", PinKind.Analog),
            new(4, "RS", PinKind.Input), new(5, "R/W", PinKind.Input), new(6, "E", PinKind.Input),
            new(7, "DB0", PinKind.Bidirectional), new(8, "DB1", PinKind.Bidirectional),
            new(9, "DB2", PinKind.Bidirectional), new(10, "DB3", PinKind.Bidirectional),
            new(11, "DB4", PinKind.Bidirectional), new(12, "DB5", PinKind.Bidirectional),
            new(13, "DB6", PinKind.Bidirectional), new(14, "DB7", PinKind.Bidirectional),
        ],
        Board,
        new Money(850),
        reading: Reading);

    private readonly St7066U _controller = new(Columns, Rows);

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context) => _controller.PowerOn(context);

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context) => _controller.InputsChanged(context);

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
