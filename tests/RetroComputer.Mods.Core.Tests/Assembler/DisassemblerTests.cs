using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Assembler;

public sealed class DisassemblerTests
{
    [Fact]
    public void The_disassembler_reads_back_the_blink_of_stage_2()
    {
        // Stage 2, step 13: $FF to $6002, then $55 and $AA to $6000 in a loop closed by JMP $8005.
        byte[] rom = [0xA9, 0xFF, 0x8D, 0x02, 0x60, 0xA9, 0x55, 0x8D, 0x00, 0x60, 0xA9, 0xAA, 0x8D, 0x00, 0x60, 0x4C, 0x05, 0x80];

        var instructions = W65C02S.Assembler.Disassembler!.Disassemble(rom, 0x8000);

        Assert.Equal(
            [
                (0x8000, "lda #$ff"), (0x8002, "sta $6002"), (0x8005, "lda #$55"), (0x8007, "sta $6000"),
                (0x800A, "lda #$aa"), (0x800C, "sta $6000"), (0x800F, "jmp $8005"),
            ],
            instructions.Select(instruction => (instruction.Address, instruction.Text)));
    }

    [Fact]
    public void What_it_reads_assembles_back_to_the_same_bytes()
    {
        var program = W65C02S.Assembler.Assemble(Programs.Source("stage3-blink.s"));
        var code = program.Bytes.AsSpan(0, 18).ToArray();

        var source = string.Concat(W65C02S.Assembler.Disassembler!.Disassemble(code, 0x8000)
            .Select(instruction => $"  {instruction.Text}\n"));

        Assert.Equal(code, W65C02S.Assembler.Assemble("  .org $8000\n" + source).Bytes);
    }

    [Theory]
    [InlineData(new byte[] { 0xD0, 0xFE }, "bne $8000")]
    [InlineData(new byte[] { 0xB1, 0x10 }, "lda ($10),y")]
    [InlineData(new byte[] { 0x7C, 0x34, 0x12 }, "jmp ($1234,x)")]
    [InlineData(new byte[] { 0x0F, 0x12, 0xFD }, "bbr0 $12,$8000")]
    [InlineData(new byte[] { 0x6A }, "ror")]
    [InlineData(new byte[] { 0x02 }, ".byte $02")]
    [InlineData(new byte[] { 0xAD, 0x00 }, ".byte $ad")]
    public void It_reads_each_mode_and_leaves_what_is_no_instruction_as_a_byte(byte[] bytes, string first)
    {
        Assert.Equal(first, W65C02S.Assembler.Disassembler!.Disassemble(bytes, 0x8000)[0].Text);
    }
}
