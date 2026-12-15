namespace RetroComputer.Modding.Tests;

public sealed class AssemblerTests
{
    [Fact]
    public void A_result_says_which_line_each_address_came_from()
    {
        var result = new AssemblerResult(
            0x8000, [0xA9, 0xFF, 0x8D, 0x02, 0x60],
            [new(0x8000, 2, 3), new(0x8002, 3, 4)], [], []);

        Assert.Equal(3, result.LineAt(0x8000));
        Assert.Equal(3, result.LineAt(0x8001));
        Assert.Equal(4, result.LineAt(0x8004));
        Assert.Null(result.LineAt(0x8005));
        Assert.Null(result.LineAt(0x7FFF));
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void A_source_with_errors_assembles_to_no_bytes()
    {
        AssemblerError[] errors = [new("test.asm.error.unknown", 1, 2, [TextArgument.Raw("mnemonic", "foo")])];

        Assert.Throws<ArgumentException>(() => new AssemblerResult(0, [0xEA], [], errors, []));
        Assert.False(new AssemblerResult(0, [], [], errors, []).Succeeded);
    }

    [Fact]
    public void Two_errors_are_equal_when_their_key_place_and_arguments_are()
    {
        var error = new AssemblerError("test.asm.error.unknown", 1, 2, [TextArgument.Raw("mnemonic", "foo")]);

        Assert.Equal(error, new AssemblerError("test.asm.error.unknown", 1, 2, [TextArgument.Raw("mnemonic", "foo")]));
        Assert.NotEqual(error, new AssemblerError("test.asm.error.unknown", 1, 2, [TextArgument.Raw("mnemonic", "bar")]));
        Assert.NotEqual(error, error with { Column = 3 });
    }

    [Fact]
    public void An_assembler_has_no_disassembler_by_default()
    {
        IAssembler assembler = new NoBytes();

        Assert.Null(assembler.Disassembler);
    }

    [Fact]
    public void A_processor_part_names_its_assembler()
    {
        var assembler = new NoBytes();

        var cpu = new PartData(
            "test.cpu", "test.part.cpu",
            [new(1, "VDD", PinKind.Power), new(2, "VSS", PinKind.Ground)],
            new DipPackage(2, DipWidth.Narrow), new Money(100),
            assembler: assembler);

        Assert.Same(assembler, cpu.Assembler);
    }

    private sealed class NoBytes : IAssembler
    {
        public AssemblerResult Assemble(string source) => new(0, [], [], [], []);
    }
}
