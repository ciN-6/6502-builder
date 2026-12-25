using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// A hole group a grade holds at a level drives its net strongly while the engine runs (the power is on): no chip, no
/// pin. Holes are read at the part's grade.
/// </summary>
public sealed class HeldHoleGroupTests
{
    private static readonly GradeData Standard = new("standard", "test.grade.standard", new Money(1));

    private static readonly GradeData Powered = new("powered", "test.grade.powered", new Money(2))
    {
        Holes = [new("a1", 0, 0), new("b1", 100, 0), new("c1", 200, 0), new("pos1", 0, 500), new("pos2", 100, 500), new("neg1", 0, 600), new("neg2", 100, 600)],
        HoleGroups =
        [
            new(["a1", "b1", "c1"]),
            new(["pos1", "pos2"]) { Level = HoleLevel.FiveVolts },
            new(["neg1", "neg2"]) { Level = HoleLevel.Ground },
        ],
    };

    private static readonly PartData BoardData = new(
        "test.board", "test.part.board", [], new BoardPackage(), new Money(1),
        grades: [Standard, Powered],
        holes: [new("a1", 0, 0), new("b1", 100, 0)],
        holeGroups: [new(["a1", "b1"])]);

    [Fact]
    public void A_group_held_at_five_volts_or_ground_drives_its_net_strongly()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "pos1")));
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "pos2")));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "neg2")));
        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a1")));
        Assert.Equal(0, engine.Reports.Length);
    }

    [Fact]
    public void A_pin_on_a_held_group_sees_its_level()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        var probe = circuit.AddModule(TestParts.ProbeData, new Probe());
        circuit.Wire(Pin(probe, 1), Hole(board, "pos2"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Strong1, engine.Read(Pin(probe, 1)));
    }

    [Fact]
    public void Holes_are_read_at_the_grade_of_the_part()
    {
        var circuit = new CircuitBuilder();
        var powered = circuit.AddBoard(BoardData, Powered);
        var standard = circuit.AddBoard(BoardData, Standard);
        var nets = new CircuitNets(circuit.Build());

        Assert.Equal(nets.NetOf(Hole(powered, "a1")), nets.NetOf(Hole(powered, "c1")));
        Assert.Throws<ArgumentException>(() => nets.NetOf(Hole(standard, "c1")));
        Assert.Equal(-1, nets.NetOf(Hole(standard, "a1")));
    }

    [Fact]
    public void Two_boards_joined_plus_to_plus_and_minus_to_minus_do_not_short()
    {
        var circuit = new CircuitBuilder();
        var first = circuit.AddBoard(BoardData, Powered);
        var second = circuit.AddBoard(BoardData, Powered);
        circuit.Wire(Hole(first, "pos1"), Hole(second, "pos2"));
        circuit.Wire(Hole(first, "neg1"), Hole(second, "neg2"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());
        engine.Advance(1_000);

        Assert.Equal(0, engine.Reports.Length);
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(second, "pos1")));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(second, "neg1")));
    }

    [Fact]
    public void A_supply_plugged_the_right_way_does_not_short_a_powered_board()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "pos1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "neg1"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.Equal(0, engine.Reports.Length);
    }

    [Fact]
    public void A_plus_rail_linked_to_a_minus_rail_is_a_short_circuit_naming_the_hole_group()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        circuit.Wire(Hole(board, "pos1"), Hole(board, "neg1"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        var report = Assert.Single(engine.Reports.ToArray());
        Assert.Equal(SimulationReportKind.ShortCircuit, report.Kind);
        Assert.Equal(board, report.PartId);
        Assert.Equal(0, report.Pin);
        Assert.Equal("pos1", report.Hole);
        Assert.Equal(NetValue.X, engine.Read(Hole(board, "neg2")));
    }

    [Fact]
    public void A_pin_flickering_against_a_held_group_is_reported_once_not_the_group_after_it()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        circuit.Wire(Pin(clock, 1), Hole(board, "pos1"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(20 * Clock.HalfPeriodNs);

        var report = Assert.Single(engine.Reports.ToArray());
        Assert.Equal((clock, 1), (report.PartId, report.Pin));
    }

    [Fact]
    public void A_short_between_held_groups_removed_and_made_again_is_one_short_until_the_pause_has_passed()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        var wire = circuit.Wire(Hole(board, "pos1"), Hole(board, "neg1"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.ClearReports();
        void Remake(long pause)
        {
            circuit.RemoveWire(wire);
            engine.Load(circuit.Build());
            engine.Advance(pause);
            wire = circuit.Wire(Hole(board, "pos1"), Hole(board, "neg1"));
            engine.Load(circuit.Build());
        }

        Remake(SimulationEngine.ShortCircuitQuietNanoseconds - 1);
        Assert.Equal(0, engine.Reports.Length);

        Remake(SimulationEngine.ShortCircuitQuietNanoseconds);
        var report = Assert.Single(engine.Reports.ToArray());
        Assert.Equal((board, 0, "pos1"), (report.PartId, report.Pin, report.Hole));
    }

    [Fact]
    public void A_short_between_held_groups_that_lasts_through_a_recompilation_is_not_reported_again()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        circuit.Wire(Hole(board, "pos1"), Hole(board, "neg1"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.ClearReports();

        circuit.Wire(Hole(board, "a1"), Hole(board, "pos2"));
        engine.Load(circuit.Build());
        engine.Advance(1_000);

        Assert.Equal(0, engine.Reports.Length);
        Assert.Equal(NetValue.X, engine.Read(Hole(board, "c1")));
    }

    [Fact]
    public void A_supply_plugged_the_wrong_way_into_a_powered_board_is_a_short_circuit()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(BoardData, Powered);
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "neg1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "pos1"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.NotEqual(0, engine.Reports.Length);
    }
}
