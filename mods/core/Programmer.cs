using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The programmer: equipment beside the breadboard, a case with a ZIF socket of 28 contacts that holds a programmable
/// chip apart from the circuit, where the game reads and writes its bytes. It has no pins and no chip of its own.
/// </summary>
public static class Programmer
{
    /// <summary>Its socket: a wide DIP of up to 28 pins, pin 1 at (850, 1100) from the case's top left corner.</summary>
    public static SocketData Socket { get; } = new(28, DipWidth.Wide, 850, 1100);

    /// <summary>The data of the part, as its data file <c>parts/programmer.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.programmer",
        "core.part.programmer",
        [],
        new HeaderPackage(2600, 1500, []),
        new Money(3000),
        drawing: new ProgrammerDrawing(),
        isEquipment: true,
        socket: Socket);
}
