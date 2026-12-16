using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// The Editor's assembly source in the career: set by command, assembled by the assembler of the processor placed into
/// the image, its errors told with their key, line and column, a flag while source and image no longer match, kept with a
/// chip the programmer writes, and saved with the career.
/// </summary>
public sealed class EditorSourceTests : IDisposable
{
    private const int Processor = 30, Programmer = 20, Chip = 21;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Assembling_with_no_processor_placed_is_refused_and_the_image_stays()
    {
        var driver = new LoopDriver();
        driver.Send(id => new SetEditorSource(id, "8000 A9 42"));

        var refused = driver.Send(id => new AssembleEditorSource(id));
        var snapshot = driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.NoAssembler), (rejected.CommandId, rejected.MessageKey));
        Assert.All(snapshot.Career.Editor, value => Assert.Equal(0xFF, value));
    }

    [Fact]
    public void Assembled_the_bytes_land_from_8000_at_chip_address_0000_every_other_byte_zero_and_source_and_image_match()
    {
        var driver = WithProcessor();
        driver.Send(id => new SetEditorSource(id, "8000 A9 42\n\nFFFC 00 80 00 00"));
        var typed = driver.Slice().Career;

        var command = driver.Send(id => new AssembleEditorSource(id));
        var assembled = driver.Slice().Career;

        Assert.Equal("8000 A9 42\n\nFFFC 00 80 00 00", typed.EditorSource);
        Assert.True(typed.IsEditorOutOfDate);
        Assert.Equal(command, Assert.Single(driver.Events().OfType<SourceAssembled>()).CommandId);
        Assert.Equal([0xA9, 0x42, 0x00], assembled.Editor[..3]);
        Assert.Equal([0x00, 0x80, 0x00, 0x00], assembled.Editor[0x7FFC..]);
        Assert.Equal(EditorImage.Size - 3, assembled.Editor.Count(value => value == 0));
        Assert.False(assembled.IsEditorOutOfDate);
    }

    [Fact]
    public void An_error_comes_back_with_its_key_line_and_column_and_the_image_and_the_flag_stay()
    {
        var driver = WithProcessor();
        driver.Send(id => new SetEditorSource(id, "8000 A9 42\n8002 4C zz"));

        var command = driver.Send(id => new AssembleEditorSource(id));
        var snapshot = driver.Slice().Career;

        var answer = Assert.Single(driver.Events().OfType<SourceAssembled>());
        Assert.Equal(command, answer.CommandId);
        Assert.False(answer.Succeeded);
        var error = Assert.Single(answer.Errors);
        Assert.Equal((HexAssembler.ErrorKey, 2, 9), (error.Key, error.Line, error.Column));
        Assert.Equal([TextArgument.Raw("text", "zz")], error.Arguments);
        Assert.All(snapshot.Editor, value => Assert.Equal(0xFF, value));
        Assert.True(snapshot.IsEditorOutOfDate);
    }

    [Theory]
    [InlineData("8000 EA\n7FFF EA", 2, 0x7FFF)]
    [InlineData("8000 EA\n\nFFFF EA EA", 3, 0x10000)]
    public void Bytes_the_processor_would_not_find_in_the_image_are_an_error_on_their_line(string source, int line, int address)
    {
        var driver = WithProcessor();
        driver.Send(id => new SetEditorSource(id, source));
        driver.Send(id => new AssembleEditorSource(id));
        driver.Slice();

        var error = Assert.Single(Assert.Single(driver.Events().OfType<SourceAssembled>()).Errors);
        Assert.Equal((EditorAssembly.OutsideImage, line, 1), (error.Key, error.Line, error.Column));
        Assert.Equal([TextArgument.Number("address", address)], error.Arguments);
    }

    [Fact]
    public void Changing_the_image_by_hand_or_the_source_sets_the_flag_until_the_next_assembly()
    {
        var driver = WithProcessor();
        Assert.False(driver.Slice().Career.IsEditorOutOfDate);
        driver.Send(id => new SetEditorSource(id, "8000 EA"));
        driver.Send(id => new AssembleEditorSource(id));
        Assert.False(driver.Slice().Career.IsEditorOutOfDate);

        driver.Send(id => new WriteEditorBytes(id, 0, [0x4C]));
        var written = driver.Slice().Career;
        driver.Send(id => new AssembleEditorSource(id));
        var again = driver.Slice().Career;
        driver.Send(id => new FillEditorImage(id, 0xEA));
        var filled = driver.Slice().Career;
        driver.Send(id => new AssembleEditorSource(id));
        driver.Send(id => new SetEditorSource(id, "8000 EA EA"));
        var typed = driver.Slice().Career;

        Assert.True(written.IsEditorOutOfDate);
        Assert.False(again.IsEditorOutOfDate);
        Assert.Equal(0xEA, again.Editor[0]);
        Assert.True(filled.IsEditorOutOfDate);
        Assert.True(typed.IsEditorOutOfDate);
    }

    [Fact]
    public void A_chip_keeps_the_source_it_was_written_with_and_reading_it_back_brings_the_source_and_the_flag()
    {
        var driver = WithProgrammer();
        driver.Send(id => new SetEditorSource(id, "8000 01 02"));
        driver.Send(id => new AssembleEditorSource(id));
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        driver.Send(id => new SetEditorSource(id, "8000 03"));
        driver.Send(id => new FillEditorImage(id, 0x00));
        driver.Send(id => new ReadChipToEditor(id, Programmer));
        var read = driver.Slice().Career;

        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(new ChipSource("8000 01 02", IsOutOfDate: false), driver.Career.MainWorkbench.Build.Source(Chip));
        Assert.Equal([0x01, 0x02, 0x00, 0x00], driver.Career.MainWorkbench.Build.Content(Chip).ToArray());
        Assert.Equal("8000 01 02", read.EditorSource);
        Assert.False(read.IsEditorOutOfDate);
        Assert.Equal([0x01, 0x02, 0x00, 0x00, 0x00], read.Editor[..5]);
    }

    [Fact]
    public void A_chip_written_with_no_source_read_back_leaves_the_source_which_no_longer_matches()
    {
        var driver = WithProgrammer();
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Send(id => new FillEditorImage(id, 0xEA));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        driver.Send(id => new SetEditorSource(id, "8000 03"));
        driver.Send(id => new AssembleEditorSource(id));
        driver.Send(id => new ReadChipToEditor(id, Programmer));
        var read = driver.Slice().Career;

        Assert.Null(driver.Career.MainWorkbench.Build.Source(Chip));
        Assert.Equal("8000 03", read.EditorSource);
        Assert.True(read.IsEditorOutOfDate);
        Assert.Equal(0xEA, read.Editor[0]);
    }

    [Fact]
    public void Source_image_flag_and_a_chip_s_source_make_the_round_trip_of_the_save_and_are_left_out_while_empty()
    {
        var data = new DataFolder(_folder.Path);
        var driver = WithProgrammer();
        data.SaveCareer("empty", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        driver.Send(id => new SetEditorSource(id, "8000 A9 42"));
        driver.Send(id => new AssembleEditorSource(id));
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        driver.Send(id => new SetEditorSource(id, "8000 A9 43"));
        driver.Slice();
        data.SaveCareer("written", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);

        var loaded = data.LoadCareer("written", TestParts.Registry());
        var empty = JsonNode.Parse(File.ReadAllText(data.CareerFile("empty")))!.AsObject();

        Assert.Equal("8000 A9 43", loaded.EditorSource);
        Assert.True(loaded.IsEditorOutOfDate);
        Assert.Equal(driver.Career.Editor.Bytes.ToArray(), loaded.Editor.Bytes.ToArray());
        Assert.Equal(new ChipSource("8000 A9 42", false), loaded.MainWorkbench.Build.Source(Chip));
        Assert.False(empty.ContainsKey("editorSource"));
        Assert.False(empty.ContainsKey("editorOutOfDate"));
        var reloaded = data.LoadCareer("empty", TestParts.Registry());
        Assert.Equal("", reloaded.EditorSource);
        Assert.False(reloaded.IsEditorOutOfDate);
    }

    private static LoopDriver WithProcessor()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Processor.Id);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, Processor, TestParts.Processor.Id, null, new WorkbenchPoint(5000, 5000)));
        driver.Slice();
        Assert.Empty(driver.Events());
        return driver;
    }

    private static LoopDriver WithProgrammer()
    {
        var driver = WithProcessor();
        driver.Career.Inventory.Add(TestParts.Memory.Id);
        driver.Career.Inventory.Add(TestParts.Programmer.Id);
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Programmer, TestParts.Programmer.Id, null, new WorkbenchPoint(1000, 2000)));
        driver.Send(id => new PlacePart(id, Chip, TestParts.Memory.Id, null, default, [new(1, LoopDriver.Board, "a1"), new(2, LoopDriver.Board, "c1")]));
        driver.Slice();
        Assert.Empty(driver.Events());
        return driver;
    }
}
