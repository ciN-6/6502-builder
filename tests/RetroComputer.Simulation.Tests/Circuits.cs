using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>Circuits several tests run.</summary>
internal static class Circuits
{
    /// <summary>
    /// A divider by two on one breadboard: a supply on the top rails, a clock into a flip-flop's CLK, the
    /// flip-flop's Q through an inverter back to its D. Q toggles on each rising edge of the clock.
    /// </summary>
    /// <remarks>
    /// Flip-flop at column 20 (D f20, CLK f21, GND f22, Q e22, VCC e20), inverter at column 30 (A f30,
    /// GND f31, Y e31, VCC e30). Q is read at <see cref="Divider.Q"/>, the clock at <see cref="Divider.Clock"/>.
    /// </remarks>
    public static Divider DividerByTwo()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));

        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        circuit.Wire(Pin(clock, 1), Hole(board, "j21"));

        circuit.AddDip(TestParts.FlipFlopData, new FlipFlop(), board, column: 20);
        circuit.Wire(Hole(board, "tp20"), Hole(board, "a20"));
        circuit.Wire(Hole(board, "tn22"), Hole(board, "j22"));

        circuit.AddDip(TestParts.InverterData, new Inverter(), board, column: 30);
        circuit.Wire(Hole(board, "tp30"), Hole(board, "a30"));
        circuit.Wire(Hole(board, "tn31"), Hole(board, "j31"));

        circuit.Wire(Hole(board, "a22"), Hole(board, "j30"));
        circuit.Wire(Hole(board, "a31"), Hole(board, "j20"));

        return new Divider(circuit, board, Hole(board, "b22"), Hole(board, "i21"));
    }

    public sealed record Divider(CircuitBuilder Circuit, int Board, CircuitPoint Q, CircuitPoint Clock);
}
