using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>A chip's visual values, summed over simulated time; and a passive lead, which reads no noise when it floats.</summary>
public sealed class VisualTests
{
    private static readonly PartData LampData = new(
        "test.lamp", "test.part.lamp", [new(1, "A", PinKind.Passive), new(2, "IN", PinKind.Input)], new ModulePackage(2), new Money(1),
        visualChannels: [new VisualChannelData("brightness")]);

    [Fact]
    public void A_floating_passive_lead_reads_Z_where_a_floating_input_reads_noise()
    {
        var circuit = new CircuitBuilder();
        var lamp = new Lamp();
        circuit.AddModule(LampData, lamp);
        var engine = new SimulationEngine(seed: 3);

        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Z, lamp.Passive);
        Assert.True(lamp.Input is NetValue.Weak0 or NetValue.Weak1);
    }

    [Fact]
    public void A_visual_value_is_summed_over_simulated_time_from_each_load_of_the_circuit()
    {
        var circuit = new CircuitBuilder();
        var id = circuit.AddModule(LampData, new Lamp());
        var engine = new SimulationEngine(seed: 3);
        engine.Load(circuit.Build());

        engine.Advance(1000);
        Assert.Equal(0.5, engine.Visual(id, 0));
        Assert.Equal(500, engine.VisualSum(id, 0));

        // The part stays in place, its value with it; the sum starts again.
        engine.Load(circuit.Build());
        Assert.Equal(0, engine.VisualSum(id, 0));
        engine.Advance(200);
        Assert.Equal(100, engine.VisualSum(id, 0));
        Assert.Equal(0, engine.VisualSum(partId: 99, 0));
    }

    /// <summary>Reads both its pins and shows half its brightness from power-on.</summary>
    private sealed class Lamp : IChip
    {
        public NetValue Passive { get; private set; }

        public NetValue Input { get; private set; }

        public void OnPowerOn(IChipContext context) => context.SetVisual(0, 0.5);

        public void OnInputsChanged(IChipContext context)
        {
            Passive = context.Read(1);
            Input = context.Read(2);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
