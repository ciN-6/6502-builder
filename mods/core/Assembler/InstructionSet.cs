using System.Collections.Frozen;
using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Assembler;

/// <summary>
/// The instructions of an <see cref="OpcodeTable"/> by mnemonic: for each, the opcode of each addressing
/// mode it has. Built once from the table, so the assembler knows nothing of a particular processor.
/// </summary>
internal sealed class InstructionSet
{
    private readonly FrozenDictionary<string, ImmutableArray<int>> _opcodes;
    private static readonly int ModeCount = Enum.GetValues<AddressingMode>().Length;

    public InstructionSet(OpcodeTable table)
    {
        var opcodes = new Dictionary<string, int[]>(StringComparer.Ordinal);
        for (var code = 0; code < table.Count; code++)
        {
            var opcode = table[(byte)code];
            if (opcode.Mnemonic is null)
                continue;

            if (!opcodes.TryGetValue(opcode.Mnemonic, out var modes))
            {
                modes = new int[ModeCount];
                Array.Fill(modes, -1);
                opcodes.Add(opcode.Mnemonic, modes);
            }

            // The first opcode of a mode wins, should a table hold two.
            if (modes[(int)opcode.Mode] < 0)
                modes[(int)opcode.Mode] = code;
        }

        var frozen = new Dictionary<string, ImmutableArray<int>>(StringComparer.Ordinal);
        foreach (var (mnemonic, modes) in opcodes)
            frozen.Add(mnemonic, [.. modes]);
        _opcodes = frozen.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Whether the processor has this mnemonic, written in any case.</summary>
    public bool Has(string mnemonic) => _opcodes.ContainsKey(mnemonic.ToUpperInvariant());

    /// <summary>The opcode of a mnemonic, in capitals, in a mode, or −1 when it has no such mode.</summary>
    public int Opcode(string mnemonic, AddressingMode mode) =>
        _opcodes.TryGetValue(mnemonic, out var modes) ? modes[(int)mode] : -1;

    /// <summary>Whether a mnemonic, in capitals, has a mode.</summary>
    public bool HasMode(string mnemonic, AddressingMode mode) => Opcode(mnemonic, mode) >= 0;

    /// <summary>
    /// How many bytes follow the opcode in a mode. BRK is one byte, as vasm writes it, though the processor
    /// skips the byte after it.
    /// </summary>
    public static int OperandBytes(AddressingMode mode) => mode switch
    {
        AddressingMode.Implied or AddressingMode.Accumulator or AddressingMode.Stack => 0,
        AddressingMode.Absolute or AddressingMode.AbsoluteX or AddressingMode.AbsoluteY
            or AddressingMode.AbsoluteIndirect or AddressingMode.AbsoluteXIndirect
            or AddressingMode.ZeroPageRelative => 2,
        _ => 1,
    };
}
