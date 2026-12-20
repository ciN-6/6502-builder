using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// How far the player is with the tech the Instruction panel shows: the current trial of each of its validations, and
/// its parts to place counted on the main build.
/// </summary>
public sealed class InstructionProgressTests : IDisposable
{
    private const string Wiring = "core.wiring", Running = "core.running", Reading = "core.reading";
    private const string Blink = "test.blink", Nop = "test.nop", Elsewhere = "test.elsewhere";
    private const string Led = "core.led", Resistor = "core.resistor-1k";
    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly InstructionPanelViewModel _panel;

    public InstructionProgressTests()
    {
        var parts = new PartRegistry();
        parts.Register(Data(Led, "core.part.led"));
        parts.Register(Data(Resistor, "core.part.resistor-1k"));
        var techs = new TechTree(
            [
                new TechData(Wiring, "core.tech.wiring", [], partsToPlace: [new(Resistor, 1), new(Led, 2)]),
                new TechData(Running, "core.tech.running", [], validations: [Blink, Nop, "test.no-mod-gives"]),
                new TechData(Reading, "core.tech.reading", []),
            ],
            parts, [new Counted(Elsewhere, 4), new Counted(Nop, 16), new Counted(Blink, 8)]);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new Dictionary<string, IFigureKind>(), new NamedValues());
        _localizer.AddTable("en", """
            { "test.blink": "Blink", "test.nop": "NOP", "core.part.led": "LED, red", "core.part.resistor-1k": "Resistor, 1 kΩ" }
            """);
        _localizer.AddTable("fr", """{ "test.blink": "Clignotement", "core.part.led": "LED rouge" }""");
        _panel = new InstructionPanelViewModel(TechExplanations.Load(mods, _localizer), techs: techs);
        foreach (var tech in (string[])[Wiring, Running, Reading])
            _panel.OnTechUnlocked(tech);
    }

    public void Dispose()
    {
        _panel.Dispose();
        _folder.Dispose();
    }

    private static PartData Data(string id, string nameKey) =>
        new(id, nameKey, [new(1, "A", PinKind.Passive), new(2, "B", PinKind.Passive)], new TwoLeadPackage(), new Money(1));

    private static TopologyPart Placed(int id, string partId, PartStanding standing = PartStanding.Installed, int? socket = null) =>
        new(new PlacedPart(id, partId, null, default, [], socket), Data(partId, "k"), [-1, -1], [], 0, 0, standing);

    private (string, int, int)[] Trials() => [.. _panel.Trials.Select(trial => (trial.Name, trial.Progress, trial.Length))];

    private (string, int, int, bool)[] Parts() =>
        [.. _panel.PartsToPlace.Select(part => (part.Name, part.Placed, part.Expected, part.IsComplete))];

    [Fact]
    public void Choosing_a_tech_shows_its_validations_and_its_parts_and_no_other_s()
    {
        _panel.OnTrials([new(Elsewhere, 3, 4, 0), new(Nop, 12, 16, 0), new(Blink, 5, 8, 0)]);
        _panel.OnPartsPlaced([Placed(1, Resistor)]);

        _panel.Choose(Wiring);
        Assert.Empty(Trials());
        Assert.Equal([("Resistor, 1 kΩ", 1, 1, true), ("LED, red", 0, 2, false)], Parts());
        Assert.True(_panel.HasProgress);

        // In the order the tech lists them; a validation no mod gives has no trial to show.
        _panel.Choose(Running);
        Assert.Equal([("Blink", 5, 8), ("NOP", 12, 16)], Trials());
        Assert.Empty(Parts());
        Assert.True(_panel.HasProgress);

        _panel.Choose(Reading);
        Assert.Empty(Trials());
        Assert.Empty(Parts());
        Assert.False(_panel.HasProgress);
    }

    [Fact]
    public void A_trial_grows_and_empties_and_looks_the_same_whatever_the_reason_none_is_open()
    {
        _panel.Choose(Running);
        var blink = _panel.Trials[0];
        Assert.Equal((0, 8), (blink.Progress, blink.Length));

        _panel.OnTrials([new(Nop, 0, 16, 0), new(Blink, 5, 8, 100)]);
        Assert.Equal((5, 8), (blink.Progress, blink.Length));

        // Broken, the judge still watching.
        _panel.OnTrials([new(Nop, 0, 16, 0), new(Blink, 0, 8, 0)]);
        Assert.Equal((0, 8), (blink.Progress, blink.Length));

        // No judge: switched off, or no interface part.
        _panel.OnTrials([new(Nop, 0, 0, 0), new(Blink, 0, 0, 0)]);
        Assert.Equal((0, 8), (blink.Progress, blink.Length));
        Assert.Same(blink, _panel.Trials[0]);
    }

    [Fact]
    public void The_count_rises_when_a_part_is_placed_and_falls_when_it_is_removed()
    {
        _panel.Choose(Wiring);
        var leds = _panel.PartsToPlace[1];

        _panel.OnPartsPlaced([Placed(1, Led)]);
        Assert.Equal((1, false), (leds.Placed, leds.IsComplete));
        // In a socket or in the circuit, it is on the main build.
        _panel.OnPartsPlaced([Placed(1, Led), Placed(2, Led, socket: 9)]);
        Assert.Equal((2, true), (leds.Placed, leds.IsComplete));
        // More than expected is still complete.
        _panel.OnPartsPlaced([Placed(1, Led), Placed(2, Led), Placed(3, Led)]);
        Assert.Equal((3, true), (leds.Placed, leds.IsComplete));

        _panel.OnPartsPlaced([Placed(1, Led)]);
        Assert.Equal((1, false), (leds.Placed, leds.IsComplete));
    }

    [Fact]
    public void Ghost_parts_and_pending_parts_do_not_count()
    {
        _panel.Choose(Wiring);

        _panel.OnPartsPlaced([Placed(1, Led), Placed(2, Led, PartStanding.Ghost), Placed(3, Led, PartStanding.Pending)]);

        Assert.Equal(1, _panel.PartsToPlace[1].Placed);
    }

    [Fact]
    public void The_names_follow_the_language_and_the_counts_stay()
    {
        _panel.OnTrials([new(Blink, 5, 8, 0)]);
        _panel.OnPartsPlaced([Placed(1, Led)]);

        _panel.Choose(Wiring);
        _localizer.Language = "fr";
        Assert.Equal(("LED rouge", 1, 2, false), Parts()[1]);

        _panel.Choose(Running);
        Assert.Equal(("Clignotement", 5, 8), Trials()[0]);
    }

    private sealed class Counted(string id, int length) : IValidation
    {
        public string Id => id;

        public string InterfacePart => Led;

        public int TrialLength => length;

        public IReadOnlyList<Metric> Metrics => [];

        public IJudge CreateJudge() => throw new NotSupportedException("No judge runs here.");
    }
}
