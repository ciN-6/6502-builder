using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>What the player sees of a part that burns out: the announcement, the smoke, the mark.</summary>
public sealed class BurnOutViewTests
{
    private const int Board = 1, Lamp = 2, Plain = 3;

    private readonly ManualTime _time = new();

    /// <summary>A part with an own drawing that replaces the mark and the smoke, and records what it was given.</summary>
    private sealed class Replacing : IPartDrawing
    {
        public List<double> Ages { get; } = [];

        public IReadOnlyList<int>? BurntSeenByDraw { get; private set; }

        public IReadOnlyList<double> OverloadsSeen { get; private set; } = [];

        public void Draw(IPainter painter) => BurntSeenByDraw = painter.BurntElements;

        public void DrawVisuals(IPainter painter) => OverloadsSeen = painter.Overloads;

        public bool DrawBurntMark(IPainter painter)
        {
            painter.Rectangle(new PaintRectangle(0, 0, 10, 10), new PaintColor(1, 2, 3));
            return true;
        }

        public bool DrawSmoke(IPainter painter, double age)
        {
            Ages.Add(age);
            return true;
        }
    }

    private static readonly Replacing Own = new();

    private static readonly PartData OwnLamp = new(
        "test.lamp", "test.part.lamp", [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)], new TwoLeadPackage(4), new Money(1),
        visualChannels: [new VisualChannelData("brightness")], drawing: Own,
        analogElements: [new OneWayElementData(1, 2, 2, 10) { MaxAmperes = 0.03 }]);

    private static readonly PartData PlainResistor = new(
        "test.plain", "test.part.plain", [new(1, "A", PinKind.Passive), new(2, "B", PinKind.Passive)], new TwoLeadPackage(4), new Money(1),
        analogElements: [new OneWayElementData(1, 2, 2, 10) { MaxAmperes = 0.03 }]);

    /// <summary>A loop with the board and two parts on it, switched on if asked, and what its first snapshot shows.</summary>
    private static (LogicLoop Loop, WorkbenchLayout Layout, Snapshot Snapshot) Build(bool powered, params int[] burnt)
    {
        var registry = TestParts.Registry();
        registry.Register(OwnLamp);
        registry.Register(PlainResistor);
        var career = TestParts.Career();
        career.Inventory.Add(OwnLamp.Id);
        career.Inventory.Add(PlainResistor.Id);
        var loop = new LogicLoop(registry, career);
        loop.Send(new PlacePart(1, Board, Breadboard.Data.Id, null, new WorkbenchPoint(0, 0)));
        loop.Send(new PlacePart(2, Lamp, OwnLamp.Id, null, new WorkbenchPoint(0, 1000), [new PlantedPin(1, Board, "f10"), new PlantedPin(2, Board, "f12")]));
        loop.Send(new PlacePart(3, Plain, PlainResistor.Id, null, new WorkbenchPoint(0, 2000), [new PlantedPin(1, Board, "f20"), new PlantedPin(2, Board, "f22")]));
        if (powered)
            loop.Send(new SetPower(4, On: true));
        loop.RunSlice();
        foreach (var part in burnt)
            loop.BurnOut(part);
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return (loop, WorkbenchLayout.Of(snapshot.Topology), snapshot);
    }

    private static PartBurntOut Burnt(int placedId = Lamp, string? element = null) =>
        new(1, placedId, "test.lamp", "test.part.lamp", 0, element);

    private CareerViewModel Career(Localizer? localizer = null)
    {
        localizer ??= new Localizer();
        localizer.AddTable("en", """
            {
              "core.ui.career.part-burnt-out": "Burnt out: {part}, too much current",
              "core.ui.career.part-burnt-out-element": "{element} burnt out: too much current",
              "core.ui.career.part-burnt-out-short-circuit": "Burnt out: {part}, short circuit",
              "core.ui.career.supply-burnt-out-short-circuit": "{supply} burnt out: short circuit",
              "test.supply.lamp": "Lamp supply",
              "test.part.lamp": "Lamp", "test.part.plain": "Resistor", "test.element.backlight": "The lamp backlight"
            }
            """);
        localizer.AddTable("fr", """
            {
              "core.ui.career.part-burnt-out": "Grillé : {part}, trop de courant",
              "core.ui.career.part-burnt-out-element": "{element} grillé : trop de courant",
              "core.ui.career.part-burnt-out-short-circuit": "Grillé : {part}, court-circuit",
              "core.ui.career.supply-burnt-out-short-circuit": "{supply} grillée : court-circuit",
              "test.supply.lamp": "Alimentation de la lampe",
              "test.part.lamp": "Lampe", "test.part.plain": "Résistance", "test.element.backlight": "Le rétroéclairage de la lampe"
            }
            """);
        return new CareerViewModel(localizer, mainMenu: () => { }, time: _time);
    }

    [Fact]
    public void A_part_burnt_out_is_announced_by_its_name_and_the_cause_in_each_language_and_the_language_retranslates_it()
    {
        var localizer = new Localizer();
        var career = Career(localizer);

        career.OnEvent(Burnt());
        Assert.Equal("Burnt out: Lamp, too much current", career.Announcement.Text?.Text);

        localizer.Language = "fr";
        Assert.Equal("Grillé : Lampe, trop de courant", career.Announcement.Text?.Text);
    }

    [Fact]
    public void A_chip_burnt_by_a_short_circuit_is_announced_by_its_name_and_that_cause_and_the_language_retranslates_it()
    {
        var localizer = new Localizer();
        var career = Career(localizer);

        career.OnEvent(new PartBurntOut(1, Plain, "test.plain", "test.part.plain", RetroComputer.Game.Build.WholeBurnElement, null, Cause: BurnOutCause.ShortCircuit));
        Assert.Equal("Burnt out: Resistor, short circuit", career.Announcement.Text?.Text);

        localizer.Language = "fr";
        Assert.Equal("Grillé : Résistance, court-circuit", career.Announcement.Text?.Text);
    }

    [Fact]
    public void A_supply_burnt_by_a_short_circuit_is_announced_by_its_name_and_that_cause_never_the_repair()
    {
        var localizer = new Localizer();
        var career = Career(localizer);

        career.OnEvent(new PartBurntOut(
            1, Plain, "test.plain", "test.part.plain", RetroComputer.Game.Build.WholeBurnElement, "test.supply.lamp", Cause: BurnOutCause.SupplyShortCircuit));
        Assert.Equal("Lamp supply burnt out: short circuit", career.Announcement.Text?.Text);

        localizer.Language = "fr";
        Assert.Equal("Alimentation de la lampe grillée : court-circuit", career.Announcement.Text?.Text);
    }

    [Fact]
    public void An_element_with_a_name_is_named_too()
    {
        var localizer = new Localizer();
        var career = Career(localizer);

        career.OnEvent(Burnt(element: "test.element.backlight"));

        Assert.Equal("The lamp backlight burnt out: too much current", career.Announcement.Text?.Text);

        // The element's name is whole: it gives the text of the announcement, whatever the part's name.
        localizer.Language = "fr";
        Assert.Equal("Le rétroéclairage de la lampe grillé : trop de courant", career.Announcement.Text?.Text);
    }

    [Fact]
    public void Several_parts_burnt_at_the_same_moment_are_announced_one_after_the_other()
    {
        var career = Career();

        career.BeginEvents();
        career.OnEvent(Burnt(Lamp));
        career.OnEvent(new PartBurntOut(1, Plain, "test.plain", "test.part.plain", 0, null));
        Assert.Equal("Burnt out: Lamp, too much current", career.Announcement.Text?.Text);

        _time.Advance(TimeSpan.FromSeconds(6));
        Assert.Equal("Burnt out: Resistor, too much current", career.Announcement.Text?.Text);
        _time.Advance(TimeSpan.FromSeconds(6));
        Assert.Null(career.Announcement.Text);
    }

    [Fact]
    public void The_announcement_of_a_burnt_part_opens_nothing_when_clicked()
    {
        var career = Career();
        career.OnEvent(Burnt());

        career.OpenAnnouncedTechCommand.Execute(null);

        Assert.NotNull(career.Announcement.Text);
    }

    [Fact]
    public void The_workbench_passes_the_event_on_to_the_view_for_the_smoke()
    {
        var career = Career();
        var seen = new List<int>();
        career.Workbench.BurntOut += (_, burnt) => seen.Add(burnt.PlacedId);

        career.OnEvent(Burnt());

        Assert.Equal([Lamp], seen);
    }

    [Fact]
    public void A_burnt_part_keeps_a_mark_the_view_draws_by_default_and_an_intact_one_has_none()
    {
        var (_, layout, _) = Build(powered: false, Plain);
        var painter = new RecordingPainter();

        new BuildPainter(new ViewLog()).Draw(painter, layout);

        // The scorch stain is the only ellipse of a part drawn as its package: the lamp, intact, has none, and its own drawing is not asked.
        Assert.Contains(painter.Calls, call => call is EllipseCall { Fill.A: 0x55 });
        Assert.Single(painter.Calls.OfType<EllipseCall>(), call => call.Fill is { A: 0x55 });
    }

    [Fact]
    public void A_part_s_drawing_replaces_the_mark_and_sees_which_elements_burnt()
    {
        var (_, layout, _) = Build(powered: false, Lamp);
        var painter = new RecordingPainter();

        new BuildPainter(new ViewLog()).Draw(painter, layout);

        Assert.Contains(painter.Calls, call => call is RectangleCall { Fill: { R: 1, G: 2, B: 3 } });
        Assert.DoesNotContain(painter.Calls, call => call is EllipseCall { Fill.A: 0x55 });
        Assert.Equal([0], Own.BurntSeenByDraw);
    }

    [Fact]
    public void A_build_that_comes_back_with_a_burnt_part_shows_the_mark_and_no_smoke()
    {
        var (_, layout, snapshot) = Build(powered: true, Plain);
        var visuals = new VisualsPainter(new ViewLog());
        var painter = new RecordingPainter();

        visuals.Take(snapshot, layout);
        visuals.Draw(painter, seconds: 0.1);
        new BuildPainter(new ViewLog()).Draw(painter, layout);

        Assert.False(visuals.IsAnimated);
        Assert.Single(painter.Calls.OfType<EllipseCall>(), call => call.Fill is { A: 0x55 });
        Assert.DoesNotContain(painter.Calls, call => call is EllipseCall { Fill.R: 0x6E });
    }

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    public void The_smoke_lasts_the_same_time_at_30_and_at_144_frames_a_second(int framesPerSecond)
    {
        var (_, layout, snapshot) = Build(powered: true, Plain);
        var visuals = new VisualsPainter(new ViewLog());
        visuals.Take(snapshot, layout);
        visuals.OnBurntOut(Plain);

        double? last = null;
        var frame = 0;
        for (var seconds = 10.0; seconds < 20; seconds = 10.0 + ++frame / (double)framesPerSecond)
        {
            var painter = new RecordingPainter();
            visuals.Draw(painter, seconds);
            if (painter.Calls.OfType<EllipseCall>().Any(call => call.Fill is { R: 0x6E }))
                last = seconds - 10;
        }

        Assert.NotNull(last);
        Assert.InRange(last.Value, BurnOutEffects.SmokeSeconds - 0.3, BurnOutEffects.SmokeSeconds);
        Assert.False(visuals.IsAnimated);
    }

    [Fact]
    public void A_part_s_drawing_can_replace_the_smoke_and_is_told_its_age_in_seconds_of_the_view_clock()
    {
        Own.Ages.Clear();
        var (_, layout, snapshot) = Build(powered: true, Lamp);
        var visuals = new VisualsPainter(new ViewLog());
        visuals.Take(snapshot, layout);
        visuals.OnBurntOut(Lamp);
        var painter = new RecordingPainter();

        visuals.Draw(painter, 5);
        visuals.Draw(painter, 5.5);

        Assert.Equal([0, 0.5], Own.Ages);
        Assert.DoesNotContain(painter.Calls, call => call is EllipseCall { Fill.R: 0x6E });
    }

    [Fact]
    public void An_overload_reaches_the_drawing_of_the_visuals_element_by_element()
    {
        var (_, layout, snapshot) = Build(powered: true);
        var visuals = new VisualsPainter(new ViewLog());

        visuals.Take(snapshot, layout);
        visuals.Draw(new RecordingPainter(), 1);

        Assert.Equal([0.0], Own.OverloadsSeen);
    }

    [Fact]
    public void Switching_off_ends_the_smoke()
    {
        var (_, layout, snapshot) = Build(powered: true, Plain);
        var visuals = new VisualsPainter(new ViewLog());
        visuals.Take(snapshot, layout);
        visuals.OnBurntOut(Plain);
        Assert.True(visuals.IsAnimated);

        var (_, offLayout, off) = Build(powered: false, Plain);
        visuals.Take(off, offLayout);

        Assert.False(visuals.IsAnimated);
    }
}
