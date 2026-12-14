namespace RetroComputer.Modding.Tests;

public sealed class OpcodeTableTests
{
    [Fact]
    public void A_table_gives_each_opcode_its_data()
    {
        var table = new OpcodeTable(Opcodes(code => code == 0xEA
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

        Assert.Throws<ArgumentException>(() => new OpcodeTable(opcodes));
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
        var table = new OpcodeTable(Opcodes(_ => new OpcodeData("NOP", AddressingMode.Implied, 1, 2)));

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

    private static OpcodeData[] Opcodes(Func<int, OpcodeData> entry)
    {
        var opcodes = new OpcodeData[256];
        for (var code = 0; code < opcodes.Length; code++)
            opcodes[code] = entry(code);
        return opcodes;
    }
}
