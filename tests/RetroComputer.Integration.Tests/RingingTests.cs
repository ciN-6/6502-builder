using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// Ringing on a real build (ADR-0002), through the rules layer: the reference build of <em>Assembly</em> with the crystal
/// oscillator in the clock module's place, its output wired to PHI2 by one wire bent to the length under test. Through
/// 24 cm the program runs; from 25 cm it derails.
/// </summary>
public sealed class RingingTests : IDisposable
{
    private const string CareerId = "assembly", Oscillator = "core.crystal-oscillator-1mhz", Wire = "core.wire";
    private const int Board = 1, OtherBoard = 93, ClockPlaced = 4, Reset = 6, Arduino = 7, ClockWire = 32, ViaBranch = 309;
    private const int OscillatorId = 800, VccWire = 801, GndWire = 802, OutWire = 803, BranchWire = 804;

    /// <summary>24 cm, 25 cm and a metre, in thousandths of an inch.</summary>
    private const int Cm24 = 9449, Cm25 = 9843, Metre = 39370;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private int _careers;
    private long _command;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Whether the program ran, and everything the Arduino and the LEDs showed, slice after slice.</summary>
    private sealed record Run(bool Ran, List<string> Seen);

    /// <summary>
    /// The build run, the reset pressed from 4 to 8 ms: with the oscillator wired to PHI2
    /// through <paramref name="mils"/> of wire (straight with none), planted on either breadboard, or with the clock module and its own wire stretched to that.
    /// </summary>
    private Run RunBuild(int? mils, bool clockModule = false, int? branchMils = null, int oscillatorOn = Board)
    {
        var data = new DataFolder(Path.Combine(_folder, $"{_careers++}"));
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(CareerId, "main"));
        var career = data.LoadCareer(CareerId, CoreMod.Loaded.Parts);
        career.Inventory.Add(Oscillator, null);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);

        loop.Send(new RemoveWire(++_command, ClockWire));
        if (clockModule)
        {
            Draw(loop, OutWire, Hole("i42"), Hole("a13"), mils);
        }
        else
        {
            loop.Send(new RemovePart(++_command, ClockPlaced));
            // At one end of the board: its legs in the columns free there.
            var (left, right) = oscillatorOn == Board ? (38, 44) : (55, 61);
            CircuitPoint On(string row, int column) => CircuitPoint.AtHole(oscillatorOn, $"{row}{column}");
            loop.Send(new PlacePart(++_command, OscillatorId, Oscillator, null, new WorkbenchPoint(3700, 800),
                [new(14, oscillatorOn, $"f{left}"), new(8, oscillatorOn, $"f{right}"), new(1, oscillatorOn, $"e{left}"), new(7, oscillatorOn, $"e{right}")]));
            var rail = oscillatorOn == Board ? 40 : 45;
            Draw(loop, VccWire, On("g", left), CircuitPoint.AtHole(oscillatorOn, $"bp{rail}"), null);
            Draw(loop, GndWire, On("a", right), CircuitPoint.AtHole(oscillatorOn, $"bn{rail}"), null);
            Draw(loop, OutWire, On("g", right), Hole("a13"), mils);
        }
        if (branchMils is { } branch)
        {
            loop.Send(new RemoveWire(++_command, ViaBranch));
            Draw(loop, BranchWire, Hole("c13"), CircuitPoint.AtHole(OtherBoard, "a25"), branch);
        }

        loop.Send(new SetPower(++_command, On: true));
        var seen = new List<string>();
        // 200 ms at 1 MHz are enough for the program to complete its trial; the clock module, far slower, runs for a second.
        for (var slice = 0; slice < (clockModule ? 250 : 50); slice++)
        {
            if (slice is 1 or 2) loop.Send(new SetControl(++_command, Reset, "press", slice == 1 ? 1 : 0));
            var snapshot = Slice(loop, clock);
            var arduino = snapshot.Topology.Parts.Single(part => part.Part.Id == Arduino);
            seen.Add(string.Join(',', snapshot.Readings.Slice(arduino.ReadingOffset, arduino.Data.Reading!.Size).ToArray()));
            while (loop.TryTakeEvent(out var gameEvent))
            {
                Assert.IsNotType<Rejected>(gameEvent);
                Assert.IsNotType<PartExceptionThrown>(gameEvent);
            }
        }
        return new Run(career.RecordsOf("core.assembly").ContainsKey(new RecordId("core.rotation", "work-units-per-second")), seen);
    }

    private static CircuitPoint Hole(string name) => CircuitPoint.AtHole(Board, name);

    /// <summary>A wire drawn between two holes, with one Bend that makes it the length asked for, if one is.</summary>
    private void Draw(LogicLoop loop, int id, CircuitPoint from, CircuitPoint to, int? mils)
    {
        WorkbenchPoint[]? bends = mils is { } length ? [Bend(At(from), At(to), length)] : null;
        loop.Send(new AddWire(++_command, id, Wire, null, from, to, bends));
    }

    private static (double X, double Y) At(CircuitPoint point)
    {
        var board = CoreMod.Loaded.Parts.TryGet("core.breadboard", out var part) ? part.Data : throw new InvalidOperationException();
        var hole = board.HolesAt(null).Single(each => each.Name == point.Hole);
        return (hole.XMils, hole.YMils + (point.PartId == OtherBoard ? 2500 : 0));
    }

    /// <summary>The point straight below the middle of two others that makes the way through it as long as asked.</summary>
    private static WorkbenchPoint Bend((double X, double Y) from, (double X, double Y) to, int length)
    {
        var (x, y) = (Math.Round((from.X + to.X) / 2), (from.Y + to.Y) / 2);
        double Through(double down) => Distance(from, (x, y + down)) + Distance((x, y + down), to);
        Assert.True(Through(0) <= length, $"The holes are farther apart than {length} mils.");
        var (low, high) = (0.0, (double)length);
        for (var i = 0; i < 60; i++)
        {
            var middle = (low + high) / 2;
            (low, high) = Through(middle) < length ? (middle, high) : (low, middle);
        }
        var bend = new WorkbenchPoint((int)x, (int)Math.Round(y + low));
        Assert.InRange(Distance(from, (bend.XMils, bend.YMils)) + Distance((bend.XMils, bend.YMils), to), length - 2, length + 2);
        return bend;

        static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }

    [Fact]
    public void Through_24_cm_of_wire_the_program_runs() => Assert.True(RunBuild(Cm24).Ran);

    [Fact]
    public void Through_25_cm_of_wire_the_program_derails_twice_the_same_way()
    {
        var healthy = RunBuild(Cm24);
        var first = RunBuild(Cm25);
        var second = RunBuild(Cm25);

        Assert.False(first.Ran);
        Assert.False(second.Ran);
        Assert.Equal(first.Seen, second.Seen);
        Assert.NotEqual(healthy.Seen, first.Seen);
    }

    [Fact]
    public void A_longer_branch_of_the_clock_s_net_changes_nothing_for_the_processor()
    {
        var short24 = RunBuild(Cm24);
        var branched = RunBuild(Cm24, branchMils: Metre);

        Assert.True(branched.Ran);
        Assert.Equal(short24.Seen, branched.Seen);
    }

    [Fact]
    public void The_clock_module_through_a_metre_of_wire_is_heard_as_through_a_short_one()
    {
        var near = RunBuild(6000, clockModule: true);
        var far = RunBuild(Metre, clockModule: true);

        Assert.True(near.Seen.Distinct().Count() > 10, "The processor runs.");
        Assert.Equal(near.Seen, far.Seen);
    }

    [Theory]
    [InlineData(Board)]
    [InlineData(OtherBoard)]
    public void A_straight_wire_from_the_oscillator_on_either_breadboard_runs_the_program(int board) =>
        Assert.True(RunBuild(null, oscillatorOn: board).Ran);

    /// <summary>
    /// No straight wire on the reference builds' two breadboards, one above the other, is long enough to derail: not even from
    /// one corner to the far one.
    /// </summary>
    [Theory]
    [InlineData(Board, "j1", Board, "bn50")]
    [InlineData(Board, "j1", OtherBoard, "bn50")]
    public void The_two_breadboards_of_the_reference_builds_are_under_24_cm_corner_to_corner(int fromBoard, string from, int toBoard, string to)
    {
        var (a, b) = (At(CircuitPoint.AtHole(fromBoard, from)), At(CircuitPoint.AtHole(toBoard, to)));

        Assert.InRange(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)), 4000, Cm24);
    }
}
