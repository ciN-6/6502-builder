using RetroComputer.Modding;

namespace RetroComputer.Simulation;

/// <summary>
/// What the engine runs: the parts of a build with their pins planted in holes, and its wires, as the
/// rules layer describes them. The engine does not own the build (ADR-0007): it compiles each new
/// description it is handed into nets, keeping the state of the chips that stay in place.
/// </summary>
public sealed class Circuit
{
    /// <param name="parts">The parts, ids unique.</param>
    /// <param name="wires">The wires, ids unique.</param>
    /// <exception cref="ArgumentException">Two parts or two wires have the same id.</exception>
    public Circuit(IReadOnlyList<CircuitPart> parts, IReadOnlyList<CircuitWire> wires)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(wires);

        var partIds = new HashSet<int>();
        foreach (var part in parts)
        {
            if (!partIds.Add(part.Id))
                throw new ArgumentException($"Two parts have the id {part.Id}.", nameof(parts));
        }

        var wireIds = new HashSet<int>();
        foreach (var wire in wires)
        {
            if (!wireIds.Add(wire.Id))
                throw new ArgumentException($"Two wires have the id {wire.Id}.", nameof(wires));
        }

        Parts = [.. parts];
        Wires = [.. wires];
    }

    /// <summary>The parts.</summary>
    public IReadOnlyList<CircuitPart> Parts { get; }

    /// <summary>The wires.</summary>
    public IReadOnlyList<CircuitWire> Wires { get; }
}

/// <summary>
/// A part of the circuit. The same id with the same chip instance in the next description is the same
/// part, still in place: it keeps its state.
/// </summary>
/// <param name="Id">Its id in the build, chosen by the view.</param>
/// <param name="Data">Its data.</param>
/// <param name="Chip">The instance of its class, or <see langword="null"/> for a part with none, such as a breadboard.</param>
/// <param name="PlantedPins">Its pins planted in holes; a pin planted nowhere is reached only by wires. None by default.</param>
/// <param name="Grade">The grade it is placed at; none by default, as for a part without grades.</param>
/// <param name="Controls">
/// The value of each of its controls, in the order its data declares them; all 0 by default. Read when the part
/// first comes into the circuit: afterwards the engine keeps them, changed by <see cref="SimulationEngine.SetControl"/>.
/// </param>
/// <param name="Content">
/// For a part with non-volatile memory (<see cref="PartData.Content"/>), its bytes, as many as the data says; empty, the
/// default, for an erased chip. Read when the part first comes into the circuit, and not copied: the build must not change
/// them in place while the part stays.
/// </param>
/// <param name="BurntElements">
/// The numbers of its elements that burnt out (<see cref="PartData.ElementCount"/>); none by default. A part that stays in
/// place also keeps those that burnt while the engine ran.
/// </param>
/// <param name="Burnt">
/// Whether the part burnt out as a whole: a chip from heat (<see cref="SimulationEngine.Heat"/>) or a supply from a short circuit. Inert from the start, a chip with all its outputs at <c>Z</c>, a supply holding and driving nothing. False by
/// default. A part that stays in place also keeps having burnt while the engine ran.
/// </param>
/// <param name="Damage">
/// The step of damage the chip reached from heat, 0 (healthy) to <see cref="ChipDamage.Steps"/> (<see cref="SimulationEngine.Damage"/>):
/// some of the levels its outputs take come out inverted from the start. 0 by default. A part that stays in place keeps the
/// highest of this and what it reached while the engine ran.
/// </param>
public sealed record CircuitPart(
    int Id,
    PartData Data,
    IChip? Chip,
    IReadOnlyList<PlantedPin>? PlantedPins = null,
    GradeData? Grade = null,
    IReadOnlyList<int>? Controls = null,
    ReadOnlyMemory<byte> Content = default,
    IReadOnlyList<int>? BurntElements = null,
    bool Burnt = false,
    int Damage = 0)
{
    /// <summary>
    /// Where each of its pins is on the workbench, pin <c>n</c> at index <c>n − 1</c>: what tells how far apart the two ends of
    /// a probe are. None by default, and nothing is placed anywhere.
    /// </summary>
    public IReadOnlyList<WorkbenchPoint>? PinPlaces { get; init; }
}

/// <summary>A pin of a part planted in a hole of another part, such as a breadboard.</summary>
/// <param name="Pin">The pin's number, from 1.</param>
/// <param name="HolderId">The id of the part whose hole it is in.</param>
/// <param name="Hole">The name of the hole.</param>
public readonly record struct PlantedPin(int Pin, int HolderId, string Hole);

/// <summary>
/// A wire, or a cable (ADR-0012): a path of points from one end to the other, with one conductor for each plug of an
/// end. Each plug is plugged into a hole or onto a pin; conductor <c>i</c> joins plug <c>i</c> of one end to plug <c>i</c> of
/// the other, each in its own net, and never to its neighbours. The points between the ends are where it bends, shared by all
/// its conductors, which its length (and later its inductance) follows.
/// </summary>
/// <param name="Id">Its id in the build, chosen by the view.</param>
/// <param name="From">The plugs of one end, from plug 1; at least one.</param>
/// <param name="To">The plugs of the other end, as many as the first.</param>
/// <param name="Bends">The points it passes through between its ends, on the workbench, in thousandths of an inch; none by default.</param>
/// <exception cref="ArgumentException">The ends have no plug, or different numbers of them.</exception>
public sealed record CircuitWire(int Id, IReadOnlyList<CircuitPoint> From, IReadOnlyList<CircuitPoint> To, IReadOnlyList<WorkbenchPoint>? Bends = null)
{
    /// <summary>The plugs of one end, from plug 1.</summary>
    public IReadOnlyList<CircuitPoint> From { get; } = From is { Count: > 0 } ? [.. From] : throw new ArgumentException("An end has a plug at least.", nameof(From));

    /// <summary>The plugs of the other end.</summary>
    public IReadOnlyList<CircuitPoint> To { get; } = To is { Count: > 0 } && To.Count == From.Count
        ? [.. To]
        : throw new ArgumentException("The two ends of a wire have as many plugs as it has conductors.", nameof(To));

    /// <summary>A wire of one conductor.</summary>
    public CircuitWire(int id, CircuitPoint from, CircuitPoint to, IReadOnlyList<WorkbenchPoint>? bends = null)
        : this(id, [from], [to], bends)
    {
    }

    /// <summary>How many conductors it has.</summary>
    public int Conductors => From.Count;

    /// <summary>
    /// How long it is, in thousandths of an inch: straight from one end to the next of its Bends to the other end, never the
    /// curve a drawing gives it. What an edge travelling along it takes its inductance from; 0 by default.
    /// </summary>
    public int LengthMils { get; init; }
}

/// <summary>
/// A point on the workbench, in thousandths of an inch. As a Bend of a wire, <paramref name="Corner"/> true makes it a Corner:
/// the wire turns sharply there instead of curving through it. Still a single point per Bend.
/// </summary>
public readonly record struct WorkbenchPoint(int XMils, int YMils, bool Corner = false);

/// <summary>A point of the circuit that is on a net: a hole of a part, or a pin of a part.</summary>
public readonly record struct CircuitPoint
{
    private CircuitPoint(int partId, string? hole, int pin)
    {
        PartId = partId;
        Hole = hole;
        Pin = pin;
    }

    /// <summary>The id of the part the hole or pin belongs to.</summary>
    public int PartId { get; }

    /// <summary>The name of the hole, or <see langword="null"/> for a pin.</summary>
    public string? Hole { get; }

    /// <summary>The number of the pin, from 1, or 0 for a hole.</summary>
    public int Pin { get; }

    /// <summary>A hole of a part, such as a breadboard's.</summary>
    public static CircuitPoint AtHole(int partId, string hole)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hole);
        return new CircuitPoint(partId, hole, 0);
    }

    /// <summary>A pin of a part, by its number from 1.</summary>
    public static CircuitPoint AtPin(int partId, int pin)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pin);
        return new CircuitPoint(partId, null, pin);
    }

    /// <inheritdoc/>
    public override string ToString() => Hole is null ? $"pin {Pin} of part {PartId}" : $"hole {Hole} of part {PartId}";
}
