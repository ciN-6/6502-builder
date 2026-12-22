using System.Collections.Immutable;
using System.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The pins of the figures of the explanation shown: the Instruction panel decides their state from the main build's Topology
/// and the expected connections of the tech, again only when the Topology changes, the tech shown changes or the explanation
/// is read again.
/// </summary>
public sealed class InstructionPinStatesTests : IDisposable
{
    private const string Declared = "core.declared", Silent = "core.silent";
    private const int Vdd = 8, Resb = 40;
    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly InstructionPanelViewModel _panel;
    private readonly List<string?> _notified = [];

    public InstructionPinStatesTests()
    {
        const string Pinout = "```pinout core.w65c02s highlight=8,40\n```";
        _folder.Write($"core/lang/en/techs/{Declared}.md", $"Wire it.\n\n{Pinout}");
        _folder.Write($"core/lang/fr/techs/{Declared}.md", $"Branchez.\n\n{Pinout}");
        _folder.Write($"core/lang/en/techs/{Silent}.md", $"Wire it.\n\n{Pinout}");

        var parts = Parts();
        parts.Register(PowerModule.Data);
        var expected = new ExpectedConnections(
            PinRef.Parse("core.power-module/1"), PinRef.Parse("core.power-module/2"),
            [new ExpectedPin(PinRef.Parse("core.w65c02s/8"), [new ExpectedLink([ConnectionTarget.Plus])])]);
        var techs = new TechTree(
            [new TechData(Declared, "core.tech.declared", [], expectedConnections: expected), new TechData(Silent, "core.tech.silent", [])], parts);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), Values());

        _panel = new InstructionPanelViewModel(TechExplanations.Load(mods, _localizer), techs: techs);
        ((INotifyPropertyChanged)_panel).PropertyChanged += (_, e) => _notified.Add(e.PropertyName);
        _panel.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(), ImmutableSortedSet.CreateRange(StringComparer.Ordinal, [Declared, Silent])));
    }

    public void Dispose()
    {
        _panel.Dispose();
        _folder.Dispose();
    }

    /// <summary>A CPU and a power module, the CPU's pins <paramref name="cpuNets"/> on the Nets given, the module's two pins on <paramref name="powerNets"/>.</summary>
    private static Topology Build(long version, (int Pin, int Net)[] cpuNets, (int Pin, int Net)[] powerNets, bool cpuPlaced = true)
    {
        var parts = ImmutableArray.CreateBuilder<TopologyPart>();
        if (cpuPlaced)
            parts.Add(Part(1, W65C02S.Data, cpuNets));
        parts.Add(Part(2, PowerModule.Data, powerNets));
        return new Topology(version, parts.ToImmutable(), [], 4);
    }

    private static TopologyPart Part(int id, PartData data, (int Pin, int Net)[] nets)
    {
        var netOfPin = Enumerable.Repeat(-1, data.Pins.Count).ToArray();
        foreach (var (pin, net) in nets)
            netOfPin[pin - 1] = net;
        return new TopologyPart(new PlacedPart(id, data.Id, null, default, []), data, [.. netOfPin], [], 0, 0);
    }

    private static Topology Unplugged(long version) => Build(version, [], []);

    private IFigure TheFigure() => Assert.IsType<Figure>(_panel.Document!.Blocks.Last()).Drawing;

    private PinState? State(int pin) =>
        _panel.PinStates.TryGetValue(TheFigure(), out var states) && states.TryGetValue(pin, out var state) ? state : null;

    [Fact]
    public void A_pin_goes_yellow_green_red_then_yellow_again_as_the_build_changes()
    {
        _panel.Choose(Declared);
        _panel.OnTopology(Unplugged(1));
        Assert.Equal(PinState.Pending, State(Vdd));

        _panel.OnTopology(Build(2, [(Vdd, 0)], [(1, 0)]));
        Assert.Equal(PinState.Right, State(Vdd));

        _panel.OnTopology(Build(3, [(Vdd, 0)], [(1, 1), (2, 0)]));
        Assert.Equal(PinState.Wrong, State(Vdd));

        _panel.OnTopology(Unplugged(4));
        Assert.Equal(PinState.Pending, State(Vdd));
    }

    [Fact]
    public void A_pin_the_tech_declares_nothing_for_stays_yellow_and_a_part_not_placed_leaves_all_yellow()
    {
        _panel.Choose(Declared);
        _panel.OnTopology(Build(1, [(Vdd, 0), (Resb, 3)], [(1, 0)]));
        Assert.Equal(PinState.Right, State(Vdd));
        Assert.Equal(PinState.Pending, State(Resb));

        _panel.OnTopology(Build(2, [], [(1, 0)], cpuPlaced: false));
        Assert.Equal(PinState.Pending, State(Vdd));
    }

    [Fact]
    public void A_tech_that_declares_nothing_changes_no_state()
    {
        _panel.Choose(Silent);
        _panel.OnTopology(Build(1, [(Vdd, 0)], [(1, 0)]));

        Assert.All(_panel.PinStates.Values, states => Assert.All(states.Values, state => Assert.Equal(PinState.Pending, state)));
    }

    [Fact]
    public void The_states_are_decided_again_when_the_tech_shown_changes_and_when_the_explanation_is_read_again()
    {
        _panel.Choose(Silent);
        _panel.OnTopology(Build(1, [(Vdd, 0)], [(1, 0)]));
        Assert.NotEqual(PinState.Right, State(Vdd));

        _panel.Choose(Declared);
        Assert.Equal(PinState.Right, State(Vdd));

        _localizer.Language = "fr";
        Assert.Equal(PinState.Right, State(Vdd));
    }

    [Fact]
    public void A_change_of_state_is_notified_and_the_same_states_are_not_notified_again()
    {
        _panel.Choose(Declared);
        _panel.OnTopology(Build(1, [(Vdd, 0)], [(1, 0)]));
        _notified.Clear();

        _panel.OnTopology(Build(1, [(Vdd, 0)], [(1, 0)]));
        _panel.OnTopology(Build(2, [(Vdd, 1), (Resb, 2)], [(1, 1)]));
        Assert.DoesNotContain(nameof(InstructionPanelViewModel.PinStates), _notified);

        _panel.OnTopology(Build(3, [(Vdd, 1)], [(1, 2)]));
        Assert.Contains(nameof(InstructionPanelViewModel.PinStates), _notified);
    }
}
