using RetroComputer.Modding;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Mods.Core.Assembler;

namespace RetroComputer.Mods.Core.Tests.Assembler;

public sealed class AssemblerResultTests
{
    private const string Example =
        "PORTB = $6000 ; port B\n" +
        "  .org $8000\n" +
        "reset:\n" +
        "  lda #\"H\"\n" +
        "loop: sta PORTB,x\n" +
        "  jmp loop\n";

    [Fact]
    public void Each_address_says_which_line_it_came_from()
    {
        var result = W65C02S.Assembler.Assemble(Example);

        Assert.Equal([new(0x8000, 2, 4), new(0x8002, 3, 5), new(0x8005, 3, 6)], result.AddressLines);
        Assert.Equal(5, result.LineAt(0x8004));
        Assert.Equal(0x8000, result.Origin);
        Assert.Equal([0xA9, 0x48, 0x9D, 0x00, 0x60, 0x4C, 0x02, 0x80], result.Bytes);
    }

    [Fact]
    public void Each_piece_of_the_source_is_a_typed_segment()
    {
        var result = W65C02S.Assembler.Assemble(Example);

        SourceSegment[] expected =
        [
            new(1, 1, 5, SegmentKind.Label), new(1, 7, 1, SegmentKind.Operand), new(1, 9, 5, SegmentKind.Number), new(1, 15, 8, SegmentKind.Comment),
            new(2, 3, 4, SegmentKind.Directive), new(2, 8, 5, SegmentKind.Number),
            new(3, 1, 6, SegmentKind.Label),
            new(4, 3, 3, SegmentKind.Mnemonic), new(4, 7, 1, SegmentKind.Operand), new(4, 8, 3, SegmentKind.String),
            new(5, 1, 5, SegmentKind.Label), new(5, 7, 3, SegmentKind.Mnemonic), new(5, 11, 5, SegmentKind.Operand), new(5, 16, 1, SegmentKind.Operand), new(5, 17, 1, SegmentKind.Operand),
            new(6, 3, 3, SegmentKind.Mnemonic), new(6, 7, 4, SegmentKind.Operand),
        ];
        Assert.Equal(expected, result.Segments);
    }

    [Fact]
    public void An_error_turns_the_segment_it_starts_on_into_an_error()
    {
        var result = W65C02S.Assembler.Assemble("  lda #$100 ; too big\n");

        Assert.Equal(
            [new(1, 3, 3, SegmentKind.Mnemonic), new(1, 7, 1, SegmentKind.Operand), new(1, 8, 4, SegmentKind.Error), new(1, 13, 9, SegmentKind.Comment)],
            result.Segments);
    }

    [Fact]
    public void An_instruction_in_column_1_is_shown_as_an_error()
    {
        var result = W65C02S.Assembler.Assemble("lda #1");

        Assert.Equal(new SourceSegment(1, 1, 3, SegmentKind.Error), result.Segments[0]);
    }

    [Fact]
    public void An_empty_source_assembles_to_nothing()
    {
        var result = W65C02S.Assembler.Assemble("");

        Assert.True(result.Succeeded);
        Assert.Empty(result.Bytes);
        Assert.Empty(result.Segments);
    }

    [Fact]
    public void Lines_may_end_with_CR_LF()
    {
        var result = W65C02S.Assembler.Assemble("  .org $8000\r\nloop: jmp loop ; here\r\n");

        Assert.Equal([0x4C, 0x00, 0x80], result.Bytes);
        Assert.Equal(new SourceSegment(2, 16, 6, SegmentKind.Comment), result.Segments[^1]);
    }

    [Fact]
    public void Mnemonics_and_directives_are_read_in_any_case_symbols_are_not()
    {
        Assert.Equal([0xA9, 0x01, 0xEA], W65C02S.Assembler.Assemble("  LDA #1\n  .BYTE $ea").Bytes);
        Assert.Equal(AssemblerErrors.UndefinedSymbol, Assert.Single(W65C02S.Assembler.Assemble("Loop: nop\n  jmp loop").Errors).Key);
    }

    [Fact]
    public void A_label_before_the_first_org_starts_the_image_at_0_as_vasm_does()
    {
        var result = W65C02S.Assembler.Assemble("start:\n  .org $10\n  nop");

        Assert.Equal(0, result.Origin);
        Assert.Equal(17, result.Bytes.Length);
    }

    [Fact]
    public void Sections_written_out_of_order_are_laid_from_the_lowest_address()
    {
        var result = W65C02S.Assembler.Assemble("  .org $8010\n  .byte 1\n  .org $8000\n  .byte 2");

        Assert.Equal(0x8000, result.Origin);
        Assert.Equal(17, result.Bytes.Length);
        Assert.Equal((byte)2, result.Bytes[0]);
        Assert.Equal((byte)1, result.Bytes[16]);
    }

    [Fact]
    public void A_symbol_defined_further_down_still_takes_page_zero()
    {
        Assert.Equal([0xA5, 0x10], W65C02S.Assembler.Assemble("  lda later\nlater = $10").Bytes);
        Assert.Equal([0xA5, 0x02, 0xEA], W65C02S.Assembler.Assemble("  lda next\nnext: nop").Bytes);
    }
}
