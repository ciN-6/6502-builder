using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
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
/// Hints in the Instruction panel, on request, for a tech with a validation, succeeded or not: first what the judge saw, while
/// the tech has a success condition on it unmet, then each written pointer, more precise than the last, in the player's
/// language.
/// </summary>
public sealed class HintTests : IDisposable
{
    private const string Validated = "core.validated", Tutorial = "core.tutorial", Count = "test.count";
    private static readonly Gap Opcode = new("test.gap.opcode", 0xEA, 0x00);

    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = Localizer();
    private readonly Channels _channels = new();
    private readonly InstructionPanelViewModel _panel;

    public HintTests()
    {
        _localizer.AddTable("en", """
            {
              "core.ui.hint.seen": "**What the judge of {validation} saw:** {seen}",
              "core.ui.hint.not-watching": "The judge of {validation} watches only the {part}, which is not on the running main build.",
              "core.ui.hint.no-trial": "The judge of {validation} watches the {part} and has seen no trial start.",
              "core.ui.hint.under-way": "The judge of {validation} has seen no wrong answer: a trial is under way.",
              "test.validation.count": "Count",
              "test.part.meter": "meter",
              "test.gap.opcode": "Expected `${expected, hex, 2}`, saw `${received, hex, 2}`.",
              "core.validated.hint.1": "Seat the [W65C02S](part:core.w65c02s).",
              "core.validated.hint.2": "It costs {core.w65c02s.price}.",
              "core.validated.hint.3": "Hold [RESB](pin:core.w65c02s/40) low."
            }
            """);
        _localizer.AddTable("fr", """
            {
              "core.ui.hint.seen": "**Ce que le juge de {validation} a vu :** {seen}",
              "test.gap.opcode": "Attendu `${expected, hex, 2}`, vu `${received, hex, 2}`.",
              "core.validated.hint.1": "Placez le [W65C02S](part:core.w65c02s)."
            }
            """);
        _folder.Write($"core/lang/en/techs/{Validated}.md", "Make it count.");
        _folder.Write($"core/lang/en/techs/{Tutorial}.md", "Place it.");

        var parts = Parts();
        var techs = new TechTree(
            [
                new TechData(Tutorial, "core.tech.tutorial", []),
                new TechData(Validated, "core.tech.validated", [], successConditions: [new SuccessCondition(Count, "work-units-per-second", 0)],
                    hints: ["core.validated.hint.1", "core.validated.hint.2", "core.validated.hint.3"]),
            ],
            parts, [new CountValidation()]);
        var core = new ModManifest("core", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder.Path, "core"));
        var mods = new LoadedMods([core], [], [], parts, techs, new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), Values());

        _panel = new InstructionPanelViewModel(TechExplanations.Load(mods, _localizer), techs: techs, channels: _channels);
        _panel.OnTechUnlocked(Validated);
        _panel.Choose(Validated);
    }

    public void Dispose()
    {
        _panel.Dispose();
        _folder.Dispose();
    }

    private IReadOnlyList<string> Shown() =>
        _panel.Hints is { } hints ? [.. hints.Blocks.Select(block => Text(Assert.IsType<Paragraph>(block).Inlines))] : [];

    /// <summary>Asks for a hint, and the game answers with what the judge saw.</summary>
    private void Ask(Gap? gap = null, bool watching = true, bool trialOpen = false)
    {
        Assert.True(_panel.AskHintCommand.CanExecute(null));
        _panel.AskHintCommand.Execute(null);
        var asked = Assert.IsType<AskHint>(_channels.Sent[^1]);
        Assert.Equal(Validated, asked.TechId);
        _panel.OnHintGiven(new HintGiven(asked.Id, Validated, [new WhatTheJudgeSaw(Count, "test.part.meter", watching, trialOpen, gap)]));
    }

    /// <summary>A career whose <see cref="Validated"/> tech has met the success conditions on these records.</summary>
    private static CareerSummary Summary(params RecordId[] records) => new(
        1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
        ImmutableSortedSet.Create(StringComparer.Ordinal, Tutorial, Validated),
        records.Length == 0
            ? null
            : ImmutableSortedDictionary<string, TechRecords>.Empty.Add(Validated, new TechRecords(
                ImmutableSortedDictionary.CreateRange(RecordId.Comparer, records.Select(record => KeyValuePair.Create(record, 5.0))),
                ImmutableSortedSet.CreateRange(SuccessConditionId.Comparer, records.Select(record => new SuccessConditionId(record.Validation, record.Metric))))));

    [Fact]
    public void Hints_come_in_order_what_the_judge_saw_then_each_pointer_and_stay_shown()
    {
        Assert.True(_panel.HasHints);
        Assert.Null(_panel.Hints);

        Ask(Opcode);
        Assert.Equal(["What the judge of Count saw: Expected `$EA`, saw `$00`."], Shown());

        Ask(Opcode);
        Assert.Equal(["What the judge of Count saw: Expected `$EA`, saw `$00`.", "Seat the W65C02S."], Shown());

        Ask(Opcode);
        Ask(Opcode);
        Assert.Equal(
            ["What the judge of Count saw: Expected `$EA`, saw `$00`.", "Seat the W65C02S.", "It costs $8.00.", "Hold RESB low."],
            Shown());
        Assert.Equal((3, 3), (_panel.PointersShown, _panel.PointerCount));

        // Past the last pointer, asking again only says again what the judge saw.
        Ask(new Gap("test.gap.opcode", 0xEA, 0xFF));
        Assert.Equal(
            ["What the judge of Count saw: Expected `$EA`, saw `$FF`.", "Seat the W65C02S.", "It costs $8.00.", "Hold RESB low."],
            Shown());
    }

    [Fact]
    public void A_pointer_s_references_point_at_the_part_or_the_pin()
    {
        Ask(Opcode);
        Ask(Opcode);
        Ask(Opcode);
        Ask(Opcode);

        var references = _panel.Hints!.Blocks.OfType<Paragraph>().SelectMany(paragraph => paragraph.Inlines.OfType<Reference>());
        Assert.Equal([new ReferenceTarget("core.w65c02s"), new ReferenceTarget("core.w65c02s", 40)], references.Select(reference => reference.Target));
    }

    [Fact]
    public void With_no_gap_kept_the_judge_says_what_it_could_see()
    {
        Ask(watching: false);
        Assert.Equal(["The judge of Count watches only the meter, which is not on the running main build."], Shown());

        Ask(watching: true);
        Assert.Equal("The judge of Count watches the meter and has seen no trial start.", Shown()[0]);

        Ask(watching: true, trialOpen: true);
        Assert.Equal("The judge of Count has seen no wrong answer: a trial is under way.", Shown()[0]);
    }

    [Fact]
    public void The_hints_follow_the_language_falling_back_to_English()
    {
        Ask(Opcode);
        Ask(Opcode);
        Ask(Opcode);
        var notified = 0;
        _panel.PropertyChanged += (_, e) => notified += e.PropertyName == nameof(InstructionPanelViewModel.Hints) ? 1 : 0;

        _localizer.Language = "fr";

        Assert.Equal(1, notified);
        Assert.Equal(["Ce que le juge de Count a vu : Attendu `$EA`, vu `$00`.", "Placez le W65C02S.", "It costs 8,00 $."], Shown());
    }

    [Fact]
    public void Hints_shown_stay_with_their_tech_when_another_is_shown()
    {
        Ask(Opcode);
        Ask(Opcode);

        _panel.OnTechUnlocked(Tutorial);
        _panel.Choose(Tutorial);
        Assert.False(_panel.HasHints);
        Assert.Null(_panel.Hints);
        Assert.False(_panel.AskHintCommand.CanExecute(null));

        _panel.Choose(Validated);
        Assert.Equal(2, Shown().Count);
    }

    [Fact]
    public void A_succeeded_tech_keeps_the_pointers_already_shown_and_no_longer_says_what_the_judge_saw()
    {
        Ask(Opcode);
        Ask(Opcode);
        Assert.Equal(["What the judge of Count saw: Expected `$EA`, saw `$00`.", "Seat the W65C02S."], Shown());

        _panel.Update(Summary(new RecordId(Count, "work-units-per-second")));

        // The judge no longer looks at the build: what it saw is gone, the pointer stays.
        Assert.True(_panel.HasHints);
        Assert.True(_panel.CanAskHint);
        Assert.Equal(["Seat the W65C02S."], Shown());

        // The game answers a hint for a succeeded tech with no judge: the next pointer shows, nothing more of the judge.
        _panel.AskHintCommand.Execute(null);
        var asked = Assert.IsType<AskHint>(_channels.Sent[^1]);
        _panel.OnHintGiven(new HintGiven(asked.Id, Validated, []));
        Assert.Equal(["Seat the W65C02S.", "It costs $8.00."], Shown());
    }

    [Fact]
    public void A_succeeded_tech_offers_hints_before_any_was_asked()
    {
        _panel.Update(Summary(new RecordId(Count, "work-units-per-second")));

        Assert.True(_panel.HasHints);
        Assert.True(_panel.AskHintCommand.CanExecute(null));
    }

    [Fact]
    public void A_hint_s_text_that_cannot_be_read_shows_as_it_is_written()
    {
        _localizer.AddTable("en", """{ "core.validated.hint.1": "See [the datasheet](https://wdc65xx.com)." }""");
        Ask(Opcode);
        Ask(Opcode);

        Assert.Equal("See [the datasheet](https://wdc65xx.com).", Shown()[1]);
    }

    private sealed class CountValidation : IValidation
    {
        public string Id => Count;

        public string NameKey => "test.validation.count";

        public string InterfacePart => "core.w65c02s";

        public int TrialLength => 1;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => throw new NotSupportedException();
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
