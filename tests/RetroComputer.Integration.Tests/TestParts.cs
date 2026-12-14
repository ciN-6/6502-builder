using RetroComputer.Game;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>Test parts registered as the mod loader will register real ones.</summary>
internal static class TestParts
{
    /// <summary>How many holes <see cref="Board"/> has, <c>h0</c> to <c>h999</c>, each on its own.</summary>
    public const int BoardHoles = 1000;

    /// <summary>A board: strips <c>a1</c>–<c>a4</c> and <c>b1</c>–<c>b4</c>, and holes <c>h0</c>–<c>h999</c> joined to nothing.</summary>
    public static readonly PartData Board = new(
        "test.board", "test.part.board", [], new BoardPackage(), new Money(500),
        holes:
        [
            new("a1", 0, 0), new("a2", 100, 0), new("a3", 200, 0), new("a4", 300, 0),
            new("b1", 0, 100), new("b2", 100, 100), new("b3", 200, 100), new("b4", 300, 100),
            .. Enumerable.Range(0, BoardHoles).Select(hole => new HoleData($"h{hole}", hole * 100, 1000)),
        ],
        holeGroups: [new(["a1", "a2", "a3", "a4"]), new(["b1", "b2", "b3", "b4"])]);

    /// <summary>A wire.</summary>
    public static readonly PartData Wire = new("test.wire", "test.part.wire", [], new BoardPackage(), new Money(10));

    /// <summary>Drives OUT high, an off-board module.</summary>
    public static readonly PartData High = new(
        "test.high", "test.part.high", [new(1, "OUT", PinKind.PushPull)], new ModulePackage(1), new Money(100));

    /// <summary>Drives Y with the opposite of A, in a two-pin DIP: A, Y.</summary>
    public static readonly PartData Inverter = new(
        "test.inverter", "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "Y", PinKind.PushPull)],
        new DipPackage(2, DipWidth.Narrow), new Money(100));

    public static PartRegistry Registry()
    {
        var registry = new PartRegistry();
        registry.Register(Board);
        registry.Register(Wire);
        registry.Register(High, () => new HighChip());
        registry.Register(Inverter, () => new InverterChip());
        return registry;
    }

    public static Career Career(int wires = 10)
    {
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Board.Id);
        career.Inventory.Add(Wire.Id, wires);
        career.Inventory.Add(High.Id);
        career.Inventory.Add(Inverter.Id, 2);
        return career;
    }

    private sealed class HighChip : IChip
    {
        public void OnInputsChanged(IChipContext context) => context.Drive(1, NetValue.Strong1);

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class InverterChip : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            var a = context.Read(1);
            context.Drive(2, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
