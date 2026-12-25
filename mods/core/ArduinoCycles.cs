using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// One cycle the Arduino Mega's sketch logged: the address, the byte on the data bus, whether it was a read, and how many
/// rising edges of the clock the sketch missed between the cycle read before and this one, busy reading that one.
/// </summary>
public readonly record struct LoggedCycle(int Address, int Data, bool IsRead, long Missed);

/// <summary>What <see cref="ArduinoCycles.Update"/> found in the reading.</summary>
public enum CycleUpdate
{
    /// <summary>The sketch logged some cycles, or none, since the last look, and the ring still holds them all.</summary>
    Continues,

    /// <summary>The sketch started again from nothing: nothing it logged before counts any more.</summary>
    Restarted,

    /// <summary>The sketch logged more cycles than its ring holds since the last look: the oldest are lost.</summary>
    Missed,
}

/// <summary>
/// Reads, in order, the cycles the Arduino Mega's sketch logs in the ring of its reading (<see cref="ArduinoMega.Reading"/>),
/// for the judges that follow the bus (<see cref="NopJudge"/>, <see cref="StackJudge"/>). It keeps how many it has read,
/// allocates nothing, and reads nothing but the reading it is handed.
/// </summary>
public sealed class ArduinoCycles
{
    private long _seen, _count, _missed;

    /// <summary>Whether cycles were lost from the ring, so the edges missed before the next one cannot be told.</summary>
    private bool _lost;

    /// <summary>Starts at the cycles logged so far: whatever the Arduino read before counts for nothing.</summary>
    public void Begin(ReadOnlySpan<double> reading)
    {
        _seen = _count = Count(reading);
        _missed = _count > 0 ? (long)reading[ArduinoMega.MissedOffset + Slot(_count - 1)] : 0;
        _lost = false;
    }

    /// <summary>
    /// Looks at the reading: how many cycles the sketch logged since the last look. When it logged more than its ring
    /// holds, only the last <see cref="ArduinoMega.RingLength"/> remain to be read.
    /// </summary>
    /// <param name="reading">The Arduino's reading.</param>
    /// <param name="missed">How many cycles it logged since the last look, when <see cref="CycleUpdate.Missed"/>; 0 otherwise.</param>
    public CycleUpdate Update(ReadOnlySpan<double> reading, out long missed)
    {
        missed = 0;
        var count = Count(reading);
        if (count < _seen)
        {
            Begin(reading);
            return CycleUpdate.Restarted;
        }

        _count = count;
        if (count - _seen > ArduinoMega.RingLength)
        {
            missed = count - _seen;
            _seen = count - ArduinoMega.RingLength;
            _lost = true;
            return CycleUpdate.Missed;
        }
        return CycleUpdate.Continues;
    }

    /// <summary>The next cycle the sketch logged that was not read yet, oldest first; <see langword="false"/> when there is none.</summary>
    public bool TryNext(ReadOnlySpan<double> reading, out LoggedCycle cycle)
    {
        if (_seen >= _count)
        {
            cycle = default;
            return false;
        }

        var slot = Slot(_seen);
        var missed = (long)reading[ArduinoMega.MissedOffset + slot];
        cycle = new LoggedCycle(
            (int)reading[ArduinoMega.AddressOffset + slot],
            (int)reading[ArduinoMega.DataOffset + slot],
            reading[ArduinoMega.ReadWriteOffset + slot] == 1,
            _lost ? 0 : missed - _missed);
        _missed = missed;
        _lost = false;
        _seen++;
        return true;
    }

    /// <summary>
    /// Says to a judge that the sketch missed edges before this cycle, when it did: the gap <paramref name="gapKey"/>, none
    /// expected and as many received.
    /// </summary>
    /// <returns>Whether it did: the judge then forgets what it was following.</returns>
    public static bool BreakIfTooFast(IJudgeContext context, in LoggedCycle cycle, string gapKey)
    {
        if (cycle.Missed <= 0) return false;
        context.Break(new Gap(gapKey, 0, cycle.Missed));
        return true;
    }

    private static int Slot(long cycle) => (int)(cycle % ArduinoMega.RingLength);

    private static long Count(ReadOnlySpan<double> reading) =>
        reading.Length > ArduinoMega.CountOffset ? (long)reading[ArduinoMega.CountOffset] : 0;
}
