using RetroComputer.Game;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Presentation.Tests;

/// <summary>Parts of every package, registered as the mod loader will register real ones, beside the core Breadboard.</summary>
internal static class TestParts
{
    public static readonly PartData Chip = new(
        "test.chip", "test.part.chip", Pins(14), new DipPackage(14, DipWidth.Narrow), new Money(100));

    public static readonly PartData WideChip = new(
        "test.wide-chip", "test.part.wide-chip", Pins(40), new DipPackage(40, DipWidth.Wide), new Money(900));

    public static readonly PartData Wire = new("test.wire", "test.part.wire", [], new WirePackage(), new Money(5));

    public static readonly PartData Cable = new("test.cable", "test.part.cable", [], new WirePackage(4), new Money(75));

    public static readonly PartData Resistor = new(
        "test.resistor", "test.part.resistor", Pins(2), new TwoLeadPackage(), new Money(2));

    /// <summary>A part whose two leads go at most six holes apart.</summary>
    public static readonly PartData ShortResistor = new(
        "test.short-resistor", "test.part.short-resistor", Pins(2), new TwoLeadPackage(maxSpan: 6), new Money(2));

    public static readonly PartData Module = new(
        "test.module", "test.part.module", Pins(4), new ModulePackage(4), new Money(300));

    public const string Names = """
        {
          "core.part.breadboard": "Breadboard",
          "test.part.chip": "74HC00",
          "test.part.wide-chip": "W65C02S",
          "test.part.wire": "Jumper wire",
          "test.part.cable": "Ribbon cable",
          "test.part.resistor": "Resistor",
          "test.part.module": "Clock module",
          "core.rejected.hole-occupied": "Hole {hole} is already taken.",
          "core.rejected.cable-end-not-a-row": "A cable's end goes on a straight row of plugs.",
          "core.rejected.cable-end-mixed": "A cable's end goes on holes or on pins, not both.",
          "core.rejected.part-not-free": "Take off what is plugged into {part} first."
        }
        """;

    public static PartRegistry Registry()
    {
        var registry = new PartRegistry();
        foreach (var part in (PartData[])[Breadboard.Data, Chip, WideChip, Wire, Cable, Resistor, ShortResistor, Module])
            registry.Register(part);
        registry.Register(ClockModule.Data, () => new ClockModule());
        registry.Register(ArduinoMega.Data, () => new ArduinoMega());
        registry.Register(Potentiometer.Data);
        registry.Register(Oscilloscope.Data, () => new Oscilloscope());
        return registry;
    }

    public static Career Career()
    {
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Breadboard.Data.Id, 2);
        career.Inventory.Add(Chip.Id, 3);
        career.Inventory.Add(WideChip.Id);
        career.Inventory.Add(Wire.Id, 20);
        career.Inventory.Add(Resistor.Id, 4);
        career.Inventory.Add(Module.Id);
        return career;
    }

    private static PinData[] Pins(int count) =>
        [.. Enumerable.Range(1, count).Select(pin => new PinData(pin, $"P{pin}", PinKind.NotConnected))];
}
