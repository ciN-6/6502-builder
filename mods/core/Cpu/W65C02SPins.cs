using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Cpu;

/// <summary>The pins of the W65C02S, by number, as on its datasheet's 40-pin DIP.</summary>
internal static class W65C02SPins
{
    public const int VPB = 1, RDY = 2, PHI1O = 3, IRQB = 4, MLB = 5, NMIB = 6, SYNC = 7, VDD = 8;
    public const int VSS = 21, RWB = 34, NC = 35, BE = 36, PHI2 = 37, SOB = 38, PHI2O = 39, RESB = 40;

    /// <summary>The number of address line A<paramref name="bit"/>: A0–A11 are pins 9–20, A12–A15 pins 22–25.</summary>
    public static int Address(int bit) => bit < 12 ? 9 + bit : 10 + bit;

    /// <summary>The number of data line D<paramref name="bit"/>: D7–D0 are pins 26–33.</summary>
    public static int Data(int bit) => 33 - bit;

    public static PinData[] All()
    {
        var pins = new PinData[40];
        Set(pins, VPB, "VPB", PinKind.PushPull);
        Set(pins, RDY, "RDY", PinKind.Input);
        Set(pins, PHI1O, "PHI1O", PinKind.PushPull);
        Set(pins, IRQB, "IRQB", PinKind.Input);
        Set(pins, MLB, "MLB", PinKind.PushPull);
        Set(pins, NMIB, "NMIB", PinKind.Input);
        Set(pins, SYNC, "SYNC", PinKind.PushPull);
        Set(pins, VDD, "VDD", PinKind.Power);
        Set(pins, VSS, "VSS", PinKind.Ground);
        for (var bit = 0; bit < 16; bit++)
            Set(pins, Address(bit), "A" + bit, PinKind.TriState);
        for (var bit = 0; bit < 8; bit++)
            Set(pins, Data(bit), "D" + bit, PinKind.Bidirectional);
        Set(pins, RWB, "RWB", PinKind.TriState);
        Set(pins, NC, "NC", PinKind.NotConnected);
        Set(pins, BE, "BE", PinKind.Input);
        pins[PHI2 - 1] = new PinData(PHI2, "PHI2", PinKind.Input) { Edge = new EdgeThresholds(0.4, 4.6) };
        Set(pins, SOB, "SOB", PinKind.Input);
        Set(pins, PHI2O, "PHI2O", PinKind.PushPull);
        Set(pins, RESB, "RESB", PinKind.Input);
        return pins;
    }

    private static void Set(PinData[] pins, int number, string name, PinKind kind) =>
        pins[number - 1] = new PinData(number, name, kind);
}
