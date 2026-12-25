using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The ringing clock and the clean clock on a real build, through the rules layer: the reference build of <em>Assembly</em>
/// with the crystal oscillator wired to PHI2 by one wire bent to the length under test, or with its clock module, and an
/// oscilloscope whose first probe is planted on the row of PHI2. A tech of the test succeeds on both validations.
/// </summary>
public sealed class ClockValidationTests : IDisposable
{
    private const string CareerId = "assembly", Oscillator = "core.crystal-oscillator-1mhz", OscilloscopePart = "core.oscilloscope";
    private const string Ringing = "core.ringing-clock", Clean = "core.clean-clock";
    private const int Board = 1, OtherBoard = 93, ClockPlaced = 4, Reset = 6, ClockWire = 32;
    private const int OscillatorId = 800, VccWire = 801, GndWire = 802, OutWire = 803, OscilloscopeId = 810;

    /// <summary>10 and 25 cm, in thousandths of an inch: the holes joined are more than 8 cm apart.</summary>
    private const int Cm10 = 3937, Cm25 = 9843;

    private static readonly TechData Judged = new("test.clocks", "test.tech.clocks", [],
        successConditions: [new SuccessCondition(Ringing, "work-units-per-second", 1), new SuccessCondition(Clean, "work-units-per-second", 1)]);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private int _careers;
    private long _command;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Which of the two conditions were met, and the last gap of each validation whose condition was not.</summary>
    private sealed record Verdict(bool Rings, bool IsClean, Gap? RingingGap, Gap? CleanGap);

    private Verdict Judge(string grade, int? mils, string tip = "d13", string? ground = "tn10")
    {
        var data = new DataFolder(Path.Combine(_folder, $"{_careers++}"));
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(CareerId, "main"));
        var career = data.LoadCareer(CareerId, CoreMod.Loaded.Parts);
        career.Inventory.Add(Oscillator, null);
        career.Inventory.Add(OscilloscopePart, grade);
        var clock = new HandClock();
        var techs = new TechTree([.. CoreMod.Loaded.Techs.Techs, Judged], CoreMod.Loaded.Parts, CoreMod.Validations);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, techs);

        // With a length, the oscillator takes the clock module's place, as in the ringing tests.
        if (mils is not null)
        {
            loop.Send(new RemoveWire(++_command, ClockWire));
            loop.Send(new RemovePart(++_command, ClockPlaced));
            loop.Send(new PlacePart(++_command, OscillatorId, Oscillator, null, new WorkbenchPoint(3700, 800),
                [new(14, Board, "f38"), new(8, Board, "f44"), new(1, Board, "e38"), new(7, Board, "e44")]));
            Draw(loop, VccWire, "g38", "bp40", null);
            Draw(loop, GndWire, "a44", "bn40", null);
            Draw(loop, OutWire, "g44", "a13", mils);
        }
        loop.Send(new PlacePart(++_command, OscilloscopeId, OscilloscopePart, grade, new WorkbenchPoint(9000, 0)));
        loop.Send(new PlaceProbe(++_command, OscilloscopeId, 0, Hole(tip), ground is null ? null : Hole(ground)));

        loop.Send(new SetPower(++_command, On: true));
        var events = new List<GameEvent>();
        // 200 ms at 1 MHz are two hundred trials; the clock module, at the reference build's 10 Hz, needs a second.
        var slices = mils is null ? 250 : 50;
        for (var slice = 0; slice < slices; slice++)
        {
            if (slice is 1 or 2) loop.Send(new SetControl(++_command, Reset, "press", slice == 1 ? 1 : 0));
            if (slice == slices - 1) loop.Send(new AskHint(++_command, Judged.Id));
            Slice(loop, clock);
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }
        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<PartExceptionThrown>());

        var seen = events.OfType<HintGiven>().Single().Seen;
        Gap? GapOf(string validation) => seen.SingleOrDefault(each => each.ValidationId == validation)?.LastGap;
        bool Met(string validation) => career.IsConditionMet(Judged.Id, Judged.SuccessConditions.Single(each => each.ValidationId == validation));
        return new Verdict(Met(Ringing), Met(Clean), GapOf(Ringing), GapOf(Clean));
    }

    private static CircuitPoint Hole(string name) => CircuitPoint.AtHole(Board, name);

    private void Draw(LogicLoop loop, int id, string from, string to, int? mils) =>
        loop.Send(new AddWire(++_command, id, "core.wire", null, Hole(from), Hole(to), BentWires.Bends(Hole(from), Hole(to), mils, OtherBoard)));

    [Theory]
    [InlineData("100-mhz")]
    [InlineData("200-mhz")]
    public void Through_25_cm_of_wire_the_clock_rings_and_is_not_clean(string grade)
    {
        var verdict = Judge(grade, Cm25);

        Assert.Equal((true, false), (verdict.Rings, verdict.IsClean));
        Assert.Equal("core.clock.gap.ringing", verdict.CleanGap!.Value.Key);
        Assert.InRange(verdict.CleanGap.Value.Received, 4400, 4749);
    }

    [Theory]
    [InlineData("100-mhz")]
    [InlineData("200-mhz")]
    public void Through_10_cm_of_wire_the_clock_is_clean_and_does_not_ring(string grade)
    {
        var verdict = Judge(grade, Cm10);

        Assert.Equal((false, true), (verdict.Rings, verdict.IsClean));
        Assert.Equal("core.clock.gap.no-dip", verdict.RingingGap!.Value.Key);
    }

    /// <summary>
    /// Where the clock stops being judged clean and starts to ring: 24.3 cm (9553 mils) seen through 100 MHz, 19.5 cm
    /// (7668 mils) through 200 MHz, which shows more of the dip.
    /// </summary>
    [Theory]
    [InlineData("100-mhz", 9541, 9565)]
    [InlineData("200-mhz", 7656, 7680)]
    public void The_wire_from_which_the_clock_is_no_longer_clean_is_shorter_at_200_MHz(string grade, int clean, int rings)
    {
        var (shorter, longer) = (Judge(grade, clean), Judge(grade, rings));

        Assert.Equal((false, true), (shorter.Rings, shorter.IsClean));
        Assert.Equal((true, false), (longer.Rings, longer.IsClean));
    }

    [Theory]
    [InlineData("100-mhz")]
    [InlineData("200-mhz")]
    public void The_clock_module_s_clock_passes_neither(string grade)
    {
        var verdict = Judge(grade, mils: null);

        Assert.Equal((false, false), (verdict.Rings, verdict.IsClean));
        Assert.Equal("core.clock.gap.frequency", verdict.CleanGap!.Value.Key);
    }

    [Theory]
    [InlineData("100-mhz", Cm10)]
    [InlineData("100-mhz", Cm25)]
    [InlineData("200-mhz", Cm10)]
    [InlineData("200-mhz", Cm25)]
    public void A_ground_too_far_from_the_tip_passes_neither(string grade, int mils)
    {
        var verdict = Judge(grade, mils, ground: "tn48");

        Assert.Equal((false, false), (verdict.Rings, verdict.IsClean));
        Assert.Equal("core.clock.gap.ground-far", verdict.CleanGap!.Value.Key);
        Assert.Equal("core.clock.gap.ground-far", verdict.RingingGap!.Value.Key);
    }

    [Theory]
    [InlineData("d12", "tn10", "core.clock.gap.probe")]
    [InlineData("d13", null, "core.clock.gap.ground")]
    [InlineData("d13", "tp10", "core.clock.gap.ground")]
    public void A_probe_badly_placed_passes_neither_and_is_said(string tip, string? ground, string gap)
    {
        var verdict = Judge("100-mhz", Cm10, tip, ground);

        Assert.Equal((false, false), (verdict.Rings, verdict.IsClean));
        Assert.Equal(gap, verdict.CleanGap!.Value.Key);
        Assert.Equal(gap, verdict.RingingGap!.Value.Key);
    }
}
