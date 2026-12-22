using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The Instruction panel's button that buys what the main build lacks of the tech's parts to place: offered only for a tech
/// with parts to place, active only while the main build and the inventory, at any grade, hold fewer than it asks, and
/// sending the tech to the logic thread, which decides.
/// </summary>
public sealed class BuyMissingPartsPanelTests : IDisposable
{
    private const string Wiring = "core.wiring", Reading = "core.reading", Led = "core.led", Resistor = "core.resistor-1k";
    private readonly TemporaryFolder _folder = new();
    private readonly Channels _channels = new();
    private readonly InstructionPanelViewModel _panel;

    public BuyMissingPartsPanelTests()
    {
        var parts = new PartRegistry();
        parts.Register(Data(Led, "core.part.led"));
        parts.Register(Data(Resistor, "core.part.resistor-1k"));
        var techs = new TechTree(
            [
                new TechData(Wiring, "core.tech.wiring", [], partsToPlace: [new(Resistor, 1), new(Led, 2)]),
                new TechData(Reading, "core.tech.reading", []),
            ],
            parts, []);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new Dictionary<string, IFigureKind>(), new NamedValues());
        _panel = new InstructionPanelViewModel(TechExplanations.Load(mods, Localizer()), techs: techs, channels: _channels);
        _panel.OnTechUnlocked(Wiring);
        _panel.OnTechUnlocked(Reading);
        _panel.Choose(Wiring);
    }

    public void Dispose()
    {
        _panel.Dispose();
        _folder.Dispose();
    }

    private static PartData Data(string id, string nameKey) =>
        new(id, nameKey, [new(1, "A", PinKind.Passive), new(2, "B", PinKind.Passive)], new TwoLeadPackage(), new Money(1));

    private static TopologyPart Placed(int id, string partId, PartStanding standing = PartStanding.Installed) =>
        new(new PlacedPart(id, partId, null, default, [], null), Data(partId, "k"), [-1, -1], [], 0, 0, standing);

    private static CareerSummary Summary(params (string Part, string Grade, int Count)[] copies) => new(
        1, default,
        ImmutableSortedDictionary.CreateRange(copies.Select(copy => KeyValuePair.Create(new PartAtGrade(copy.Part, copy.Grade), copy.Count))),
        ImmutableSortedSet.Create(StringComparer.Ordinal, Wiring, Reading));

    [Fact]
    public void The_button_is_offered_for_a_tech_with_parts_to_place_and_for_none_other()
    {
        Assert.True(_panel.HasPartsToPlace);

        _panel.Choose(Reading);

        Assert.False(_panel.HasPartsToPlace);
    }

    [Fact]
    public void It_is_active_while_the_build_and_the_inventory_hold_fewer_than_the_tech_asks()
    {
        _panel.Update(Summary());
        Assert.True(_panel.BuyMissingPartsCommand.CanExecute(null));

        // 1 resistor and 2 LEDs asked: one resistor placed, one LED placed, one LED in the inventory.
        _panel.OnPartsPlaced([Placed(1, Resistor), Placed(2, Led)]);
        Assert.True(_panel.BuyMissingPartsCommand.CanExecute(null));
        _panel.Update(Summary((Led, "red", 1)));
        Assert.False(_panel.BuyMissingPartsCommand.CanExecute(null));

        // A part removed from the build leaves a part missing again; a ghost part does not count.
        _panel.OnPartsPlaced([Placed(1, Resistor), Placed(2, Led, PartStanding.Ghost)]);
        Assert.True(_panel.BuyMissingPartsCommand.CanExecute(null));
        _panel.Update(Summary((Led, "red", 1), (Led, "green", 1)));
        Assert.False(_panel.BuyMissingPartsCommand.CanExecute(null));
    }

    [Fact]
    public void A_click_sends_the_tech_to_the_logic_thread()
    {
        _panel.Update(Summary());

        _panel.BuyMissingPartsCommand.Execute(null);

        Assert.Equal(Wiring, Assert.IsType<BuyMissingParts>(Assert.Single(_channels.Sent)).TechId);
    }

    private sealed class Channels : ILogicChannels
    {
        public List<Command> Sent { get; } = [];

        public void Send(Command command) => Sent.Add(command);

        public void RequestSnapshot()
        {
        }

        public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
        {
            snapshot = null;
            return false;
        }

        public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent)
        {
            gameEvent = null;
            return false;
        }
    }
}
