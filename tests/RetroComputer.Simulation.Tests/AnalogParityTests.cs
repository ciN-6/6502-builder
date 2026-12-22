using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Simulation.Tests;

/// <summary>The part test bench gives the same levels, voltages and currents as the engine, on the same circuits.</summary>
public sealed class AnalogParityTests
{
    private const int Nets = 8;

    /// <summary>
    /// Circuits drawn from a seed: a supply on nets 0 and 1, an output behind 50 Ω on net 2, a source element on net 3,
    /// and resistors, LEDs and a push-button joining nets at random, the button pressed, then released.
    /// </summary>
    [Fact]
    public void Circuits_drawn_at_random_read_the_same_on_the_bench_and_on_the_engine()
    {
        for (var seed = 1UL; seed <= 400; seed++)
        {
            var random = new SeededRandom(seed);
            var parts = new List<(PartData Data, Func<IChip>? Chip, int[] Nets)>
            {
                (TestParts.SupplyData, () => new Supply(), [0, 1]),
                (Output, () => new Tie(random.NextBoolean() ? NetValue.Strong1 : NetValue.Strong0), [2]),
                (Source, null, [3]),
                (Button, null, TwoNets(random)),
            };
            for (var i = 0; i < 10; i++)
                parts.Add((random.NextInt32(3) == 0 ? Led : Resistor(random), null, TwoNets(random)));

            // One circuit in two has a meter on every net, which makes them all analog; the others mix in logic nets.
            var allAnalog = seed % 2 == 0;
            for (var net = 0; allAnalog && net < Nets; net++)
                parts.Add((Meter, null, [net]));

            var bench = new PartTestBench(seed: 1);
            var nets = Enumerable.Range(0, Nets).Select(_ => bench.AddNet()).ToArray();
            var chips = parts.Select(part => part.Chip?.Invoke()).ToArray();
            var placed = parts.Select((part, p) => bench.Place(part.Data, chips[p])).ToArray();
            for (var p = 0; p < parts.Count; p++)
            {
                for (var pin = 0; pin < parts[p].Nets.Length; pin++)
                    bench.Connect(placed[p], pin + 1, nets[parts[p].Nets[pin]]);
            }

            // On the engine, every pin is wired to the first pin on its net.
            var first = new CircuitPoint?[Nets];
            var wires = new List<CircuitWire>();
            for (var p = 0; p < parts.Count; p++)
            {
                for (var pin = 0; pin < parts[p].Nets.Length; pin++)
                {
                    var (net, point) = (parts[p].Nets[pin], CircuitPoint.AtPin(p + 1, pin + 1));
                    if (first[net] is { } start)
                        wires.Add(new CircuitWire(wires.Count + 1, start, point));
                    first[net] ??= point;
                }
            }
            var engine = new SimulationEngine(seed: 1);
            engine.Load(new Circuit([.. parts.Select((part, p) => new CircuitPart(p + 1, part.Data, chips[p]))], wires));

            Compare();
            bench.SetControl(placed[3], "press", 1);
            engine.SetControl(4, 0, 1);
            Compare();
            bench.SetControl(placed[3], "press", 0);
            engine.SetControl(4, 0, 0);
            Compare();

            void Compare()
            {
                for (var net = 0; net < Nets; net++)
                {
                    if (first[net] is not { } point) continue;
                    Assert.True(bench.Read(nets[net]) == engine.Read(point), $"Seed {seed}, net {net}: {bench.Read(nets[net])} on the bench, {engine.Read(point)} on the engine.");
                    Assert.Equal(engine.Voltage(point), bench.Voltage(nets[net]), 1e-5);
                }
                for (var p = 0; p < parts.Count; p++)
                {
                    if (parts[p].Data.AnalogElements.Count == 0) continue;
                    Assert.Equal(engine.Current(p + 1, 0), bench.Current(placed[p], 0), 1e-6);
                }
                if (allAnalog)
                    CheckKirchhoff();
            }

            // What comes into each net no supply holds adds up to nothing: the voltages are the circuit's, not only the same.
            void CheckKirchhoff()
            {
                var amperes = new double[Nets];
                for (var p = 0; p < parts.Count; p++)
                {
                    var on = parts[p].Nets;
                    if (parts[p].Data.Resistors is [var resistor])
                    {
                        var through = (bench.Voltage(nets[on[0]]) - bench.Voltage(nets[on[1]])) / resistor.Ohms;
                        amperes[on[0]] -= through;
                        amperes[on[1]] += through;
                    }
                    else if (ReferenceEquals(parts[p].Data, Led))
                    {
                        amperes[on[0]] -= bench.Current(placed[p], 0);
                        amperes[on[1]] += bench.Current(placed[p], 0);
                    }
                    else if (ReferenceEquals(parts[p].Data, Source))
                    {
                        amperes[on[0]] += bench.Current(placed[p], 0);
                    }
                }
                for (var net = 3; net < Nets; net++)
                {
                    // The button joins its two nets while pressed: only their sum balances.
                    if (parts[3].Nets.Contains(net) && bench.ControlValue(placed[3], "press") == 1) continue;
                    Assert.True(Math.Abs(amperes[net]) < 1e-6, $"Seed {seed}, net {net}: {amperes[net]} A too many.");
                }
            }
        }
    }

    private static int[] TwoNets(SeededRandom random)
    {
        var first = random.NextInt32(Nets);
        return [first, (first + 1 + random.NextInt32(Nets - 1)) % Nets];
    }

    private static PartData Resistor(SeededRandom random)
    {
        double[] values = [15, 220, 1000, 4700, 11_000];
        return new PartData(
            "test.resistor", "test.part.resistor", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
            new TwoLeadPackage(), new Money(1), resistors: [new ResistorData(1, 2, values[random.NextInt32(values.Length)])]);
    }

    private static readonly PartData Led = new(
        "test.led", "test.part.led", [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1), analogElements: [new OneWayElementData(1, 2, 2, 10)]);

    private static readonly PartData Output = new(
        "test.output", "test.part.output", [new(1, "OUT", PinKind.PushPull) { OutputOhms = 50 }], new ModulePackage(1), new Money(1));

    private static readonly PartData Source = new(
        "test.source", "test.part.source", [new(1, "V0", PinKind.Analog)], new ModulePackage(1), new Money(1),
        analogElements: [new SourceElementData(1, 1 / 11_000.0, 3)]);

    /// <summary>Takes a voltage and loads nothing.</summary>
    private static readonly PartData Meter = new(
        "test.meter", "test.part.meter", [new(1, "IN", PinKind.Analog)], new ModulePackage(1), new Money(1));

    private static readonly PartData Button = new(
        "test.contact", "test.part.contact", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new ModulePackage(2), new Money(1),
        controls: [new ControlData("press", "test.control.press", ControlKind.PushButton)], contacts: [new ContactData([1, 2], "press")]);
}
