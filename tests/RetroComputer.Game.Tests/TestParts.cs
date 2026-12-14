using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>Small parts written for the rules layer's tests, registered as the mod loader will register real ones.</summary>
internal static class TestParts
{
    /// <summary>A small board: holes <c>a1</c> to <c>a4</c> on one strip, <c>b1</c> to <c>b4</c> on another, <c>c1</c> joined to nothing.</summary>
    public static readonly PartData Board = new(
        "test.board", "test.part.board", [], new BoardPackage(), new Money(500),
        holes:
        [
            new("a1", 0, 0), new("a2", 100, 0), new("a3", 200, 0), new("a4", 300, 0),
            new("b1", 0, 100), new("b2", 100, 100), new("b3", 200, 100), new("b4", 300, 100),
            new("c1", 0, 200),
        ],
        holeGroups: [new(["a1", "a2", "a3", "a4"]), new(["b1", "b2", "b3", "b4"])]);

    /// <summary>A wire: no pins of its own; its ends plug into holes or onto pins. The contract has no wire package yet.</summary>
    public static readonly PartData Wire = new("test.wire", "test.part.wire", [], new BoardPackage(), new Money(10));

    /// <summary>Drives OUT high, in a two-pin DIP: OUT, NC.</summary>
    public static readonly PartData High = new(
        "test.high", "test.part.high",
        [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(100));

    /// <summary>Drives OUT low, an off-board module.</summary>
    public static readonly PartData Low = new(
        "test.low", "test.part.low",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(100));

    /// <summary>Drives Y with the opposite of A, in a two-pin DIP: A, Y.</summary>
    public static readonly PartData Inverter = new(
        "test.inverter", "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "Y", PinKind.PushPull)],
        new DipPackage(2, DipWidth.Narrow), new Money(100));

    /// <summary>Drives eight pins with bits drawn from the seed at power-on, then toggles them each microsecond.</summary>
    public static readonly PartData Noise = new(
        "test.noise", "test.part.noise",
        [.. Enumerable.Range(1, 8).Select(pin => new PinData(pin, $"Q{pin}", PinKind.PushPull))],
        new ModulePackage(8), new Money(100));

    /// <summary>A part that throws when its input goes high: IN.</summary>
    public static readonly PartData Thrower = new(
        "test.thrower", "test.part.thrower",
        [new(1, "IN", PinKind.Input)],
        new ModulePackage(1), new Money(100));

    /// <summary>A part with grades and a selector of three positions.</summary>
    public static readonly PartData Knob = new(
        "test.knob", "test.part.knob",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), default,
        grades: [new("cheap", "test.grade.cheap", new Money(100)), new("good", "test.grade.good", new Money(300))],
        controls: [new ControlData("mode", "test.control.mode", ControlKind.Selector, ["test.mode.a", "test.mode.b", "test.mode.c"])]);

    /// <summary>A registry holding every test part.</summary>
    public static PartRegistry Registry()
    {
        var registry = new PartRegistry();
        registry.Register(Board);
        registry.Register(Wire);
        registry.Register(High, () => new Tie(NetValue.Strong1));
        registry.Register(Low, () => new Tie(NetValue.Strong0));
        registry.Register(Inverter, () => new InverterChip());
        registry.Register(Noise, () => new NoiseChip());
        registry.Register(Thrower, () => new ThrowerChip());
        registry.Register(Knob, () => new Tie(NetValue.Strong0));
        return registry;
    }

    /// <summary>A career with a few copies of each test part.</summary>
    public static Career Career()
    {
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Board.Id, 2);
        career.Inventory.Add(Wire.Id, 10);
        career.Inventory.Add(High.Id, 2);
        career.Inventory.Add(Low.Id, 2);
        career.Inventory.Add(Inverter.Id, 2);
        career.Inventory.Add(Noise.Id, 1);
        career.Inventory.Add(Thrower.Id, 1);
        career.Inventory.Add(Knob.Id, 1);
        return career;
    }
}

internal sealed class Tie(NetValue value) : IChip
{
    public void OnInputsChanged(IChipContext context) => context.Drive(1, value);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

internal sealed class InverterChip : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        var a = context.Read(1);
        context.Drive(2, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

internal sealed class NoiseChip : IChip
{
    private int _bits;

    public void OnPowerOn(IChipContext context)
    {
        _bits = context.Random.NextInt32(256);
        context.Schedule(1000, 0);
    }

    public void OnInputsChanged(IChipContext context) => Drive(context);

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        _bits ^= 1 << context.Random.NextInt32(8);
        Drive(context);
        context.Schedule(1000, 0);
    }

    private void Drive(IChipContext context)
    {
        for (var pin = 1; pin <= 8; pin++)
            context.Drive(pin, (_bits & (1 << (pin - 1))) != 0 ? NetValue.Strong1 : NetValue.Strong0);
    }
}

internal sealed class ThrowerChip : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        if (context.Read(1).IsHigh())
            throw new InvalidOperationException("A part's bug.");
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
