using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>The 74HC1G00 of <c>core</c> on a breadboard, run by the engine, an input left floating.</summary>
public sealed class Hc1G00OnEngineTests
{
    // The adapter planted at column 30: pins 1–3 along row f (columns 30–32), pins 4–6 back along row e.
    private const int Column = 30;

    /// <summary>
    /// A floats and a clock drives B: each time B is 1, Y is A's noise inverted. The noise is drawn from the seed: it
    /// takes both levels, and the same seed gives the same output, cycle after cycle.
    /// </summary>
    [Fact]
    public void A_floating_input_gives_a_noisy_output_the_same_for_the_same_seed()
    {
        var first = OutputWithFloatingInput(seed: 7);

        Assert.Contains(NetValue.Strong0, first);
        Assert.Contains(NetValue.Strong1, first);
        Assert.All(first, value => Assert.True(value is NetValue.Strong0 or NetValue.Strong1));
        Assert.Equal(first, OutputWithFloatingInput(seed: 7));
        Assert.NotEqual(first, OutputWithFloatingInput(seed: 8));
    }

    private static List<NetValue> OutputWithFloatingInput(ulong seed)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        circuit.AddDip(Hc1G00.Data, new Hc1G00(), board, Column);
        circuit.Wire(Hole(board, "tp2"), PinHole(board, Hc1G00.Vcc));
        circuit.Wire(Hole(board, "tn3"), PinHole(board, Hc1G00.Gnd));
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        circuit.Wire(Pin(clock, 1), PinHole(board, Hc1G00.InputB));

        var engine = new SimulationEngine(seed);
        engine.Load(circuit.Build());
        engine.Advance(Clock.HalfPeriodNs + Clock.HalfPeriodNs / 2);

        var outputs = new List<NetValue>();
        for (var cycle = 0; cycle < 64; cycle++)
        {
            Assert.Equal(NetValue.Strong1, engine.Read(PinHole(board, Hc1G00.InputB)));
            outputs.Add(engine.Read(PinHole(board, Hc1G00.Output)));
            engine.Advance(2 * Clock.HalfPeriodNs);
        }
        return outputs;
    }

    /// <summary>A free hole on the strip of a pin: row j for pins 1–3, row a for pins 4–6.</summary>
    private static CircuitPoint PinHole(int board, int pin) =>
        Hole(board, pin <= 3 ? $"j{Column + pin - 1}" : $"a{Column + 6 - pin}");
}
