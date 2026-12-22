using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// What the contract gained with the LEDs: a chip's visual values, averaged in the snapshot over the window since the
/// one before; and a validation whose one judge reads every copy of its interface part, ordered along the workbench.
/// </summary>
public sealed class VisualAndEveryCopyTests
{
    [Fact]
    public void A_chip_s_visual_value_shows_in_the_snapshot_as_its_average_since_the_snapshot_before()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Lamp.Id, 1);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, 5, TestParts.Lamp.Id, null, default));

        var off = driver.Slice();
        Assert.Equal(1, off.Topology.VisualCount);
        Assert.Equal([0f], off.PartVisuals.ToArray());

        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        var lit = driver.Slice();
        var lamp = lit.Topology.Parts.Single(part => part.Part.Id == 5);
        Assert.Equal(0.25, lit.PartVisuals[lamp.VisualOffset], 3);

        driver.Send(id => new SetPower(id, On: false));
        Assert.Equal([0f], driver.Slice().PartVisuals.ToArray());
    }

    [Fact]
    public void A_validation_that_reads_every_copy_gets_one_judge_seeing_them_left_to_right()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Flag.Id, 3);
        var validation = new EveryFlag();
        var tech = new TechData("test.flags", "test.tech.flags", [], successConditions: [new SuccessCondition(validation.Id, "work-units-per-second", 0)], source: "flags.json");
        var driver = new LoopDriver(career, techs: new TechTree([tech], TestParts.Registry(), [validation]));
        driver.Send(id => new PlacePart(id, 11, TestParts.Flag.Id, null, new WorkbenchPoint(900, 0)));
        driver.Send(id => new PlacePart(id, 12, TestParts.Flag.Id, null, new WorkbenchPoint(100, 300)));
        driver.Send(id => new PlacePart(id, 13, TestParts.Flag.Id, null, new WorkbenchPoint(100, 0)));
        driver.Send(id => new SetControl(id, 12, "on", 1));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();

        var run = Assert.Single(driver.Loop.Runs);
        Assert.Equal([13, 12, 11], run.PartIds);
        // At x 100 the flag above comes first; the one switched on is second.
        Assert.Equal(3, validation.Seen.Copies);
        Assert.Equal([false, true, false], validation.Seen.High);

        driver.Send(id => new SetControl(id, 11, "on", 1));
        driver.Slice();
        Assert.Single(driver.Loop.Runs);
        Assert.Equal([false, true, true], validation.Seen.High);
    }

    [Fact]
    public void A_judge_reads_the_voltage_and_the_current_of_every_copy()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Gauge.Id, 2);
        var validation = new EveryGauge();
        var tech = new TechData("test.gauges", "test.tech.gauges", [], successConditions: [new SuccessCondition(validation.Id, "work-units-per-second", 0)], source: "gauges.json");
        var driver = new LoopDriver(career, techs: new TechTree([tech], TestParts.Registry(), [validation]));
        driver.Send(id => new PlacePart(id, 11, TestParts.Gauge.Id, null, new WorkbenchPoint(900, 0)));
        driver.Send(id => new PlacePart(id, 12, TestParts.Gauge.Id, null, new WorkbenchPoint(100, 0)));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        Assert.Equal([(0, 0), (0, 0)], validation.Seen);

        driver.Send(id => new SetControl(id, 11, "on", 1));
        driver.Slice();

        // Copy 1 is the one on the right: its element pushes 2.5 mA into its net, half way to 5 V.
        Assert.Equal([(0, 0), (2.5, 0.0025)], validation.Seen.Select(seen => (Math.Round(seen.Volts, 6), Math.Round(seen.Amperes, 9))));
        Assert.Equal(validation.Seen[0], validation.Itself);
    }

    /// <summary>Keeps the voltage of every gauge and the current of its first element.</summary>
    private sealed class EveryGauge : IValidation, IJudge
    {
        public (double Volts, double Amperes)[] Seen { get; private set; } = [];

        /// <summary>What the members that name no copy read, of the first copy as the judge begins.</summary>
        public (double Volts, double Amperes) Itself { get; private set; } = (-1, -1);

        public string Id => "test.every-gauge";

        public string InterfacePart => TestParts.Gauge.Id;

        public bool ReadsEveryCopy => true;

        public int TrialLength => 1;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => this;

        public void Begin(IJudgeContext context)
        {
            Itself = (context.Voltage(1), context.Current(0));
            Observe(context);
        }

        public void Observe(IJudgeContext context) =>
            Seen = [.. Enumerable.Range(0, context.Copies).Select(copy => (context.VoltageOfCopy(copy, 1), context.CurrentOfCopy(copy, 0)))];
    }

    /// <summary>Reads every flag and keeps which are high, in the order its judge sees them.</summary>
    private sealed class EveryFlag : IValidation
    {
        public (int Copies, bool[] High) Seen { get; private set; } = (0, []);

        public string Id => "test.every-flag";

        public string InterfacePart => TestParts.Flag.Id;

        public bool ReadsEveryCopy => true;

        public int TrialLength => 1;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => new Judge(this);

        private sealed class Judge(EveryFlag validation) : IJudge
        {
            public void Begin(IJudgeContext context) => Observe(context);

            public void Observe(IJudgeContext context)
            {
                var high = new bool[context.Copies];
                for (var c = 0; c < high.Length; c++)
                    high[c] = context.ReadCopy(c, 1).IsHigh();
                validation.Seen = (context.Copies, high);
            }
        }
    }
}
