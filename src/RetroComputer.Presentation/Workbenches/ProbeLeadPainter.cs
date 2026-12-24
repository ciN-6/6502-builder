using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// The probes of an instrument, in thousandths of an inch on the workbench: for each, a lead from where its end rests on the
/// instrument to the hole it is planted in, and a clip at each end. The tip is the probe's colour, the ground dark with a ring
/// of that colour, so that two probes are told apart.
/// </summary>
public static class ProbeLeadPainter
{
    private static readonly PaintColor[] Colours =
    [
        new(0xF2, 0xD0, 0x3C), new(0x4C, 0xC8, 0xF0), new(0xE8, 0x6A, 0xC8), new(0x6C, 0xD8, 0x6C),
    ];

    private static readonly PaintColor Ground = new(0x20, 0x22, 0x26);

    /// <summary>The colour of the probe at this index among its instrument's.</summary>
    public static PaintColor ColourOf(int probe) => Colours[probe % Colours.Length];

    /// <summary>
    /// The leads of a part's planted ends; nothing for a part with no probe. Drawn before the instrument, so that each comes
    /// out from behind its case and never crosses its screen.
    /// </summary>
    public static void Leads(IPainter painter, LaidPart part)
    {
        var probes = part.Part.Data.Probes;
        for (var probe = 0; probe < probes.Count; probe++)
        {
            foreach (var isTip in (ReadOnlySpan<bool>)[false, true])
            {
                var pin = isTip ? probes[probe].TipPin : probes[probe].GroundPin;
                if (part.IsPlanted(pin))
                    Cable(painter, part.RestOf(pin), part.Pins[pin - 1], probe, isTip);
            }
        }
    }

    /// <summary>The clip of each end of a part's probes, in its hole or resting on the instrument: over everything.</summary>
    public static void Clips(IPainter painter, LaidPart part)
    {
        var probes = part.Part.Data.Probes;
        for (var probe = 0; probe < probes.Count; probe++)
        {
            foreach (var isTip in (ReadOnlySpan<bool>)[false, true])
            {
                var pin = isTip ? probes[probe].TipPin : probes[probe].GroundPin;
                Clip(painter, part.Pins[pin - 1], probe, isTip);
            }
        }
    }

    /// <summary>One lead, from the instrument to where its end is, with its clip.</summary>
    public static void Lead(IPainter painter, PaintPoint from, PaintPoint to, int probe, bool isTip)
    {
        Cable(painter, from, to, probe, isTip);
        Clip(painter, to, probe, isTip);
    }

    private static void Cable(IPainter painter, PaintPoint from, PaintPoint to, int probe, bool isTip) =>
        painter.Path(WireCurve.Through([from, to]).ToPath(), null, new PaintStroke(isTip ? ColourOf(probe) : Ground, isTip ? 26 : 20, RoundCaps: true));

    private static void Clip(IPainter painter, PaintPoint at, int probe, bool isTip) =>
        painter.Ellipse(at, 34, 34, isTip ? ColourOf(probe) : Ground, new PaintStroke(isTip ? Ground : ColourOf(probe), 10));
}
