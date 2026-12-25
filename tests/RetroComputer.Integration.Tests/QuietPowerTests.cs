using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using static RetroComputer.Integration.Tests.LcdTechBench;
using static RetroComputer.Integration.Tests.ReferenceBuildRecipes;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>Quiet power</em>, with the core mod, on its reference build (<c>ReferenceBuilds/quiet-power</c>,
/// <see cref="ReferenceBuildRecipes.QuietPower"/>). The steps, times and voltages the explanation announces are played and
/// read on it. Every run takes its Seed from the test and its time from a hand clock.
/// </summary>
public sealed class QuietPowerTests : IDisposable
{
    private const string TechId = "core.quiet-power", OscilloscopePart = "core.oscilloscope", CapacitorPart = "core.capacitor-100n";
    private const string Message = "\u00FFHello,\nworld!", Lost = "Hello,\nworld!";

    private const int PowerModule = 2, Via = 94, Lcd = 700;

    private static readonly TechSucceeded Succeeded = new(TechId, "core.tech.quiet-power");

    /// <summary>The tech is no longer the last one: its success is announced by the unlocking of <em>A clean 1 MHz clock</em>.</summary>
    private static readonly TechUnlocked Announced = new("core.clean-clock", "core.tech.clean-clock", Succeeded);

    private readonly LcdTechBench _bench = new(TechId, "quiet-power", LcdOnTheBuild.Eight2);

    public void Dispose() => _bench.Dispose();

    private TechData Tech => _bench.Tech;

    // The data.

    [Fact]
    public void It_unlocks_once_RAM_for_the_stack_succeeds_pays_110_sells_the_oscilloscope_and_the_capacitor_and_asks_for_the_block_and_the_message()
    {
        Assert.Equal([new SucceededTech("core.ram-for-stack")], Tech.UnlockConditions);
        Assert.Equal(new Money(11000), Tech.Money);
        Assert.Equal(1, Tech.SimulationSpeedCeiling);
        Assert.Equal(
            [("core.whole-message", "work-units-per-second", 0d, "core.whole-message{message=\"\\u2588Hello, \\nworld!\"}")],
            Tech.SuccessConditions.Select(condition => (condition.ValidationId, condition.Metric, condition.Threshold, condition.ValidationKey)));
        Assert.Equal([new UnlockedPart(OscilloscopePart, null, SaleMoment.Unlock), new UnlockedPart(CapacitorPart, null, SaleMoment.Unlock)], Tech.UnlockedParts);
        Assert.Equal([new PartToPlace(OscilloscopePart, 1), new PartToPlace(CapacitorPart, 1)], Tech.PartsToPlace);
        Assert.Equal(Enumerable.Range(1, 5).Select(hint => $"core.tech.quiet-power.hint.{hint}"), Tech.Hints);
    }

    [Fact]
    public void The_oscilloscope_is_not_on_sale_before_this_tech_and_then_at_100_MHz_only()
    {
        var shop = new Shop(CoreMod.Loaded.Parts, CoreMod.Loaded.Techs);
        var before = CoreMod.Loaded.Techs.Techs.Select(tech => tech.Id).TakeWhile(id => id != TechId).ToArray();

        Assert.DoesNotContain(shop.Offers(before), offer => offer.PartId is OscilloscopePart or CapacitorPart);
        var offers = shop.Offers([.. before, TechId]);
        Assert.Equal(["100-mhz"], offers.Where(offer => offer.PartId == OscilloscopePart).Select(offer => offer.Grade));
        Assert.Single(offers, offer => offer.PartId == CapacitorPart);
    }

    [Fact]
    public void The_money_of_the_tech_covers_the_oscilloscope_the_capacitor_and_no_wire_is_added()
    {
        var before = Placed("ram-for-stack");
        var added = Placed("quiet-power").Where(pair => !before.ContainsKey(pair.Key)).Select(pair => pair.Value).Order().ToList();

        Assert.Equal([CapacitorPart, OscilloscopePart], added);
        Assert.Equal(10010, Cost(added));
        Assert.True(Cost(added) <= Tech.Money.Cents);
    }

    // The reference build.

    [Fact]
    public void The_reference_build_is_what_its_recipe_makes_of_the_one_of_RAM_for_the_stack()
    {
        QuietPower.WriteIfAsked();
        var (career, workbench) = QuietPower.Derive();

        Assert.True(JsonNode.DeepEquals(career, ReferenceBuildRecipe.Read("quiet-power", "career.json")), "career.json is not what the recipe gives.");
        Assert.True(JsonNode.DeepEquals(workbench, ReferenceBuildRecipe.Read("quiet-power", "workbenches", "main.json")), "main.json is not what the recipe gives.");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void The_listing_of_the_explanation_is_the_one_the_reference_build_runs(string language) =>
        Assert.Equal(FullBlock.ReplaceLineEndings("\n").Trim('\n') + "\n", Assert.Single(_bench.Listings(language)));

    [Fact]
    public void The_capacitor_of_the_reference_build_is_right_and_red_with_both_legs_on_one_rail()
    {
        var expected = Tech.ExpectedConnections;
        Assert.NotNull(expected);
        var topology = Start(_bench.Load()).Snapshot.Topology;
        Assert.All(ExpectedConnectionsEvaluator.Evaluate(expected, topology, CapacitorPart, [1, 2]).Values, state => Assert.Equal(PinState.Right, state));

        var wrong = Start(_bench.Load(change: workbench => Part(workbench, Capacitor)["pins"]![1]!["hole"] = "bp15")).Snapshot.Topology;
        Assert.All(ExpectedConnectionsEvaluator.Evaluate(expected, wrong, CapacitorPart, [1, 2]).Values, state => Assert.Equal(PinState.Wrong, state));
    }

    [Theory]
    [InlineData(1, 6, false, 2)] // CH1 on the LCD's E, its ground on the minus rail
    [InlineData(3, 17, true, 4)] // CH2 on PB7 of the 65C22
    public void Each_probe_is_on_the_column_the_explanation_names_its_ground_on_the_minus_rail_within_2_cm(
        int tip, int pin, bool onThe65C22, int ground)
    {
        var topology = Start(_bench.Load()).Snapshot.Topology;
        int Net(int part, int number) => topology.Parts.Single(each => each.Part.Id == part).NetOfPin[number - 1];
        Assert.Equal(Net(onThe65C22 ? Via : Lcd, pin), Net(OscilloscopeId, tip));
        Assert.Equal(Net(PowerModule, 2), Net(OscilloscopeId, ground));

        var planted = Part(ReferenceBuildRecipe.Read("quiet-power", "workbenches", "main.json"), OscilloscopeId)["pins"]!.AsArray();
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.breadboard", out var board));
        var (from, to) = (At(tip), At(ground));
        Assert.InRange(double.Hypot(from.XMils - to.XMils, from.YMils - to.YMils) * 0.00254, 0, 2);

        HoleData At(int probePin)
        {
            var hole = (string)planted.Single(each => (int)each!["pin"]! == probePin)!["hole"]!;
            return board.Data.Holes.Single(each => each.Name == hole);
        }
    }

    // The reference build, run.

    [Fact]
    public void The_reference_build_shows_the_block_20_seconds_after_the_reset_and_succeeds_71_seconds_after_it()
    {
        var (screens, events, _) = _bench.Run(null, seconds: 80);

        Assert.Equal(Message, screens[^1].Text);
        Assert.InRange(SecondsAfterReset(screens.First(screen => screen.Text == "\u00FF\n")), 19.5, 21);
        Assert.InRange(SecondsAfterReset(screens[^1]), 70, 71.5);
        Assert.Equal([Announced], events.OfType<TechUnlocked>());
    }

    [Fact]
    public void Without_the_capacitor_the_block_is_lost_the_rest_shows_and_the_tech_does_not_succeed()
    {
        var (screens, events, _) = _bench.Run(null, seconds: 80, change: TakeCapacitorOff);

        Assert.Equal(Lost, screens[^1].Text);
        Assert.InRange(SecondsAfterReset(screens.First(screen => screen.Text == "H\n")), 23, 25);
        Assert.Empty(events.OfType<TechSucceeded>());
        Assert.Empty(events.OfType<TechUnlocked>());
    }

    [Fact]
    public void Without_port_B_put_to_00_nothing_happens_and_the_tech_succeeds_with_no_capacitor()
    {
        var program = (string)Part(ReferenceBuildRecipe.Read("quiet-power", "workbenches", "main.json"), Rom)["source"]!;

        var (screens, events, _) = _bench.Run(Replaced(program, "  lda #$00\n  sta PORTB\n", ""), seconds: 5, fastClock: true, change: TakeCapacitorOff);

        Assert.Equal(Message, screens[^1].Text);
        Assert.Equal([Announced], events.OfType<TechUnlocked>());
    }

    // The oscilloscope, as the explanation sets it.

    [Theory]
    [InlineData(false, 1.6, 1.8)]
    [InlineData(true, 0.2, 0.9)]
    public void Armed_after_the_reset_it_keeps_the_spike_on_E_19_seconds_later_again_after_another_reset(bool capacitor, double low, double high)
    {
        // An oscilloscope as it comes from the Shop: only the four settings the explanation names are changed, then ARM.
        var career = _bench.Load(change: workbench =>
        {
            if (!capacitor) TakeCapacitorOff(workbench);
            foreach (var control in workbench["controls"]!.AsArray()
                .Where(control => (int)control!["part"]! == OscilloscopeId && (string)control["control"]! is "timebase" or "ch1-scale" or "trigger-source" or "trigger-mode").ToList())
            {
                control!["value"] = (string)control["control"]! switch { "timebase" => 18, "ch1-scale" => 2, _ => 0 };
            }
        });
        var (loop, clock, _) = Start(career);
        long command = 10;
        void Set(string control, int value) => loop.Send(new SetControl(++command, OscilloscopeId, control, value));
        Set("timebase", 3);
        Set("ch1-scale", 1);
        Set("trigger-source", 1);
        Set("trigger-mode", 2);

        foreach (var reset in new long[] { 0, 90_000 })
        {
            long pressed = (reset + 200) * Millisecond, released = (reset + 500) * Millisecond, armed = (reset + 1000) * Millisecond;
            var captured = 0L;
            var before = 0d;
            Snapshot snapshot;
            var time = reset * Millisecond;
            do
            {
                if (time == pressed) loop.Send(new SetControl(++command, Button, "press", 1));
                if (time == released) loop.Send(new SetControl(++command, Button, "press", 0));
                if (time == armed) Set("arm", 1);
                if (time == armed + 100 * Millisecond) Set("arm", 0);
                snapshot = Slice(loop, clock);
                time = snapshot.SimulatedTime;
                if (time <= armed)
                    before = Reading(snapshot, "capture");
                else if (captured == 0 && Reading(snapshot, "capture") > before)
                    captured = time;
            }
            while (time < (reset + 90_000) * Millisecond);

            Assert.Equal(before + 1, Reading(snapshot, "capture"));
            Assert.InRange((captured - released) / 1e9, 18, 19.5);
            Assert.InRange(Reading(snapshot, "ch1-highest"), low, high);
            Assert.InRange(Reading(snapshot, "ch2-lowest"), 0, 0.5);
            Assert.InRange(Reading(snapshot, "ch2-highest"), 4, 5);
        }
    }

    private static void TakeCapacitorOff(JsonObject workbench) => workbench["parts"]!.AsArray().Remove(Part(workbench, Capacitor));

    private static JsonNode Part(JsonObject workbench, int id) => workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == id)!;

    private static double Reading(Snapshot snapshot, string field)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet(OscilloscopePart, out var oscilloscope));
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == OscilloscopeId);
        return snapshot.Readings[part.ReadingOffset + oscilloscope.Data.Reading!.Offset(field)];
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
}
