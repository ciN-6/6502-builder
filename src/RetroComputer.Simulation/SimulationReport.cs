namespace RetroComputer.Simulation;

/// <summary>
/// Something the engine tells its caller once, when it happens, never once per cycle: a short circuit
/// starting, a part throwing.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="Time">When, in simulated nanoseconds since power-on.</param>
/// <param name="PartId">For a short circuit, a part driving the net strongly; for an exception, the part that threw.</param>
/// <param name="Pin">For a short circuit, the pin of that part on the net; 0 otherwise.</param>
/// <param name="Fault">For an exception, what threw it and what it was; <see langword="null"/> otherwise.</param>
public readonly record struct SimulationReport(SimulationReportKind Kind, long Time, int PartId, int Pin, PartFault? Fault);

/// <summary>What a <see cref="SimulationReport"/> is about.</summary>
public enum SimulationReportKind
{
    /// <summary>Two strong drivers of a net started to disagree: the net is at X.</summary>
    ShortCircuit,

    /// <summary>A part threw an exception: the engine stopped.</summary>
    PartException,
}

/// <summary>An exception a part threw, and which part it was.</summary>
/// <param name="ModId">The id of the mod the part comes from.</param>
/// <param name="PartDataId">The id of the part's data, such as <c>core.w65c02s</c>.</param>
/// <param name="PartId">The id of the part in the build.</param>
/// <param name="Exception">What it threw.</param>
public sealed record PartFault(string ModId, string PartDataId, int PartId, Exception Exception);
