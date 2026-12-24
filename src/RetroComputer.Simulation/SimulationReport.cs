namespace RetroComputer.Simulation;

/// <summary>
/// Something the engine tells its caller once, when it happens, never once per cycle: a short circuit
/// starting, a part throwing.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="Time">When, in simulated nanoseconds since power-on.</param>
/// <param name="PartId">For a short circuit, a part driving the net strongly (by a pin, or by a hole group a grade holds at a level); for an exception, the part that threw; for a burn-out, the part that burnt.</param>
/// <param name="Pin">For a short circuit, the pin of that part on the net, 0 when it is a held hole group; 0 otherwise.</param>
/// <param name="Fault">For an exception, what threw it and what it was; <see langword="null"/> otherwise.</param>
/// <param name="Element">For a burn-out, the number of the element that burnt (<see cref="RetroComputer.Modding.PartData.ElementCount"/>); for a chip damaged, the step it reached; 0 otherwise.</param>
/// <param name="Hole">For a short circuit a held hole group drives, the name of its first hole; <see langword="null"/> otherwise.</param>
public readonly record struct SimulationReport(SimulationReportKind Kind, long Time, int PartId, int Pin, PartFault? Fault, int Element = 0, string? Hole = null);

/// <summary>What a <see cref="SimulationReport"/> is about.</summary>
public enum SimulationReportKind
{
    /// <summary>
    /// Two strong drivers of a net started to disagree: the net is at X. Told when a pin or a held hole group enters
    /// conflict, then not again for it until it has been free of conflict for <see cref="SimulationEngine.ShortCircuitQuietNanoseconds"/>.
    /// </summary>
    ShortCircuit,

    /// <summary>A part threw an exception: the engine stopped.</summary>
    PartException,

    /// <summary>An element of a part burnt out from too much current: it is an open circuit from now on.</summary>
    BurnOut,

    /// <summary>A chip's Heat reached 100 %: it burnt out from a short circuit, its outputs at <c>Z</c> from now on.</summary>
    ChipBurnOut,

    /// <summary>A supply carried its short-circuit current until its overload reached 1: it burnt out, and holds and drives nothing from then on.</summary>
    SupplyBurnOut,

    /// <summary>A chip's Heat reached the next step of damage (25, 50 or 75 %): <see cref="SimulationReport.Element"/> is the step, 1 to 3.</summary>
    ChipDamaged,
}

/// <summary>An exception a part threw, and which part it was.</summary>
/// <param name="ModId">The id of the mod the part comes from.</param>
/// <param name="PartDataId">The id of the part's data, such as <c>core.w65c02s</c>.</param>
/// <param name="PartId">The id of the part in the build.</param>
/// <param name="Exception">What it threw.</param>
public sealed record PartFault(string ModId, string PartDataId, int PartId, Exception Exception);
