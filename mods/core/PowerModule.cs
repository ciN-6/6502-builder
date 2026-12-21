using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The 5 V power module: a small ready-made board with two pins, +5 V and ground, 100 mils apart in one row. It lies
/// loose or plugs in like any other part, and the player wires it to the rails of the <see cref="Breadboard"/>. While
/// the workbench is switched on it drives +5 V strongly high and GND strongly low, and its LED is lit. It has no supply
/// pin of its own: it is the supply.
/// </summary>
public sealed class PowerModule : IChip
{
    /// <summary>Its pins: +5 V, then ground.</summary>
    public const int Plus = 1, Ground = 2;

    /// <summary>The index of its one visual channel, its power LED.</summary>
    public const int PowerLight = 0;

    /// <summary>The data of the part, as its data file <c>parts/power-module.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.power-module",
        "core.part.power-module",
        [
            new(Plus, "+5V", PinKind.PushPull),
            new(Ground, "GND", PinKind.PushPull),
        ],
        new ModulePackage(2),
        new Money(300),
        visualChannels: [new VisualChannelData("power")],
        drawing: new PowerModuleDrawing());

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        context.Drive(Plus, NetValue.Strong1);
        context.Drive(Ground, NetValue.Strong0);
        context.SetVisual(PowerLight, 1);
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
