using RetroComputer.Modding;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests.Cpu;

/// <summary>The opcode table the part declares says what the CPU does on its pins.</summary>
public sealed class W65C02SOpcodeTableTests
{
    private const int Start = 0x0200;

    /// <summary>Every opcode but WAI and STP, which halt rather than go on to the next instruction.</summary>
    public static TheoryData<int> Opcodes => new(Enumerable.Range(0, 256).Where(opcode => opcode is not (0xCB or 0xDB)));

    private static readonly string[] JumpsAndReturns = ["BRK", "JSR", "JMP", "RTS", "RTI"];

    /// <summary>
    /// The fewest cycles from one opcode fetch to the next, over operands and flags that cross no page and
    /// take no branch, in binary mode, are the table's; past an instruction that does not jump, the next
    /// fetch is the table's bytes further on.
    /// </summary>
    [Theory]
    [MemberData(nameof(Opcodes))]
    public void Cycles_and_bytes_match_what_the_CPU_does(int opcode)
    {
        var entry = W65C02S.Opcodes[(byte)opcode];
        var runs = new List<(int Cycles, int Next)>();
        foreach (var fill in new byte[] { 0x00, 0xFF })
        {
            // Flags all clear, or all set but D: one of the two leaves each conditional branch untaken.
            foreach (var status in new byte[] { 0x20, 0xE7 })
                runs.Add(Run(opcode, fill, status));
        }

        Assert.Equal(entry.Cycles, runs.Min(run => run.Cycles));
        if (!JumpsAndReturns.Contains(entry.Mnemonic) && entry.Mode is not (AddressingMode.Relative or AddressingMode.ZeroPageRelative))
            Assert.All(runs, run => Assert.Equal(Start + entry.Bytes, run.Next));
        if (entry.Mode is AddressingMode.Relative or AddressingMode.ZeroPageRelative && entry.Mnemonic != "BRA")
            Assert.Contains(runs, run => run.Next == Start + entry.Bytes);
    }

    /// <summary>The cycles until the next opcode fetch, and its address.</summary>
    private static (int Cycles, int Next) Run(int opcode, byte fill, byte status)
    {
        var bus = new CpuOnBus();
        Array.Fill(bus.Memory, fill);
        bus.Memory[Start] = (byte)opcode;
        bus.Cpu.Load(new W65C02SRegisters(Start, 0xFF, 0, 0, 0, status));

        Assert.Equal(Start | 0x10000, bus.Cycle());
        for (var cycles = 1; cycles < 20; cycles++)
        {
            var seen = bus.Cycle();
            if (seen >= 0x10000)
                return (cycles, seen & 0xFFFF);
        }

        throw new InvalidOperationException($"Opcode ${opcode:X2} did not reach another opcode fetch.");
    }
}
