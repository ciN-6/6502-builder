using RetroComputer.Modding;

namespace RetroComputer.Simulation.Tests;

/// <summary>Small parts written for the engine's tests, the way a modder would write theirs.</summary>
internal static class TestParts
{
    /// <summary>A bench supply: pin 1 drives a strong 1, pin 2 a strong 0.</summary>
    public static readonly PartData SupplyData = new(
        "test.supply", "test.part.supply",
        [new(1, "+5V", PinKind.PushPull), new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1));

    public static readonly PartData TieData = new(
        "test.tie", "test.part.tie",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(1));

    /// <summary>A tie in a two-pin DIP: pin 1 drives, pin 2 is not connected.</summary>
    public static readonly PartData TieDipData = new(
        "test.tie-dip", "test.part.tie-dip",
        [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(1));
}

/// <summary>Drives a strong 1 on pin 1 and a strong 0 on pin 2.</summary>
internal sealed class Supply : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        context.Drive(1, NetValue.Strong1);
        context.Drive(2, NetValue.Strong0);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>Drives OUT with a fixed value.</summary>
internal sealed class Tie(NetValue value) : IChip
{
    public void OnInputsChanged(IChipContext context) => context.Drive(1, value);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
