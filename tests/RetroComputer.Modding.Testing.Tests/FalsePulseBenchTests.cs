namespace RetroComputer.Modding.Testing.Tests;

/// <summary>A false pulse on the part test bench (contract 0.35.0): a modder's chip takes it as the engine would hand it.</summary>
public sealed class FalsePulseBenchTests
{
    private static readonly PartData Counter = new(
        "test.counter", "test.part.counter",
        [new(1, "CK", PinKind.Input) { Edge = new EdgeThresholds(1, 4) }, new(2, "OUT", PinKind.PushPull)],
        new ModulePackage(2), new Money(1));

    private sealed class Chip : IChip
    {
        private bool _out;

        public List<int> Pulses { get; } = [];

        public void OnInputsChanged(IChipContext context) => context.Drive(2, _out ? NetValue.Strong1 : NetValue.Strong0);

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnFalsePulse(IChipContext context, int pin)
        {
            Pulses.Add(pin);
            _out = true;
            context.Drive(2, NetValue.Strong1);
        }
    }

    [Fact]
    public void A_false_pulse_reaches_the_chip_and_what_it_drives_settles()
    {
        var bench = new PartTestBench(1);
        var chip = new Chip();
        var part = bench.Place(Counter, chip);
        var output = bench.AddNet();
        bench.Connect(part, 2, output);

        bench.FalsePulse(part, 1);

        Assert.Equal([1], chip.Pulses);
        Assert.Equal(NetValue.Strong1, bench.Read(output));
    }

    [Fact]
    public void A_pin_the_part_does_not_have_is_refused()
    {
        var bench = new PartTestBench(1);
        var part = bench.Place(Counter, new Chip());

        Assert.Throws<ArgumentOutOfRangeException>(() => bench.FalsePulse(part, 3));
    }
}
