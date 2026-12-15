using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Assembler;

/// <summary>
/// vasm as the oracle: each program of <c>Programs/</c> assembles to exactly the bytes
/// <c>vasm6502_oldstyle -Fbin -dotdir -wdc02</c> made of it (<c>Programs/regenerate.sh</c>).
/// </summary>
public sealed class VasmOracleTests
{
    public static TheoryData<string> Sources => new(Programs.Sources());

    [Theory]
    [MemberData(nameof(Sources))]
    public void A_program_assembles_to_the_bytes_vasm_makes_of_it(string source)
    {
        var result = W65C02S.Assembler.Assemble(Programs.Source(source));

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(Programs.Expected(source), result.Bytes);
    }

    [Fact]
    public void The_blink_and_the_rotation_of_stage_3_fill_a_32_KB_ROM_from_8000()
    {
        foreach (var source in new[] { "stage3-blink.s", "stage3-rotate.s" })
        {
            var result = W65C02S.Assembler.Assemble(Programs.Source(source));

            Assert.Equal(0x8000, result.Origin);
            Assert.Equal(32768, result.Bytes.Length);
        }
    }

    [Fact]
    public void Every_scenario_program_the_issue_asks_for_is_there()
    {
        Assert.Contains("stage3-blink.s", Programs.Sources());
        Assert.Contains("stage3-rotate.s", Programs.Sources());
    }
}
