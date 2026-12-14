using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Cpu;

/// <summary>The W65C02S microprocessor, a part of <c>core</c> that talks only through its pins.</summary>
public sealed class W65C02S : IChip
{
    /// <summary>The opcode table of the W65C02S, which the assembler shares.</summary>
    public static OpcodeTable Opcodes => W65C02SOpcodes.Table;

    /// <summary>The data of the part <c>core.w65c02s</c>.</summary>
    public static PartData Data { get; } = new(
        "core.w65c02s",
        "core.part.w65c02s",
        W65C02SPins.All(),
        new DipPackage(40, DipWidth.Wide),
        new Money(800),
        opcodes: W65C02SOpcodes.Table);

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId)
    {
    }
}
