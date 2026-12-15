using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>The 74HC00 of <c>core</c> on a breadboard, run by the engine, an input left floating.</summary>
public sealed class Hc00OnEngineTests
{
    // The 74HC00 planted at column 30: pins 1–7 along row f (columns 30–36), pins 8–14 back along row e.
    private const int Column = 30;

    /// <summary>
    /// 1A floats and a clock drives 1B: each time 1B is 1, 1Y is 1A's noise inverted. The noise is drawn from the seed: it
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

    /// <summary>1Y while 1B is 1, once per clock cycle, for 64 cycles.</summary>
    private static List<NetValue> OutputWithFloatingInput(ulong seed)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        circuit.AddDip(Hc00.Data, new Hc00(), board, Column);
        circuit.Wire(Hole(board, "tp2"), PinHole(board, Hc00.Vcc));
        circuit.Wire(Hole(board, "tn3"), PinHole(board, Hc00.Gnd));
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        circuit.Wire(Pin(clock, 1), PinHole(board, Hc00.InputB[0]));

        var engine = new SimulationEngine(seed);
        engine.Load(circuit.Build());
        engine.Advance(Clock.HalfPeriodNs + Clock.HalfPeriodNs / 2);

        var outputs = new List<NetValue>();
        for (var cycle = 0; cycle < 64; cycle++)
        {
            Assert.Equal(NetValue.Strong1, engine.Read(PinHole(board, Hc00.InputB[0])));
            outputs.Add(engine.Read(PinHole(board, Hc00.Output[0])));
            engine.Advance(2 * Clock.HalfPeriodNs);
        }
        return outputs;
    }

    /// <summary>A free hole on the strip of a pin: row j for pins 1–7, row a for pins 8–14.</summary>
    private static CircuitPoint PinHole(int board, int pin) =>
        Hole(board, pin <= 7 ? $"j{Column + pin - 1}" : $"a{Column + 14 - pin}");
}
