using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.View.Tests;

/// <summary>
/// A fake client of the three channels, standing where the logic thread will: a real <see cref="LogicLoop"/>
/// run by hand, one slice each time the view takes a snapshot, every command it is sent recorded. It starts
/// with no career, as the game does; New career makes one with <paramref name="newCareer"/>.
/// </summary>
internal sealed class FakeChannels(PartRegistry registry, Func<Career> newCareer) : ILogicChannels
{
    private readonly LogicLoop _loop = new(registry, career: null, newCareer: newCareer);

    public List<Command> Sent { get; } = [];

    /// <summary>How many snapshots the view asked for.</summary>
    public int Requests { get; private set; }

    public void Send(Command command)
    {
        Sent.Add(command);
        _loop.Send(command);
    }

    public void RequestSnapshot()
    {
        Requests++;
        _loop.RequestSnapshot();
    }

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        _loop.RunSlice();
        return _loop.TryTakeSnapshot(out snapshot);
    }

    public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _loop.TryTakeEvent(out gameEvent);
}

/// <summary>Parts of the tests, beside the core Breadboard.</summary>
internal static class TestParts
{
    public static readonly PartData Chip = new(
        "test.chip", "test.part.chip", Pins(14), new DipPackage(14, DipWidth.Narrow), new Money(100));

    public static readonly PartData Inverter = new(
        "test.inverter", "test.part.inverter", Pins(14), new DipPackage(14, DipWidth.Narrow), new Money(100));

    public static readonly PartData Counter = new(
        "test.counter", "test.part.counter", Pins(16), new DipPackage(16, DipWidth.Narrow), new Money(100));

    public static readonly PartData Wire = new("test.wire", "test.part.wire", [], new WirePackage(), new Money(5));

    public static readonly PartData Cable = new("test.cable", "test.part.cable", [], new WirePackage(4), new Money(75));

    public static readonly PartData Resistor = new(
        "test.resistor", "test.part.resistor", Pins(2), new TwoLeadPackage(), new Money(2));

    public static readonly PartData Module = new(
        "test.module", "test.part.module", Pins(4), new ModulePackage(4), new Money(300));

    /// <summary>A DIP whose drawing covers it in red, then throws.</summary>
    public static readonly PartData Throwing = new(
        "test.throwing", "test.part.throwing", Pins(8), new DipPackage(8, DipWidth.Narrow), new Money(1), drawing: new ThrowingDrawing());

    public static readonly PaintColor Red = new(255, 0, 0);

    public const string Names = """
        {
          "test.part.chip": "74HC00",
          "test.part.inverter": "74HC04",
          "test.part.counter": "74HC161",
          "test.part.wire": "Jumper wire",
          "test.part.cable": "Ribbon cable",
          "test.part.resistor": "Resistor",
          "test.part.throwing": "Broken",
          "test.part.module": "Clock module"
        }
        """;

    public static PartRegistry Registry()
    {
        var registry = new PartRegistry();
        foreach (var part in (PartData[])[Breadboard.Data, Chip, Inverter, Counter, Wire, Cable, Resistor, Throwing, Module])
            registry.Register(part);
        return registry;
    }

    public static Career Career()
    {
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Breadboard.Data.Id);
        career.Inventory.Add(Chip.Id, 3);
        career.Inventory.Add(Inverter.Id, 2);
        career.Inventory.Add(Counter.Id, 2);
        career.Inventory.Add(Wire.Id, 40);
        career.Inventory.Add(Cable.Id, 3);
        career.Inventory.Add(Resistor.Id, 4);
        career.Inventory.Add(Throwing.Id);
        career.Inventory.Add(Module.Id, 4);
        return career;
    }

    private static PinData[] Pins(int count) =>
        [.. Enumerable.Range(1, count).Select(pin => new PinData(pin, $"P{pin}", PinKind.NotConnected))];

    private sealed class ThrowingDrawing : IPartDrawing
    {
        public void Draw(IPainter painter)
        {
            painter.Rectangle(new PaintRectangle(-100, -400, 600, 500), Red);
            throw new InvalidOperationException("A bug in a mod's drawing.");
        }
    }
}
