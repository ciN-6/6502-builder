using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The Editor's Assembly tab over a real logic loop: a line coloured from the 65C02's typed segments, the errors of an
/// assembly with their translated message, the "not up to date" flag, and the career's source followed.
/// </summary>
public sealed class AssemblyTabTests
{
    private const int Processor = 3;

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels;
    private readonly EditorViewModel _editor;
    private readonly Career _career;

    public AssemblyTabTests()
    {
        _localizer.AddTable("en", """
            {
              "core.ui.editor.error-at": "Line {line}, column {column}: {message}",
              "core.asm.error.instruction-in-column-one": "{mnemonic} is in column 1, where it reads as a label: indent the instruction."
            }
            """);
        var registry = new PartRegistry();
        registry.Register(Breadboard.Data);
        registry.Register(W65C02S.Data, () => new W65C02S());
        _career = new Career(new Money(10_000));
        _career.Inventory.Add(W65C02S.Data.Id);
        _channels = new LoopChannels(registry, _career);
        var channels = ViewChannels.Of(_channels);
        _editor = new EditorViewModel(channels, new AssemblyViewModel(channels, _localizer, registry));
        channels.Send(id => new PlacePart(id, Processor, W65C02S.Data.Id, null, new WorkbenchPoint(0, 0)));
        Next();
    }

    private AssemblyViewModel Assembly => _editor.Assembly!;

    private Snapshot Next()
    {
        _channels.RequestSnapshot();
        Assert.True(_channels.TryTakeSnapshot(out var snapshot));
        _editor.OnSnapshot(snapshot);
        while (_channels.TryTakeEvent(out var gameEvent))
        {
            Assert.IsNotType<Rejected>(gameEvent);
            Assembly.OnEvent(gameEvent);
        }
        return snapshot;
    }

    [Fact]
    public void A_line_is_coloured_from_the_assembler_s_segments_as_it_is_typed()
    {
        Assembly.Source = "loop:  lda #$ff ; go";

        Assert.Equal(
            [(1, 5, SegmentKind.Label), (8, 3, SegmentKind.Mnemonic), (12, 1, SegmentKind.Operand), (13, 3, SegmentKind.Number), (17, 4, SegmentKind.Comment)],
            Assembly.Segments.Select(segment => (segment.Column, segment.Length, segment.Kind)));
        Assert.All(Assembly.Segments, segment => Assert.Equal(1, segment.Line));
    }

    [Fact]
    public void Each_change_of_the_source_is_sent_and_the_career_keeps_it()
    {
        Assembly.Source = "  lda";
        Assembly.Source = "  lda #1";
        Next();

        Assert.Equal(["SetEditorSource", "SetEditorSource"], _channels.Sent.Skip(1).Select(command => command.GetType().Name));
        Assert.Equal("  lda #1", _career.EditorSource);
    }

    [Fact]
    public void Assembling_a_source_with_an_error_shows_it_with_its_place_its_underline_and_its_translated_message()
    {
        Assembly.Source = "  .org $8000\nlda #$ff\n";
        Assembly.AssembleCommand.Execute(null);
        Next();

        var error = Assert.Single(Assembly.Errors);
        Assert.Equal((2, 1, 3), (error.Line, error.Column, error.Length));
        Assert.Equal("lda is in column 1, where it reads as a label: indent the instruction.", error.MessageText);
        Assert.Equal("Line 2, column 1: lda is in column 1, where it reads as a label: indent the instruction.", error.Text);
        Assert.False(Assembly.IsAssembled);

        Assembly.Source = "  .org $8000\n  lda #$ff\n";
        Assert.Empty(Assembly.Errors);
    }

    [Fact]
    public void The_image_is_not_up_to_date_while_the_source_changed_since_it_was_assembled()
    {
        Assert.False(Assembly.IsOutOfDate);

        Assembly.Source = "  .org $8000\n  lda #$ff\n";
        Next();
        Assert.True(Assembly.IsOutOfDate);

        Assembly.AssembleCommand.Execute(null);
        Next();
        Assert.False(Assembly.IsOutOfDate);
        Assert.True(Assembly.IsAssembled);
        Assert.Empty(Assembly.Errors);
        Assert.Equal([0xA9, 0xFF, 0x00], _editor.Image[..3].ToArray());

        _editor.Type('E');
        _editor.Type('A');
        Next();
        Assert.True(Assembly.IsOutOfDate);
    }

    [Fact]
    public void The_tab_follows_the_career_s_source_once_its_own_changes_are_applied()
    {
        Assembly.Source = "  nop";
        Next();
        Assert.Equal("  nop", Assembly.Source);

        _channels.Send(new SetEditorSource(100, "  lda #2"));
        Next();
        Assert.Equal("  lda #2", Assembly.Source);
        Assert.Single(_channels.Sent.Skip(1), command => command.Id < 100);
    }
}
