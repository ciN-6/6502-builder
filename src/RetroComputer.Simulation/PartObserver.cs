using RetroComputer.Modding;

namespace RetroComputer.Simulation;

/// <summary>Watches a part for a validation (<see cref="SimulationEngine.Observe"/>). Called in the simulation loop: it must not allocate.</summary>
public interface IPartObserver
{
    /// <summary>The part's chip was just called, or, for a part with no chip, one of its nets changed.</summary>
    void Observe(IObservedPart part);
}

/// <summary>
/// What an observer sees of a part: what a validation reads (<see cref="IInterfacePart"/>), and what a generator needs
/// to send its inputs through it. Valid only during the call, or until the engine runs again.
/// </summary>
public interface IObservedPart : IInterfacePart
{
    /// <summary>The engine's random source, drawn from the seed.</summary>
    SeededRandom Random { get; }

    /// <summary>Drives one of the part's pins, as its chip would.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    void Drive(int pin, NetValue value);
}
