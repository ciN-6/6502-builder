using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The 5 V power module, which plugs into both pairs of rails at one end of the <see cref="Breadboard"/>:
/// its +5 V pins drive the + rails and its GND pins the − rails, strongly, while the workbench is
/// switched on. It has no supply pin of its own: it is the supply.
/// </summary>
public sealed class PowerModule : IChip
{
    /// <summary>The pins: +5 V and GND into the top rails, then +5 V and GND into the bottom ones.</summary>
    public const int TopPlus = 1, TopMinus = 2, BottomPlus = 3, BottomMinus = 4;

    /// <summary>The breadboard holes its pins plug into, pin 1 first: the first hole of each rail.</summary>
    public static IReadOnlyList<string> RailHoles { get; } = ["tp1", "tn1", "bp1", "bn1"];

    /// <summary>The data of the part, as its data file <c>parts/power-module.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.power-module",
        "core.part.power-module",
        [
            new(TopPlus, "+5V", PinKind.PushPull),
            new(TopMinus, "GND", PinKind.PushPull),
            new(BottomPlus, "+5V", PinKind.PushPull),
            new(BottomMinus, "GND", PinKind.PushPull),
        ],
        new ModulePackage(4),
        new Money(300));

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        context.Drive(TopPlus, NetValue.Strong1);
        context.Drive(TopMinus, NetValue.Strong0);
        context.Drive(BottomPlus, NetValue.Strong1);
        context.Drive(BottomMinus, NetValue.Strong0);
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
