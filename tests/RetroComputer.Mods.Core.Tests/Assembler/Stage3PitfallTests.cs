using RetroComputer.Modding;
using RetroComputer.Mods.Core.Assembler;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Assembler;

/// <summary>The lessons of stage 3, step 4 and 5, which the game must reproduce as vasm does.</summary>
public sealed class Stage3PitfallTests
{
    [Fact]
    public void An_instruction_in_column_1_is_read_as_a_label_and_refused()
    {
        var result = W65C02S.Assembler.Assemble("lda #$ff\n  sta $6002\n");

        Assert.Empty(result.Bytes);
        var error = Assert.Single(result.Errors);
        Assert.Equal(new AssemblerError(AssemblerErrors.InstructionInColumnOne, 1, 1, [TextArgument.Raw("mnemonic", "lda")]), error);
    }

    [Fact]
    public void An_indented_instruction_assembles()
    {
        Assert.Equal([0xA9, 0xFF, 0x8D, 0x02, 0x60], W65C02S.Assembler.Assemble("  lda #$ff\n  sta $6002\n").Bytes);
    }

    [Fact]
    public void Without_the_hash_A9_becomes_A5()
    {
        Assert.Equal([0xA9, 0xFF], W65C02S.Assembler.Assemble("  lda #$ff").Bytes);
        Assert.Equal([0xA5, 0xFF], W65C02S.Assembler.Assemble("  lda $ff").Bytes);
    }

    [Fact]
    public void Without_the_dollar_the_address_is_decimal()
    {
        Assert.Equal([0x8D, 0x02, 0x60], W65C02S.Assembler.Assemble("  sta $6002").Bytes);
        Assert.Equal([0x8D, 0x72, 0x17], W65C02S.Assembler.Assemble("  sta 6002").Bytes);
    }

    [Fact]
    public void A_directive_in_column_1_is_refused()
    {
        var error = Assert.Single(W65C02S.Assembler.Assemble(".org $8000\n  nop").Errors);

        Assert.Equal(new AssemblerError(AssemblerErrors.DirectiveInColumnOne, 1, 1, [TextArgument.Raw("directive", ".org")]), error);
    }
}
