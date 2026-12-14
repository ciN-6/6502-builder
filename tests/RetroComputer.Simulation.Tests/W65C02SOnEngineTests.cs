using RetroComputer.Modding;
using RetroComputer.Mods.Core.Cpu;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>The W65C02S of <c>core</c> on a breadboard, run by the engine: scenarios, stage 1.</summary>
public sealed class W65C02SOnEngineTests
{
    // The CPU planted at column 10: pins 1–20 along row f (columns 10–29), pins 21–40 back along row e.
    private const int Column = 10;

    /// <summary>
    /// Steps 2 to 11: powered, inputs tied high, <c>$EA</c> on the data bus through weak ties, the clock on
    /// PHI2 and RESB held low, then released: the CPU reads its reset vector as <c>$EAEA</c> and runs NOP
    /// after NOP from there.
    /// </summary>
    [Fact]
    public void With_EA_on_the_data_bus_the_CPU_runs_NOPs_from_EAEA_after_a_reset()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(CircuitPoint.AtPin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(CircuitPoint.AtPin(supply, 2), Hole(board, "tn1"));
        circuit.AddDip(W65C02S.Data, new W65C02S(), board, Column);

        circuit.Wire(Hole(board, "tp2"), PinHole(board, CpuPin("VDD")));
        circuit.Wire(Hole(board, "tn3"), PinHole(board, CpuPin("VSS")));
        foreach (var input in new[] { "RDY", "IRQB", "NMIB", "BE", "SOB" })
            circuit.Wire(Hole(board, $"tp{4 + CpuPin(input) % 40}"), PinHole(board, CpuPin(input)));
        for (var bit = 0; bit < 8; bit++)
        {
            var tie = circuit.AddModule(TestParts.TieData, new Tie(((0xEA >> bit) & 1) != 0 ? NetValue.Weak1 : NetValue.Weak0));
            circuit.Wire(CircuitPoint.AtPin(tie, 1), PinHole(board, CpuPin($"D{bit}")));
        }
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        circuit.Wire(CircuitPoint.AtPin(clock, 1), PinHole(board, CpuPin("PHI2")));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        var reset = circuit.Wire(CircuitPoint.AtPin(low, 1), PinHole(board, CpuPin("RESB")));

        var engine = new SimulationEngine(seed: 3);
        engine.Load(circuit.Build());
        engine.Advance(3 * 2 * Clock.HalfPeriodNs);

        circuit.RemoveWire(reset);
        circuit.Wire(Hole(board, "tp50"), PinHole(board, CpuPin("RESB")));
        engine.Load(circuit.Build());

        // Read the address bus while PHI2 is high, once per cycle.
        engine.Advance(Clock.HalfPeriodNs / 2);
        var addresses = new List<int>();
        for (var cycle = 0; cycle < 30; cycle++)
        {
            if (engine.Read(PinHole(board, CpuPin("PHI2"))) != NetValue.Strong1)
                engine.Advance(Clock.HalfPeriodNs);
            addresses.Add(AddressBus(engine, board));
            engine.Advance(2 * Clock.HalfPeriodNs);
        }

        var vector = addresses.IndexOf(0xFFFC);
        Assert.True(vector >= 0, $"no reset vector read in {string.Join(' ', addresses.Select(a => a.ToString("X4")))}");
        Assert.Equal(0xFFFD, addresses[vector + 1]);
        int[] nops = [0xEAEA, 0xEAEB, 0xEAEB, 0xEAEC, 0xEAEC, 0xEAED, 0xEAED, 0xEAEE];
        Assert.Equal(nops, addresses.Skip(vector + 2).Take(nops.Length));
    }

    private static int CpuPin(string name) => W65C02S.Data.Pins.Single(pin => pin.Name == name).Number;

    /// <summary>A free hole on the strip of a CPU pin: row j for pins 1–20, row a for pins 21–40.</summary>
    private static CircuitPoint PinHole(int board, int pin) =>
        Hole(board, pin <= 20 ? $"j{Column + pin - 1}" : $"a{Column + 40 - pin}");

    private static int AddressBus(SimulationEngine engine, int board)
    {
        var address = 0;
        for (var bit = 0; bit < 16; bit++)
        {
            if (engine.Read(PinHole(board, CpuPin($"A{bit}"))) == NetValue.Strong1)
                address |= 1 << bit;
        }
        return address;
    }
}
