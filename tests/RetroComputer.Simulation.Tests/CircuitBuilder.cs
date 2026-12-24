using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// Builds circuit descriptions the way the rules layer will from a build: parts with their ids, pins
/// planted in a breadboard's holes, wires between holes and pins. Each <see cref="Build"/> gives a new
/// description of the same parts, chip instances included, so a test can edit and recompile.
/// </summary>
internal sealed class CircuitBuilder
{
    private readonly List<CircuitPart> _parts = [];
    private readonly List<CircuitWire> _wires = [];
    private int _nextId = 1;

    /// <summary>Adds an 830-point breadboard and returns its id.</summary>
    public int AddBreadboard()
    {
        var id = _nextId++;
        _parts.Add(new CircuitPart(id, Breadboard.Data, null));
        return id;
    }

    /// <summary>Adds a part with holes, placed at a grade, and returns its id.</summary>
    public int AddBoard(PartData data, GradeData grade)
    {
        var id = _nextId++;
        _parts.Add(new CircuitPart(id, data, null, Grade: grade));
        return id;
    }

    /// <summary>Adds an off-board module, its pins reached by wires only, and returns its id.</summary>
    public int AddModule(PartData data, IChip chip)
    {
        var id = _nextId++;
        _parts.Add(new CircuitPart(id, data, chip));
        return id;
    }

    /// <summary>
    /// Plants a DIP across the groove of a breadboard, pin 1 at row f of the column, pins running right
    /// along row f and back along row e, and returns its id.
    /// </summary>
    public int AddDip(PartData data, IChip? chip, int board, int column)
    {
        var id = _nextId++;
        var count = data.Pins.Count;
        var planted = new List<PlantedPin>();
        for (var pin = 1; pin <= count; pin++)
        {
            var hole = pin <= count / 2 ? $"f{column + pin - 1}" : $"e{column + count - pin}";
            planted.Add(new PlantedPin(pin, board, hole));
        }
        _parts.Add(new CircuitPart(id, data, chip, planted));
        return id;
    }

    /// <summary>Plants a part's pins in the named holes of a board, pin 1 first, and returns its id.</summary>
    public int AddPlanted(PartData data, IChip? chip, int board, IReadOnlyList<string> holes)
    {
        var id = _nextId++;
        _parts.Add(new CircuitPart(id, data, chip, [.. holes.Select((hole, index) => new PlantedPin(index + 1, board, hole))]));
        return id;
    }

    /// <summary>Plants a part with two leads and no chip, such as a resistor, from one hole to another, and returns its id.</summary>
    public int AddLeads(PartData data, int board, string first, string second)
    {
        var id = _nextId++;
        _parts.Add(new CircuitPart(id, data, null, [new PlantedPin(1, board, first), new PlantedPin(2, board, second)]));
        return id;
    }

    /// <summary>Adds a wire and returns its id.</summary>
    public int Wire(CircuitPoint from, CircuitPoint to)
    {
        var id = _nextId++;
        _wires.Add(new CircuitWire(id, from, to));
        return id;
    }

    /// <summary>Adds a cable, one conductor per plug, and returns its id.</summary>
    public int Cable(IReadOnlyList<CircuitPoint> from, IReadOnlyList<CircuitPoint> to)
    {
        var id = _nextId++;
        _wires.Add(new CircuitWire(id, from, to));
        return id;
    }

    /// <summary>Gives a part placed the damage step it comes into the circuit with.</summary>
    public void Damage(int id, int step)
    {
        var index = _parts.FindIndex(part => part.Id == id);
        _parts[index] = _parts[index] with { Damage = step };
    }

    /// <summary>Gives a part placed as burnt out: a supply or a chip that burnt in an earlier run, as the rules layer's build tells it.</summary>
    public void Burn(int id)
    {
        var index = _parts.FindIndex(part => part.Id == id);
        _parts[index] = _parts[index] with { Burnt = true };
    }

    /// <summary>Adds a powered breadboard (<c>core.breadboard</c> at its <c>powered</c> grade) and returns its id.</summary>
    public int AddPoweredBreadboard() => AddBoard(Breadboard.Data, Breadboard.Data.Grade(Breadboard.PoweredGradeId)!);

    /// <summary>Adds a power module and returns its id: its pin 1 is +5 V and its pin 2 ground.</summary>
    public int AddPowerModule() => AddModule(PowerModule.Data, new PowerModule());

    /// <summary>Takes a wire out.</summary>
    public void RemoveWire(int id) => _wires.RemoveAll(wire => wire.Id == id);

    /// <summary>Takes a part out, with the wires plugged onto its pins or into its holes.</summary>
    public void RemovePart(int id)
    {
        _parts.RemoveAll(part => part.Id == id);
        _wires.RemoveAll(wire => wire.From.Concat(wire.To).Any(point => point.PartId == id));
    }

    public Circuit Build() => new([.. _parts], [.. _wires]);

    public static CircuitPoint Hole(int board, string hole) => CircuitPoint.AtHole(board, hole);

    public static CircuitPoint Pin(int part, int pin) => CircuitPoint.AtPin(part, pin);
}
