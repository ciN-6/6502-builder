using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using static RetroComputer.Simulation.CircuitPoint;

namespace RetroComputer.Simulation.Tests;

/// <summary>The core potentiometer between a supply's two rails on the engine: its knob sets the wiper's voltage with nothing compiled again.</summary>
public sealed class PotentiometerEngineTests
{
    private const int Supply = 1, Pot = 2, Probe = 3;
    private const double OneMillivolt = 0.001;

    /// <summary>The supply's ground on the pot's pin 1, its +5 V on pin 3, and a digital probe on the wiper.</summary>
    private static SimulationEngine Load(IReadOnlyList<int>? controls = null)
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(
            [
                new CircuitPart(Supply, TestParts.SupplyData, new Supply()),
                new CircuitPart(Pot, Potentiometer.Data, null, Controls: controls),
                new CircuitPart(Probe, TestParts.ProbeData, null),
            ],
            [
                new CircuitWire(1, AtPin(Supply, 2), AtPin(Pot, 1)),
                new CircuitWire(2, AtPin(Supply, 1), AtPin(Pot, 3)),
                new CircuitWire(3, AtPin(Pot, 2), AtPin(Probe, 1)),
            ]));
        return engine;
    }

    [Fact]
    public void The_wiper_starts_halfway_between_the_rails_where_the_pot_says_the_knob_starts()
    {
        var engine = Load();

        Assert.Equal(2.5, engine.Voltage(AtPin(Pot, 2)), OneMillivolt);
        Assert.Equal(NetValue.X, engine.Read(AtPin(Probe, 1)));
    }

    [Theory]
    [InlineData(0, 0, NetValue.Weak0)]
    [InlineData(56, 1, NetValue.Weak0)]
    [InlineData(140, 2.5, NetValue.X)]
    [InlineData(224, 4, NetValue.Weak1)]
    [InlineData(280, 5, NetValue.Weak1)]
    public void Turning_the_knob_moves_the_wiper_s_voltage_and_what_a_digital_input_reads_without_loading_the_circuit_again(
        int angle, double volts, NetValue level)
    {
        var engine = Load();

        engine.SetControl(Pot, Potentiometer.Angle, angle);

        Assert.Equal(volts, engine.Voltage(AtPin(Pot, 2)), OneMillivolt);
        Assert.Equal(level, engine.Read(AtPin(Probe, 1)));
        Assert.Equal((5, 0), (engine.Voltage(AtPin(Supply, 1)), engine.Voltage(AtPin(Supply, 2))));
    }

    [Fact]
    public void A_pot_loaded_with_its_angle_already_set_starts_there()
    {
        var engine = Load(controls: [70]);

        Assert.Equal(1.25, engine.Voltage(AtPin(Pot, 2)), OneMillivolt);
    }

    [Fact]
    public void The_same_angles_in_the_same_order_give_the_same_state()
    {
        static ulong Run()
        {
            var engine = Load();
            foreach (var angle in new[] { 10, 200, 90, 280, 0 })
                engine.SetControl(Pot, Potentiometer.Angle, angle);
            return engine.StateFingerprint();
        }

        Assert.Equal(Run(), Run());
    }
}
