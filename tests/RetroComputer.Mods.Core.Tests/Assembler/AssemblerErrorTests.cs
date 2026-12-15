using System.Text.Json;
using RetroComputer.Modding;
using RetroComputer.Mods.Core.Assembler;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Assembler;

public sealed class AssemblerErrorTests
{
    // Each source has one error, at the line and column given (both from 1).
    public static TheoryData<string, string, int, int> Errors => new()
    {
        { "nop\n", AssemblerErrors.InstructionInColumnOne, 1, 1 },
        { "  nop\n.byte 1\n", AssemblerErrors.DirectiveInColumnOne, 2, 1 },
        { "$10 = 4\n", AssemblerErrors.InvalidLabel, 1, 1 },
        { "  nop\n  foo #1\n", AssemblerErrors.UnknownMnemonic, 2, 3 },
        { "  .text \"a\"\n", AssemblerErrors.UnknownDirective, 1, 3 },
        { "  stx $1234,x\n", AssemblerErrors.InvalidAddressingMode, 1, 3 },
        { "  lda #\n", AssemblerErrors.OperandExpected, 1, 8 },
        { "  .byte 1,,2\n", AssemblerErrors.OperandExpected, 1, 11 },
        { "  lda #1 2\n", AssemblerErrors.Unexpected, 1, 10 },
        { "  lda #(1 + 2\n", AssemblerErrors.ParenthesisNotClosed, 1, 8 },
        { "  .byte \"abc\n", AssemblerErrors.UnterminatedString, 1, 9 },
        { "  lda #\"ab\"\n", AssemblerErrors.StringAsNumber, 1, 8 },
        { "  .byte \"é\"\n", AssemblerErrors.NotAscii, 1, 10 },
        { "  lda #%102\n", AssemblerErrors.InvalidNumber, 1, 8 },
        { "  lda #$\n", AssemblerErrors.InvalidNumber, 1, 8 },
        { "  nop\n  jmp nowhere\n", AssemblerErrors.UndefinedSymbol, 2, 7 },
        { "loop: nop\nloop: nop\n", AssemblerErrors.LabelRedefined, 2, 1 },
        { "A = 1\nA = 2\n", AssemblerErrors.SymbolRedefined, 2, 1 },
        { "  lda #4 / (2 - 2)\n", AssemblerErrors.DivisionByZero, 1, 10 },
        { "  lda #$100\n", AssemblerErrors.ByteOutOfRange, 1, 8 },
        { "  .byte 1, 256\n", AssemblerErrors.ByteOutOfRange, 1, 12 },
        { "  .word $10000\n", AssemblerErrors.WordOutOfRange, 1, 9 },
        { "  lda ($1234),y\n", AssemblerErrors.NotZeroPage, 1, 8 },
        { "  jmp $10000\n", AssemblerErrors.AddressOutOfRange, 1, 7 },
        { "  .org $10000\n", AssemblerErrors.AddressOutOfRange, 1, 8 },
        { "  .org $8000\nback: nop\n  .org $8100\n  bne back\n", AssemblerErrors.BranchOutOfRange, 4, 7 },
        { "  .org $ffff\n  .word 1\n", AssemblerErrors.PastEndOfMemory, 2, 1 },
        { "  .org $8000\n  nop\n  .org $8000\n  nop\n", AssemblerErrors.Overlap, 3, 3 },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void Each_error_carries_its_key_its_line_and_its_column(string source, string key, int line, int column)
    {
        var result = W65C02S.Assembler.Assemble(source);

        var error = Assert.Single(result.Errors);
        Assert.Equal((key, line, column), (error.Key, error.Line, error.Column));
        Assert.Empty(result.Bytes);
        Assert.Empty(result.AddressLines);
    }

    [Fact]
    public void Every_error_is_tested()
    {
        var tested = Errors.Select(row => row.Data.Item2).ToHashSet();

        Assert.Equal(AssemblerErrors.All.Order(), tested.Order());
    }

    [Fact]
    public void An_error_names_what_is_wrong_as_typed_arguments()
    {
        Assert.Equal([TextArgument.Raw("symbol", "nowhere")], W65C02S.Assembler.Assemble("  jmp nowhere").Errors[0].Arguments);
        Assert.Equal([TextArgument.Number("value", 256)], W65C02S.Assembler.Assemble("  lda #256").Errors[0].Arguments);
        Assert.Equal([TextArgument.Number("distance", 254)],
            W65C02S.Assembler.Assemble("  .org $8000\n  bne far\n  .org $8100\nfar: nop").Errors[0].Arguments);
        Assert.Equal([TextArgument.Raw("address", "$8000")],
            W65C02S.Assembler.Assemble("  .org $8000\n  nop\n  .org $8000\n  nop").Errors[0].Arguments);
    }

    [Fact]
    public void Errors_on_several_lines_are_all_reported_in_the_order_of_the_source()
    {
        var errors = W65C02S.Assembler.Assemble("  foo\n  lda #$100\nnop\n  jmp nowhere\n").Errors;

        Assert.Equal(
            [(AssemblerErrors.UnknownMnemonic, 1), (AssemblerErrors.ByteOutOfRange, 2), (AssemblerErrors.InstructionInColumnOne, 3), (AssemblerErrors.UndefinedSymbol, 4)],
            errors.Select(error => (error.Key, error.Line)));
    }

    [Fact]
    public void Every_error_has_an_English_text()
    {
        var english = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(Programs.Folder, "..", "..", "..", "..", "mods", "core", "lang", "en.json")))!;

        Assert.All(AssemblerErrors.All, key => Assert.True(english.ContainsKey(key), $"No English text for {key}"));
    }
}
