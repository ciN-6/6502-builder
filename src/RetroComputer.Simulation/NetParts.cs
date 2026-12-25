namespace RetroComputer.Simulation;

/// <summary>Some of the parts on each net of a compilation, each once, in the order of the net's pins: made once, read in the loop.</summary>
internal sealed class NetParts
{
    private readonly int[] _start;
    private readonly PartSlot[] _parts;

    private NetParts(int[] start, PartSlot[] parts)
    {
        _start = start;
        _parts = parts;
    }

    public static NetParts None() => new([0], []);

    public ReadOnlySpan<PartSlot> On(int net) => _parts.AsSpan(_start[net], _start[net + 1] - _start[net]);

    /// <param name="compiled">The compilation.</param>
    /// <param name="slots">Its parts, in its order.</param>
    /// <param name="wanted">Whether a part counts for a pin of it, given by its index.</param>
    public static NetParts Of(CompiledCircuit compiled, PartSlot[] slots, Func<PartSlot, int, bool> wanted)
    {
        var start = new int[compiled.NetCount + 1];
        var parts = new List<PartSlot>();
        var seen = new HashSet<PartSlot>(ReferenceEqualityComparer.Instance);
        for (var net = 0; net < compiled.NetCount; net++)
        {
            seen.Clear();
            for (var p = compiled.NetPinStart[net]; p < compiled.NetPinStart[net + 1]; p++)
            {
                var slot = slots[compiled.NetPinPart[p]];
                if (wanted(slot, compiled.NetPinIndex[p]) && seen.Add(slot))
                    parts.Add(slot);
            }
            start[net + 1] = parts.Count;
        }
        return new NetParts(start, [.. parts]);
    }
}
