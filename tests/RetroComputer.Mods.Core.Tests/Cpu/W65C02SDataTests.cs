using RetroComputer.Modding;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Cpu;

public sealed class W65C02SDataTests
{
    [Fact]
    public void The_W65C02S_is_a_wide_40_pin_DIP_of_the_core_mod()
    {
        var data = W65C02S.Data;

        Assert.Equal("core.w65c02s", data.Id);
        Assert.Equal("core", data.ModId);
        Assert.Equal("core.part.w65c02s", data.NameKey);
        Assert.Equal(new DipPackage(40, DipWidth.Wide), data.Package);
    }

    [Fact]
    public void Its_pins_follow_the_datasheet()
    {
        // The pinout of the W65C02S datasheet, as game/js/pins.js has it.
        string[] names =
        [
            "VPB", "RDY", "PHI1O", "IRQB", "MLB", "NMIB", "SYNC", "VDD",
            "A0", "A1", "A2", "A3", "A4", "A5", "A6", "A7", "A8", "A9", "A10", "A11",
            "VSS", "A12", "A13", "A14", "A15",
            "D7", "D6", "D5", "D4", "D3", "D2", "D1", "D0",
            "RWB", "NC", "BE", "PHI2", "SOB", "PHI2O", "RESB",
        ];

        Assert.Equal(names, W65C02S.Data.Pins.Select(pin => pin.Name));
    }

    [Theory]
    [InlineData("RDY", PinKind.Input)]
    [InlineData("IRQB", PinKind.Input)]
    [InlineData("NMIB", PinKind.Input)]
    [InlineData("BE", PinKind.Input)]
    [InlineData("PHI2", PinKind.Input)]
    [InlineData("SOB", PinKind.Input)]
    [InlineData("RESB", PinKind.Input)]
    [InlineData("VPB", PinKind.PushPull)]
    [InlineData("PHI1O", PinKind.PushPull)]
    [InlineData("MLB", PinKind.PushPull)]
    [InlineData("SYNC", PinKind.PushPull)]
    [InlineData("PHI2O", PinKind.PushPull)]
    [InlineData("A0", PinKind.TriState)]
    [InlineData("A15", PinKind.TriState)]
    [InlineData("RWB", PinKind.TriState)]
    [InlineData("D0", PinKind.Bidirectional)]
    [InlineData("D7", PinKind.Bidirectional)]
    [InlineData("VDD", PinKind.Power)]
    [InlineData("VSS", PinKind.Ground)]
    [InlineData("NC", PinKind.NotConnected)]
    public void Each_pin_has_its_kind(string name, PinKind kind)
    {
        Assert.Equal(kind, W65C02S.Data.Pins.Single(pin => pin.Name == name).Kind);
    }

    [Fact]
    public void It_declares_its_opcode_table()
    {
        Assert.Same(W65C02S.Opcodes, W65C02S.Data.Opcodes);
    }

    [Fact]
    public void The_datasheet_defines_212_opcodes()
    {
        var defined = Enumerable.Range(0, 256).Count(code => W65C02S.Opcodes[(byte)code].Mnemonic is not null);

        Assert.Equal(212, defined);
    }

    // Entries checked against the W65C02S datasheet's instruction tables.
    [Theory]
    [InlineData(0xEA, "NOP", AddressingMode.Implied, 1, 2)]
    [InlineData(0xA9, "LDA", AddressingMode.Immediate, 2, 2)]
    [InlineData(0xAD, "LDA", AddressingMode.Absolute, 3, 4)]
    [InlineData(0xB1, "LDA", AddressingMode.ZeroPageIndirectY, 2, 5)]
    [InlineData(0xB2, "LDA", AddressingMode.ZeroPageIndirect, 2, 5)]
    [InlineData(0x8D, "STA", AddressingMode.Absolute, 3, 4)]
    [InlineData(0x9D, "STA", AddressingMode.AbsoluteX, 3, 5)]
    [InlineData(0x9C, "STZ", AddressingMode.Absolute, 3, 4)]
    [InlineData(0xFE, "INC", AddressingMode.AbsoluteX, 3, 7)]
    [InlineData(0x1A, "INC", AddressingMode.Accumulator, 1, 2)]
    [InlineData(0x4C, "JMP", AddressingMode.Absolute, 3, 3)]
    [InlineData(0x6C, "JMP", AddressingMode.AbsoluteIndirect, 3, 6)]
    [InlineData(0x7C, "JMP", AddressingMode.AbsoluteXIndirect, 3, 6)]
    [InlineData(0x20, "JSR", AddressingMode.Absolute, 3, 6)]
    [InlineData(0x60, "RTS", AddressingMode.Stack, 1, 6)]
    [InlineData(0x40, "RTI", AddressingMode.Stack, 1, 6)]
    [InlineData(0x00, "BRK", AddressingMode.Stack, 2, 7)]
    [InlineData(0x48, "PHA", AddressingMode.Stack, 1, 3)]
    [InlineData(0x68, "PLA", AddressingMode.Stack, 1, 4)]
    [InlineData(0xD0, "BNE", AddressingMode.Relative, 2, 2)]
    [InlineData(0x80, "BRA", AddressingMode.Relative, 2, 3)]
    [InlineData(0x0F, "BBR0", AddressingMode.ZeroPageRelative, 3, 5)]
    [InlineData(0xFF, "BBS7", AddressingMode.ZeroPageRelative, 3, 5)]
    [InlineData(0x87, "SMB0", AddressingMode.ZeroPage, 2, 5)]
    [InlineData(0x04, "TSB", AddressingMode.ZeroPage, 2, 5)]
    [InlineData(0x89, "BIT", AddressingMode.Immediate, 2, 2)]
    [InlineData(0xCB, "WAI", AddressingMode.Implied, 1, 3)]
    [InlineData(0xDB, "STP", AddressingMode.Implied, 1, 3)]
    [InlineData(0x03, null, AddressingMode.Implied, 1, 1)]
    [InlineData(0x02, null, AddressingMode.Immediate, 2, 2)]
    public void An_entry_matches_the_datasheet(int code, string? mnemonic, AddressingMode mode, int bytes, int cycles)
    {
        var entry = W65C02S.Opcodes[(byte)code];
        Assert.Equal((mnemonic, mode, bytes, cycles), (entry.Mnemonic, entry.Mode, entry.Bytes, entry.Cycles));
    }
}
