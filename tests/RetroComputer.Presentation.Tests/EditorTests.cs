using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Editor panel in hex: typing, filling, going to an address, its own undo, only the rows on screen.</summary>
public sealed class EditorTests
{
    private readonly LoopChannels _channels;
    private readonly EditorViewModel _editor;

    public EditorTests() : this(new Career())
    {
    }

    private EditorTests(Career career)
    {
        _channels = new LoopChannels(TestParts.Registry(), career);
        _editor = new EditorViewModel(new ViewChannels(_channels));
    }

    private Snapshot Next()
    {
        _channels.RequestSnapshot();
        Assert.True(_channels.TryTakeSnapshot(out var snapshot));
        _editor.OnSnapshot(snapshot);
        return snapshot;
    }

    private void Type(string text)
    {
        foreach (var character in text)
            _editor.Type(character);
    }

    private IEnumerable<string> Sent() => _channels.Sent.Select(command => command switch
    {
        WriteEditorBytes write when write.Bytes.Length <= 4 => $"write {write.Offset:X4} {Convert.ToHexString(write.Bytes.AsSpan())}",
        WriteEditorBytes write => $"write {write.Offset:X4} {write.Bytes.Length} bytes",
        FillEditorImage fill => $"fill {fill.Value:X2}",
        _ => command.GetType().Name,
    });

    [Fact]
    public void Typing_two_hex_digits_writes_the_byte_under_the_cursor_and_moves_to_the_next()
    {
        Next();
        _editor.GoToText = "$7FFC";
        _editor.GoToCommand.Execute(null);

        _editor.Type('0');
        Assert.Equal('0', _editor.PendingDigit);
        Assert.Empty(_channels.Sent);
        Assert.Equal("0_", _editor.VisibleRows.Single(row => row.ChipAddress == "7FF8").Cells[4]);

        Assert.False(_editor.Type(' '));
        Assert.Equal('0', _editor.PendingDigit);
        Type("0 8x0");

        Assert.Equal(["write 7FFC 00", "write 7FFD 80"], Sent());
        Assert.Equal(0x7FFE, _editor.Cursor);
        Assert.Null(_editor.PendingDigit);
        var row = _editor.VisibleRows.Single(row => row.ChipAddress == "7FF8");
        Assert.Equal("FFF8", row.CpuAddress);
        Assert.Equal("FF FF FF FF 00 80 FF FF", row.Hex);
        Assert.Equal(6, row.CursorColumn);

        var snapshot = Next();
        Assert.Equal([0x00, 0x80], snapshot.Career.Editor[0x7FFC..0x7FFE]);
    }

    [Fact]
    public void Lower_case_digits_are_written_too_and_the_cursor_stops_at_the_last_byte()
    {
        _editor.MoveCursorTo(0x7FFF);
        Type("ea");

        Assert.Equal(["write 7FFF EA"], Sent());
        Assert.Equal(0x7FFF, _editor.Cursor);
        Assert.Equal(0xEA, _editor.Image[0x7FFF]);
    }

    [Fact]
    public void Moving_the_cursor_drops_a_digit_typed_alone()
    {
        _editor.Type('A');
        _editor.MoveCursor(1);

        Assert.Null(_editor.PendingDigit);
        Assert.Equal(1, _editor.Cursor);
        _editor.MoveCursor(-EditorImage.Size);
        Assert.Equal(0, _editor.Cursor);
        _editor.MoveCursor(EditorImage.Size * 2);
        Assert.Equal(0x7FFF, _editor.Cursor);
        Assert.Empty(_channels.Sent);
    }

    [Fact]
    public void Filling_writes_the_byte_everywhere_with_one_command()
    {
        Next();
        _editor.FillText = "$EA";
        _editor.FillCommand.Execute(null);

        Assert.Equal(["fill EA"], Sent());
        Assert.All(_editor.VisibleRows, row => Assert.All(row.Cells, cell => Assert.Equal("EA", cell)));
        var snapshot = Next();
        Assert.All(snapshot.Career.Editor, value => Assert.Equal(0xEA, value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("G1")]
    [InlineData("100")]
    public void A_fill_byte_that_is_not_one_byte_in_hex_cannot_be_filled(string text)
    {
        _editor.FillText = text;

        Assert.False(_editor.FillCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("$7FFC", 0x7FFC)]
    [InlineData("7ffc", 0x7FFC)]
    [InlineData("0x7FFC", 0x7FFC)]
    [InlineData("$FFFC", 0x7FFC)]
    [InlineData("$8000", 0x0000)]
    [InlineData("$0010", 0x0010)]
    [InlineData("$4321", 0x4321)]
    public void Going_to_a_chip_address_or_the_CPU_address_that_reaches_it_moves_the_cursor_there_in_view(string text, int offset)
    {
        _editor.VisibleRowCount = 20;
        _editor.GoToText = text;
        _editor.GoToCommand.Execute(null);

        Assert.Equal(offset, _editor.Cursor);
        var row = offset / EditorViewModel.BytesPerRow;
        Assert.InRange(row, _editor.TopRow, _editor.TopRow + _editor.VisibleRowCount - 1);
        Assert.Contains(_editor.VisibleRows, visible => visible.Row == row && visible.CursorColumn == offset % EditorViewModel.BytesPerRow);
    }

    [Theory]
    [InlineData("")]
    [InlineData("$10000")]
    [InlineData("zz")]
    public void An_address_that_is_not_one_cannot_be_gone_to(string text)
    {
        _editor.GoToText = text;

        Assert.False(_editor.GoToCommand.CanExecute(null));
    }

    [Fact]
    public void Undo_takes_back_each_edit_writing_back_what_it_replaced_and_redo_makes_it_again()
    {
        Next();
        Assert.False(_editor.UndoCommand.CanExecute(null));
        _editor.FillCommand.Execute(null);
        _editor.MoveCursorTo(0x7FFC);
        Type("0080");
        Next();

        _editor.UndoCommand.Execute(null);
        Assert.Equal(0xEA, _editor.Image[0x7FFD]);
        Assert.Equal(0x7FFD, _editor.Cursor);
        _editor.UndoCommand.Execute(null);
        _editor.UndoCommand.Execute(null);
        Assert.False(_editor.UndoCommand.CanExecute(null));
        Assert.All(_editor.Image.ToArray(), value => Assert.Equal(0xFF, value));

        Assert.Equal(
            ["fill EA", "write 7FFC 00", "write 7FFD 80", "write 7FFD EA", "write 7FFC EA", $"write 0000 {EditorImage.Size} bytes"],
            Sent());
        Assert.All(Next().Career.Editor, value => Assert.Equal(0xFF, value));

        _editor.RedoCommand.Execute(null);
        _editor.RedoCommand.Execute(null);
        Assert.Equal(0x00, _editor.Image[0x7FFC]);
        Assert.Equal(0xEA, _editor.Image[0x7FFD]);
        Assert.Equal(["fill EA", "write 7FFC 00"], Sent().Skip(6));
        Assert.True(_editor.RedoCommand.CanExecute(null));

        // A new edit drops what was taken back.
        _editor.MoveCursorTo(0);
        Type("A9");
        Assert.False(_editor.RedoCommand.CanExecute(null));
        Assert.Equal([0xA9, 0xEA], Next().Career.Editor[..2]);
    }

    [Fact]
    public void Only_the_rows_on_screen_are_made_and_scrolling_stops_at_the_ends_of_the_image()
    {
        _editor.VisibleRowCount = 25;

        Assert.Equal(25, _editor.VisibleRows.Count);
        Assert.Equal(4096, EditorViewModel.RowCount);
        Assert.Equal(("0000", "8000"), (_editor.VisibleRows[0].ChipAddress, _editor.VisibleRows[0].CpuAddress));

        _editor.ScrollBy(10_000);
        Assert.Equal(EditorViewModel.RowCount - 25, _editor.TopRow);
        Assert.Equal(("7FF8", "FFF8"), (_editor.VisibleRows[^1].ChipAddress, _editor.VisibleRows[^1].CpuAddress));
        _editor.ScrollBy(-10_000);
        Assert.Equal(0, _editor.TopRow);
    }

    [Fact]
    public void The_image_of_a_career_shows_once_the_commands_sent_are_applied()
    {
        var career = new Career();
        career.Editor.Write(0, [0xA9, 0x42]);
        var test = new EditorTests(career);

        test.Next();

        Assert.Equal("A9 42 FF FF", test._editor.VisibleRows[0].Hex[..11]);
    }
}
