using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// The engine knows what drives a net from the changes of its pins' drives, counted, not by walking them: the counts hold
/// with several pins on one level, through a recompilation, and against a part no longer in the circuit.
/// </summary>
public sealed class DriveCountTests
{
    [Fact]
    public void A_net_keeps_its_level_while_one_of_the_two_pins_driving_it_holds_on()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var (first, second) = (new Remote(), new Remote());
        circuit.Wire(Pin(circuit.AddModule(TestParts.TieData, first), 1), Hole(board, "a1"));
        circuit.Wire(Pin(circuit.AddModule(TestParts.TieData, second), 1), Hole(board, "b1"));
        var engine = Load(circuit);

        first.Drive(NetValue.Strong1);
        second.Drive(NetValue.Strong1);
        Settle(engine);
        first.Drive(NetValue.Z);
        Settle(engine);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "a1")));

        second.Drive(NetValue.Z);
        Settle(engine);

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a1")));
    }

    [Fact]
    public void A_part_that_stays_through_a_recompilation_still_drives_and_releases_its_net()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = new Remote();
        var tie = circuit.AddModule(TestParts.TieData, chip);
        circuit.Wire(Pin(tie, 1), Hole(board, "a1"));
        var engine = Load(circuit);
        chip.Drive(NetValue.Strong0);
        Settle(engine);

        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "a1")));
        chip.Drive(NetValue.Z);
        Settle(engine);
        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a1")));
    }

    [Fact]
    public void A_part_taken_out_of_the_circuit_drives_no_net_of_it_any_more()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var (kept, removed) = (new Remote(), new Remote());
        circuit.Wire(Pin(circuit.AddModule(TestParts.TieData, kept), 1), Hole(board, "a1"));
        var takenOut = circuit.AddModule(TestParts.TieData, removed);
        circuit.Wire(Pin(takenOut, 1), Hole(board, "b1"));
        var engine = Load(circuit);
        circuit.RemovePart(takenOut);
        engine.Load(circuit.Build());

        removed.Drive(NetValue.Strong0);
        kept.Drive(NetValue.Strong1);
        Settle(engine);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "a1")));
    }

    private static SimulationEngine Load(CircuitBuilder circuit)
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        return engine;
    }

    /// <summary>Delivers the events asked for, after which the engine works out the nets driven from outside a call of it.</summary>
    private static void Settle(SimulationEngine engine) => engine.Advance(1);

    /// <summary>A part the test drives through the context its chip was given.</summary>
    private sealed class Remote : IChip
    {
        private IChipContext? _context;

        /// <summary>Drives pin 1, and asks for an event: the engine settles its nets after one.</summary>
        public void Drive(NetValue value)
        {
            _context!.Drive(1, value);
            _context.Schedule(0, 0);
        }

        public void OnInputsChanged(IChipContext context) => _context = context;

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
