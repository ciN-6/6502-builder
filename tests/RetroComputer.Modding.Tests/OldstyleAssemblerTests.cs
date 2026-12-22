namespace RetroComputer.Modding.Tests;

public sealed class OldstyleAssemblerTests
{
    [Fact]
    public void A_mod_that_only_supplies_an_opcode_table_gets_a_working_assembler()
    {
        var opcodes = new OpcodeData[256];
        Array.Fill(opcodes, new OpcodeData(null, AddressingMode.Implied, 1, 2));
        opcodes[0xEA] = new OpcodeData("NOP", AddressingMode.Implied, 1, 2);
        opcodes[0xA9] = new OpcodeData("LDA", AddressingMode.Immediate, 2, 2);
        var assembler = new OldstyleAssembler(OpcodeTableTests.Table(opcodes));

        var result = assembler.Assemble("  .org $8000\n  lda #$42\n  nop\n");

        Assert.True(result.Succeeded);
        Assert.Equal(0x8000, result.Origin);
        Assert.Equal([(byte)0xA9, 0x42, 0xEA], result.Bytes);
        Assert.Equal(3, result.LineAt(0x8002));

        var instructions = assembler.Disassembler!.Disassemble(result.Bytes, 0x8000);
        Assert.Equal(["lda #$42", "nop"], instructions.Select(instruction => instruction.Text).Select(text => text.ToLowerInvariant()));
    }

    [Fact]
    public void A_mnemonic_the_table_lacks_is_an_error()
    {
        var opcodes = new OpcodeData[256];
        Array.Fill(opcodes, new OpcodeData(null, AddressingMode.Implied, 1, 2));
        var assembler = new OldstyleAssembler(OpcodeTableTests.Table(opcodes));

        var result = assembler.Assemble("  nop\n");

        Assert.Equal(AssemblerErrors.UnknownMnemonic, Assert.Single(result.Errors).Key);
    }
}
