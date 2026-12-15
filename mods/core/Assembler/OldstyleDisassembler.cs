using System.Globalization;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Assembler;

/// <summary>
/// Reads bytes back into the mnemonics of the 6502 family, driven by the processor's <see cref="OpcodeTable"/>,
/// in the syntax <see cref="OldstyleAssembler"/> reads: <c>lda #$42</c>, <c>sta $6000</c>, <c>bne $8005</c>.
/// </summary>
public sealed class OldstyleDisassembler : IDisassembler
{
    private readonly OpcodeTable _opcodes;

    /// <param name="opcodes">The opcode table of the processor whose bytes it reads.</param>
    public OldstyleDisassembler(OpcodeTable opcodes)
    {
        ArgumentNullException.ThrowIfNull(opcodes);
        _opcodes = opcodes;
    }

    /// <inheritdoc/>
    public IReadOnlyList<DisassembledInstruction> Disassemble(IReadOnlyList<byte> bytes, int origin)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        var instructions = new List<DisassembledInstruction>();
        var i = 0;
        while (i < bytes.Count)
        {
            var address = origin + i;
            var opcode = _opcodes[bytes[i]];
            var length = 1 + InstructionSet.OperandBytes(opcode.Mode);
            if (opcode.Mnemonic is null || i + length > bytes.Count)
            {
                instructions.Add(new DisassembledInstruction(address, 1, $".byte {Hex(bytes[i], 2)}"));
                i++;
                continue;
            }

            var low = length > 1 ? bytes[i + 1] : 0;
            var word = length > 2 ? low | (bytes[i + 2] << 8) : low;
            var mnemonic = opcode.Mnemonic.ToLowerInvariant();
            var operand = opcode.Mode switch
            {
                AddressingMode.Implied or AddressingMode.Accumulator or AddressingMode.Stack => "",
                AddressingMode.Immediate => $"#{Hex(low, 2)}",
                AddressingMode.ZeroPage => Hex(low, 2),
                AddressingMode.ZeroPageX => $"{Hex(low, 2)},x",
                AddressingMode.ZeroPageY => $"{Hex(low, 2)},y",
                AddressingMode.ZeroPageXIndirect => $"({Hex(low, 2)},x)",
                AddressingMode.ZeroPageIndirectY => $"({Hex(low, 2)}),y",
                AddressingMode.ZeroPageIndirect => $"({Hex(low, 2)})",
                AddressingMode.Absolute => Hex(word, 4),
                AddressingMode.AbsoluteX => $"{Hex(word, 4)},x",
                AddressingMode.AbsoluteY => $"{Hex(word, 4)},y",
                AddressingMode.AbsoluteIndirect => $"({Hex(word, 4)})",
                AddressingMode.AbsoluteXIndirect => $"({Hex(word, 4)},x)",
                AddressingMode.Relative => Hex(Target(address + 2, low), 4),
                _ => $"{Hex(low, 2)},{Hex(Target(address + 3, bytes[i + 2]), 4)}",
            };

            instructions.Add(new DisassembledInstruction(address, length, operand.Length == 0 ? mnemonic : $"{mnemonic} {operand}"));
            i += length;
        }
        return instructions;
    }

    private static int Target(int next, int offset) => (next + (sbyte)offset) & 0xFFFF;

    private static string Hex(int value, int digits) => "$" + value.ToString(digits == 2 ? "x2" : "x4", CultureInfo.InvariantCulture);
}
