namespace RetroComputer.Modding;

/// <summary>
/// A probe of an instrument (<see cref="PartData.Probes"/>): a lead with two ends, its tip in the hole to read and its ground
/// in a hole joined to ground. Each end is a passive pin of the part, planted in a hole away from it or nowhere; neither drives
/// anything, so reading never changes what the build does. The part hears of the voltage at the tip through
/// <see cref="IChip.OnSignal"/>.
/// </summary>
/// <param name="Id">Its id, unique within the part.</param>
/// <param name="NameKey">The key of its translated name.</param>
/// <param name="TipPin">The number of the pin that is its tip.</param>
/// <param name="GroundPin">The number of the pin that is its ground.</param>
public sealed record ProbeData(string Id, string NameKey, int TipPin, int GroundPin)
{
    private static readonly PaintColor[] Colours =
    [
        new(0xF2, 0xD0, 0x3C), new(0x4C, 0xC8, 0xF0), new(0xE8, 0x6A, 0xC8), new(0x6C, 0xD8, 0x6C),
    ];

    /// <summary>
    /// The colour of the probe at this index among its instrument's, from 0: the game draws its lead in it, and the
    /// instrument draws in it what that probe reads. Four differ, then they come round again.
    /// </summary>
    public static PaintColor ColourOf(int probe) => Colours[probe % Colours.Length];
}
