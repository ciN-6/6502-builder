namespace RetroComputer.Simulation;

/// <summary>
/// The nets of a circuit, found without running it: the rules layer describes a build's nets to the
/// view whether the power is on or off. Nets are numbered exactly as <see cref="SimulationEngine"/>
/// numbers them for the same circuit. Built at each recompilation, never in the simulation loop.
/// </summary>
public sealed class CircuitNets
{
    private readonly CompiledCircuit _compiled;

    /// <param name="circuit">The circuit; its chips are not called.</param>
    /// <exception cref="ArgumentException">A pin or a wire names a part, a pin or a hole that does not exist, or a pin is planted twice.</exception>
    public CircuitNets(Circuit circuit)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        _compiled = new CompiledCircuit(circuit);
    }

    /// <summary>How many nets the circuit has; they are numbered from 0.</summary>
    public int NetCount => _compiled.NetCount;

    /// <summary>The number of the net a hole or pin is on, or −1 if no pin is on it.</summary>
    /// <exception cref="ArgumentException">The part, the pin or the hole does not exist.</exception>
    public int NetOf(CircuitPoint point) => _compiled.NetOf(point);
}
