using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Integration.Tests.LcdTechBench;
using static RetroComputer.Integration.Tests.ReferenceBuildRecipes;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>A clean 1 MHz clock</em>, with the core mod, on its reference build (<c>ReferenceBuilds/clean-clock</c>,
/// <see cref="ReferenceBuildRecipes.CleanClock"/>). What the explanation has the player do and read is played on it. Every run
/// takes its Seed from the test and its time from a hand clock.
/// </summary>
public sealed class CleanClockTests : IDisposable
{
    private const string TechId = "core.clean-clock", OscilloscopePart = "core.oscilloscope", OscillatorPart = "core.crystal-oscillator-1mhz";
    private const int Via = 94, Arduino = 7, FirstBoard = 1;

    /// <summary>A breadboard's length, how far the explanation has the player pull the middle of the clock wire.</summary>
    private const int BoardMils = 6300;

    private static readonly TechSucceeded Succeeded = new(TechId, "core.tech.clean-clock");

    /// <summary>The tech is no longer the last one: its success is announced by the unlocking of <em>Waiting on the LCD</em>.</summary>
    private static readonly TechUnlocked Announced = new("core.waiting-on-lcd", "core.tech.waiting-on-lcd", Succeeded);

    private readonly LcdTechBench _bench = new(TechId, "clean-clock", LcdOnTheBuild.Eight2);
    private readonly LcdTechBench _before = new("core.quiet-power", "quiet-power", LcdOnTheBuild.Eight2);

    public void Dispose()
    {
        _bench.Dispose();
        _before.Dispose();
    }

    private TechData Tech => _bench.Tech;

    // The data.

    [Fact]
    public void It_unlocks_once_Quiet_power_succeeds_pays_10_and_asks_for_a_ringing_and_a_clean_clock()
    {
        Assert.Equal([new SucceededTech("core.quiet-power")], Tech.UnlockConditions);
        Assert.Equal(new Money(1000), Tech.Money);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        Assert.Equal(
            [("core.ringing-clock", "work-units-per-second", 0d), ("core.clean-clock", "work-units-per-second", 0d)],
            Tech.SuccessConditions.Select(condition => (condition.ValidationId, condition.Metric, condition.Threshold)));
        Assert.Equal(
            [new UnlockedPart(OscillatorPart, null, SaleMoment.Unlock), new UnlockedPart(OscilloscopePart, "200-mhz", SaleMoment.Completion)],
            Tech.UnlockedParts);
        Assert.Equal([new PartToPlace(OscillatorPart, 1)], Tech.PartsToPlace);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.clean-clock.hint.{hint}"), Tech.Hints);
    }

    [Fact]
    public void The_oscillator_is_on_sale_at_unlock_and_the_200_MHz_oscilloscope_only_once_the_tech_is_completed()
    {
        var follower = new TechData("test.after", "test.tech.after", [new SucceededTech(TechId)]);
        var shop = new Shop(CoreMod.Loaded.Parts, new TechTree([.. CoreMod.Loaded.Techs.Techs, follower], CoreMod.Loaded.Parts, CoreMod.Validations));
        var before = CoreMod.Loaded.Techs.Techs.Select(tech => tech.Id).TakeWhile(id => id != TechId).ToArray();
        IEnumerable<string> Grades(params string[] unlocked) => shop.Offers(unlocked).Where(offer => offer.PartId == OscilloscopePart).Select(offer => offer.Grade);

        Assert.DoesNotContain(shop.Offers(before), offer => offer.PartId == OscillatorPart);
        Assert.Contains(shop.Offers([.. before, TechId]), offer => offer.PartId == OscillatorPart);
        Assert.Equal(["100-mhz"], Grades([.. before, TechId]));
        Assert.Equal(["100-mhz", "200-mhz"], Grades([.. before, TechId, follower.Id]));
    }

    [Fact]
    public void The_money_of_the_tech_covers_the_oscillator_and_its_three_wires()
    {
        var before = Placed("quiet-power");
        var added = Placed("clean-clock").Where(pair => !before.ContainsKey(pair.Key)).Select(pair => pair.Value).Order().ToList();

        Assert.Equal([OscillatorPart, "core.wire", "core.wire", "core.wire"], added);
        Assert.Equal(265, Cost(added));
        Assert.True(Cost(added) <= Tech.Money.Cents);
    }

    // The reference build.

    [Fact]
    public void The_reference_build_is_what_its_recipe_makes_of_the_one_of_Quiet_power()
    {
        CleanClock.WriteIfAsked();
        var (career, workbench) = CleanClock.Derive();

        Assert.True(JsonNode.DeepEquals(career, ReferenceBuildRecipe.Read("clean-clock", "career.json")), "career.json is not what the recipe gives.");
        Assert.True(JsonNode.DeepEquals(workbench, ReferenceBuildRecipe.Read("clean-clock", "workbenches", "main.json")), "main.json is not what the recipe gives.");
    }

    [Fact]
    public void The_oscillator_of_the_reference_build_is_right_and_red_with_its_supply_the_wrong_way_round()
    {
        var expected = Tech.ExpectedConnections;
        Assert.NotNull(expected);
        var topology = Start(_bench.Load()).Snapshot.Topology;
        Assert.All(ExpectedConnectionsEvaluator.Evaluate(expected, topology, OscillatorPart, [7, 8, 14]).Values, state => Assert.Equal(PinState.Right, state));

        var wrong = Start(_bench.Load(change: workbench =>
        {
            Wire(workbench, OscillatorVcc)["to"]!["plugs"]![0]!["hole"] = "tn32";
            Wire(workbench, OscillatorGround)["to"]!["plugs"]![0]!["hole"] = "bp37";
        })).Snapshot.Topology;
        Assert.All(ExpectedConnectionsEvaluator.Evaluate(expected, wrong, OscillatorPart, [7, 14]).Values, state => Assert.Equal(PinState.Wrong, state));
    }

    [Fact]
    public void CH1_is_on_the_column_of_PHI2_which_was_full_its_ground_on_the_rail_above_within_2_cm()
    {
        var workbench = ReferenceBuildRecipe.Read("clean-clock", "workbenches", "main.json");
        var planted = Part(workbench, OscilloscopeId)["pins"]!.AsArray();
        var holes = new[] { 1, 2 }.Select(pin => (string)planted.Single(each => (int)each!["pin"]! == pin)!["hole"]!).ToArray();
        Assert.Equal(["b13", "tn10"], holes);
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.breadboard", out var board));
        var (tip, ground) = (board.Data.Holes.Single(each => each.Name == "b13"), board.Data.Holes.Single(each => each.Name == "tn10"));
        Assert.InRange(double.Hypot(tip.XMils - ground.XMils, tip.YMils - ground.YMils) * 0.00254, 0, 2);

        // Before the swap, the four free holes of the column each held a wire.
        var taken = ReferenceBuildRecipe.Read("quiet-power", "workbenches", "main.json")["wires"]!.AsArray()
            .SelectMany(wire => new[] { wire!["from"]!["plugs"]![0]!, wire["to"]!["plugs"]![0]! })
            .Where(plug => (int)plug["part"]! == FirstBoard && (string?)plug["hole"] is "a13" or "b13" or "c13" or "d13");
        Assert.Equal(4, taken.Count());
    }

    // The two conditions, in either order.

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_two_conditions_are_met_in_either_order_and_the_second_makes_the_tech_succeed(bool ringingFirst)
    {
        var career = _bench.Load();
        var (loop, clock, _) = Start(career);
        bool Met(string validation) => career.IsConditionMet(TechId, Tech.SuccessConditions.Single(each => each.ValidationId == validation));
        var (first, second) = ringingFirst ? ("core.ringing-clock", "core.clean-clock") : ("core.clean-clock", "core.ringing-clock");

        loop.Send(new BendWire(10, OscillatorOut, ringingFirst ? Pulled : []));
        var events = Run(loop, clock, milliseconds: 20).Events;
        Assert.Equal((true, false), (Met(first), Met(second)));
        Assert.DoesNotContain(events, gameEvent => gameEvent is TechSucceeded or TechUnlocked);

        loop.Send(new BendWire(11, OscillatorOut, ringingFirst ? [] : Pulled));
        events = Run(loop, clock, milliseconds: 20).Events;
        Assert.True(Met(first) && Met(second));
        Assert.Equal([Announced], events.OfType<TechUnlocked>());
    }

    [Fact]
    public void The_reference_build_meets_the_clean_clock_and_not_the_ringing_one()
    {
        var career = _bench.Load();
        var (loop, clock, _) = Start(career);

        Run(loop, clock, milliseconds: 20);

        Assert.Equal(
            [true, false],
            new[] { "core.clean-clock", "core.ringing-clock" }.Select(id => career.IsConditionMet(TechId, Tech.SuccessConditions.Single(each => each.ValidationId == id))));
    }

    // What the explanation announces.

    [Fact]
    public void On_the_clock_module_the_edge_is_about_100_ns_and_the_frequency_10_Hz()
    {
        // As step 1 has it: the Arduino's wire moved, CH1 on PHI2 and set, the clock module still there.
        var career = _before.Load(change: workbench =>
        {
            Wire(workbench, 66)["from"]!["plugs"]![0] = new JsonObject { ["part"] = 93, ["hole"] = "b25" };
            var planted = Part(workbench, OscilloscopeId)["pins"]!.AsArray();
            foreach (var (pin, hole) in new[] { (1, "b13"), (2, "tn10") })
            {
                var each = planted.Single(node => (int)node!["pin"]! == pin)!;
                (each["holder"], each["hole"]) = (FirstBoard, hole);
            }
            Set(workbench, ("timebase", 5), ("ch1-scale", 2), ("trigger-source", 0), ("trigger-mode", 1));
        });
        var (loop, clock, _) = Start(career);

        var (snapshot, _) = Run(loop, clock, milliseconds: 1000);

        Assert.InRange(Reading(snapshot, "ch1-rise"), 95, 110);
        Assert.InRange(Reading(snapshot, "ch1-frequency"), 9.9, 10.1);
        Assert.InRange(Reading(snapshot, "ch1-highest"), 4.9, 5.1);
    }

    [Fact]
    public void On_the_oscillator_the_edge_is_about_4_ns_the_frequency_1_MHz_the_screen_blank_and_the_console_in_the_last_loop()
    {
        var (loop, clock, _) = Start(_bench.Load());

        var (snapshot, _) = Run(loop, clock, milliseconds: 40);

        Assert.Equal(1e6, Reading(snapshot, "ch1-frequency"), 1.0);
        Assert.InRange(Reading(snapshot, "ch1-rise"), 3.5, 4.5);
        Assert.InRange(Reading(snapshot, "ch1-dip"), 4.95, 5.01);
        Assert.False(LcdOnTheBuild.Eight2.IsOn(snapshot));
        var cycles = Logged(snapshot);
        Assert.Equal(3, cycles.Select(cycle => cycle.Address).Distinct().Count());
        Assert.All(cycles, cycle => Assert.True(cycle.IsRead));
        Assert.Contains(cycles, cycle => cycle.Data == 0x4C);
        // Each cycle logged comes after 99 the sketch missed.
        Assert.All(cycles.Zip(cycles.Skip(1)), pair => Assert.Equal(99, pair.Second.Missed - pair.First.Missed));
    }

    [Fact]
    public void With_the_wire_pulled_a_board_away_the_clock_falls_under_4_75_V_and_the_program_derails_until_it_is_straight_again()
    {
        var (loop, clock, _) = Start(_bench.Load());
        var loopOfTheProgram = Logged(Run(loop, clock, milliseconds: 40).Snapshot).Select(cycle => cycle.Address).ToHashSet();

        loop.Send(new BendWire(10, OscillatorOut, Pulled));
        var (snapshot, _) = Run(loop, clock, milliseconds: 40);
        Assert.InRange(Reading(snapshot, "ch1-dip"), 4.4, 4.749);
        Assert.InRange(Reading(snapshot, "ch1-highest"), 5.5, 6.5);
        Assert.Contains(Logged(snapshot), cycle => !loopOfTheProgram.Contains(cycle.Address));
        // The chips and the lost processor fight over the data bus, which the workbench shows on their pins.
        Assert.NotEmpty(snapshot.PinConflicts.ToArray());

        loop.Send(new BendWire(11, OscillatorOut, []));
        snapshot = Run(loop, clock, milliseconds: 40).Snapshot;
        Assert.Equal(loopOfTheProgram, Logged(snapshot).Select(cycle => cycle.Address).ToHashSet());
    }

    [Fact]
    public void The_derailed_processor_raises_a_few_short_circuit_events_a_second_not_one_per_cycle()
    {
        var (loop, clock, _) = Start(_bench.Load());
        var events = Run(loop, clock, milliseconds: 40).Events;
        loop.Send(new BendWire(10, OscillatorOut, Pulled));

        var (snapshot, derailed) = Run(loop, clock, milliseconds: 200);

        Assert.Contains(true, snapshot.PinConflicts.ToArray());
        // A pin raises at most one every 100 ms: two or three times each in 240 ms, for the thirty or so pins on the data bus.
        Assert.InRange(events.Concat(derailed).OfType<ShortCircuit>().Count(), 1, 100);
    }

    private static WorkbenchPoint[] Pulled
    {
        get
        {
            var from = BentWires.At(CircuitPoint.AtHole(FirstBoard, "a44"), 93);
            var to = BentWires.At(CircuitPoint.AtHole(FirstBoard, "a13"), 93);
            return [new WorkbenchPoint((int)((from.X + to.X) / 2), (int)(from.Y - BoardMils))];
        }
    }

    private static JsonNode Part(JsonObject workbench, int id) => workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == id)!;

    private static JsonNode Wire(JsonObject workbench, int id) => workbench["wires"]!.AsArray().Single(wire => (int)wire!["id"]! == id)!;

    private static void Set(JsonObject workbench, params (string Control, int Value)[] settings)
    {
        foreach (var (name, value) in settings)
        {
            var controls = workbench["controls"]!.AsArray();
            foreach (var old in controls.Where(each => (int)each!["part"]! == OscilloscopeId && (string)each["control"]! == name).ToList())
                controls.Remove(old);
            controls.Add(new JsonObject { ["part"] = OscilloscopeId, ["control"] = name, ["value"] = value });
        }
    }

    private static (LogicLoop Loop, HandClock Clock, Snapshot Snapshot) Start(Career career)
    {
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return (loop, clock, snapshot);
    }

    /// <summary>Runs on for some simulated time, the reset pressed from 4 to 8 ms of it.</summary>
    private static (Snapshot Snapshot, List<GameEvent> Events) Run(LogicLoop loop, HandClock clock, int milliseconds)
    {
        var events = new List<GameEvent>();
        Snapshot snapshot = null!;
        for (var slice = 0; slice < milliseconds / 4 || slice < 4; slice++)
        {
            if (slice is 1 or 2) loop.Send(new SetControl(100 + slice, Button, "press", slice == 1 ? 1 : 0));
            snapshot = Slice(loop, clock);
            while (loop.TryTakeEvent(out var gameEvent))
            {
                Assert.IsNotType<Rejected>(gameEvent);
                Assert.IsNotType<PartExceptionThrown>(gameEvent);
                Assert.IsNotType<PartBurntOut>(gameEvent);
                events.Add(gameEvent);
            }
        }
        return (snapshot, events);
    }

    private static double Reading(Snapshot snapshot, string field)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet(OscilloscopePart, out var oscilloscope));
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == OscilloscopeId);
        return snapshot.Readings[part.ReadingOffset + oscilloscope.Data.Reading!.Offset(field)];
    }

    private sealed record Cycle(int Address, int Data, bool IsRead, long Missed);

    /// <summary>The last cycles the Arduino logged, oldest first.</summary>
    private static List<Cycle> Logged(Snapshot snapshot)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.arduino-mega", out var arduino));
        var layout = arduino.Data.Reading!;
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Arduino);
        var reading = snapshot.Readings.Slice(part.ReadingOffset, layout.Size).ToArray();
        var count = (long)reading[layout.Offset("count")];
        Assert.True(count >= 24);
        return Enumerable.Range(0, 24).Select(back => (int)((count - 24 + back) % 64))
            .Select(at => new Cycle((int)reading[layout.Offset("address") + at], (int)reading[layout.Offset("data") + at],
                reading[layout.Offset("rw") + at] != 0, (long)reading[layout.Offset("missed") + at]))
            .ToList();
    }
}
