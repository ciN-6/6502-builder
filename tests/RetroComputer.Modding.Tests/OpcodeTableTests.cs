namespace RetroComputer.Modding.Tests;

public sealed class OpcodeTableTests
{
    [Fact]
    public void A_table_gives_each_opcode_its_data()
    {
        var table = Table(Opcodes(code => code == 0xEA
            ? new OpcodeData("NOP", AddressingMode.Implied, 1, 2)
            : new OpcodeData(null, AddressingMode.Implied, 1, 1)));

        Assert.Equal(new OpcodeData("NOP", AddressingMode.Implied, 1, 2), table[0xEA]);
        Assert.Null(table[0x03].Mnemonic);
        Assert.Equal(256, table.Count);
    }

    [Theory]
    [InlineData(255)]
    [InlineData(257)]
    public void A_table_has_one_entry_per_byte_value(int count)
    {
        var opcodes = new OpcodeData[count];
        Array.Fill(opcodes, new OpcodeData(null, AddressingMode.Implied, 1, 1));

        Assert.Throws<ArgumentException>(() => new OpcodeTable(opcodes, new Dictionary<string, MnemonicData>()));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(4, 2)]
    [InlineData(1, 0)]
    public void An_opcode_has_one_to_three_bytes_and_at_least_one_cycle(int bytes, int cycles)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OpcodeData("NOP", AddressingMode.Implied, bytes, cycles));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("nop")]
    public void A_mnemonic_is_written_in_capitals(string mnemonic)
    {
        Assert.Throws<ArgumentException>(() => new OpcodeData(mnemonic, AddressingMode.Implied, 1, 2));
    }

    [Fact]
    public void A_part_declares_its_opcode_table()
    {
        var table = Table(Opcodes(_ => new OpcodeData("NOP", AddressingMode.Implied, 1, 2)));

        var cpu = new PartData(
            "test.cpu", "test.part.cpu",
            [new(1, "VDD", PinKind.Power), new(2, "VSS", PinKind.Power)],
            new DipPackage(2, DipWidth.Narrow), new Money(100),
            opcodes: table);

        Assert.Same(table, cpu.Opcodes);
    }

    [Fact]
    public void A_part_that_runs_no_program_has_no_opcode_table()
    {
        var resistor = new PartData(
            "test.resistor", "test.part.resistor",
            [new(1, "1", PinKind.Analog), new(2, "2", PinKind.Analog)],
            new TwoLeadPackage(), new Money(1));

        Assert.Null(resistor.Opcodes);
    }

    [Fact]
    public void A_table_describes_each_mnemonic_with_a_translation_key_and_the_flags_it_changes()
    {
        var table = Table(Opcodes(code => code == 0xA9
            ? new OpcodeData("LDA", AddressingMode.Immediate, 2, 2)
            : new OpcodeData(null, AddressingMode.Implied, 1, 1)));

        var lda = Assert.Single(table.Mnemonics);
        Assert.Equal("LDA", lda.Key);
        Assert.Equal("test.opcode.lda", lda.Value.DescriptionKey);
        Assert.Equal(StatusFlags.Negative | StatusFlags.Zero, lda.Value.Modifies);
    }

    [Fact]
    public void A_mnemonic_with_no_description_is_refused()
    {
        var opcodes = Opcodes(code => code == 0xEA ? new OpcodeData("NOP", AddressingMode.Implied, 1, 2) : new OpcodeData(null, AddressingMode.Implied, 1, 1));

        var error = Assert.Throws<ArgumentException>(() => new OpcodeTable(opcodes, new Dictionary<string, MnemonicData>()));

        Assert.Contains("NOP", error.Message);
    }

    [Fact]
    public void A_description_for_a_mnemonic_no_opcode_has_is_refused()
    {
        var opcodes = Opcodes(_ => new OpcodeData(null, AddressingMode.Implied, 1, 1));
        var mnemonics = new Dictionary<string, MnemonicData> { ["LDA"] = new("test.opcode.lda", StatusFlags.None) };

        var error = Assert.Throws<ArgumentException>(() => new OpcodeTable(opcodes, mnemonics));

        Assert.Contains("LDA", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void A_description_key_is_not_blank(string key)
    {
        Assert.Throws<ArgumentException>(() => new MnemonicData(key, StatusFlags.None));
    }

    [Fact]
    public void Added_cycles_default_to_none_and_are_kept_when_given()
    {
        var plain = new OpcodeData("LDA", AddressingMode.AbsoluteX, 3, 4);
        var crossing = new OpcodeData("LDA", AddressingMode.AbsoluteX, 3, 4, pageCrossedCycles: 1);
        var branch = new OpcodeData("BNE", AddressingMode.Relative, 2, 2, pageCrossedCycles: 1, branchTakenCycles: 1);

        Assert.Equal((0, 0), (plain.PageCrossedCycles, plain.BranchTakenCycles));
        Assert.Equal((1, 0), (crossing.PageCrossedCycles, crossing.BranchTakenCycles));
        Assert.Equal((1, 1), (branch.PageCrossedCycles, branch.BranchTakenCycles));
    }

    [Fact]
    public void Added_cycles_cannot_be_negative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OpcodeData("LDA", AddressingMode.AbsoluteX, 3, 4, pageCrossedCycles: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OpcodeData("BNE", AddressingMode.Relative, 2, 2, branchTakenCycles: -1));
    }

    [Fact]
    public void An_undefined_opcode_adds_no_cycles()
    {
        Assert.Throws<ArgumentException>(() => new OpcodeData(null, AddressingMode.AbsoluteX, 3, 4, pageCrossedCycles: 1));
    }

    [Theory]
    [InlineData(AddressingMode.Implied)]
    [InlineData(AddressingMode.Absolute)]
    [InlineData(AddressingMode.ZeroPageX)]
    public void A_branch_is_only_taken_by_a_relative_instruction(AddressingMode mode)
    {
        Assert.Throws<ArgumentException>(() => new OpcodeData("LDA", mode, 2, 3, branchTakenCycles: 1));
    }

    [Theory]
    [InlineData(AddressingMode.Implied)]
    [InlineData(AddressingMode.Absolute)]
    [InlineData(AddressingMode.ZeroPageX)]
    [InlineData(AddressingMode.Immediate)]
    public void A_page_is_only_crossed_by_an_indexed_or_relative_instruction(AddressingMode mode)
    {
        Assert.Throws<ArgumentException>(() => new OpcodeData("LDA", mode, 2, 3, pageCrossedCycles: 1));
    }

    [Theory]
    [InlineData(AddressingMode.AbsoluteX)]
    [InlineData(AddressingMode.AbsoluteY)]
    [InlineData(AddressingMode.ZeroPageIndirectY)]
    [InlineData(AddressingMode.Relative)]
    [InlineData(AddressingMode.ZeroPageRelative)]
    public void A_page_is_crossed_by_an_indexed_or_relative_instruction(AddressingMode mode)
    {
        var opcode = new OpcodeData("LDA", mode, 2, 3, pageCrossedCycles: 1);

        Assert.Equal(1, opcode.PageCrossedCycles);
    }

    /// <summary>A table whose every mnemonic is described: LDA changes N and Z, any other none.</summary>
    internal static OpcodeTable Table(OpcodeData[] opcodes) => new(
        opcodes,
        opcodes.Where(opcode => opcode.Mnemonic is not null).Select(opcode => opcode.Mnemonic!).Distinct().ToDictionary(
            mnemonic => mnemonic,
            mnemonic => new MnemonicData($"test.opcode.{mnemonic.ToLowerInvariant()}", mnemonic == "LDA" ? StatusFlags.Negative | StatusFlags.Zero : StatusFlags.None)));

    private static OpcodeData[] Opcodes(Func<int, OpcodeData> entry)
    {
        var opcodes = new OpcodeData[256];
        for (var code = 0; code < opcodes.Length; code++)
            opcodes[code] = entry(code);
        return opcodes;
    }
}
