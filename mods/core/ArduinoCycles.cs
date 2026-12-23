using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>One cycle the Arduino Mega's sketch logged: the address, the byte on the data bus and whether it was a read.</summary>
public readonly record struct LoggedCycle(int Address, int Data, bool IsRead);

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
    private long _seen, _count;

    /// <summary>Starts at the cycles logged so far: whatever the Arduino read before counts for nothing.</summary>
    public void Begin(ReadOnlySpan<double> reading) => _seen = _count = Count(reading);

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
            _seen = _count = count;
            return CycleUpdate.Restarted;
        }

        _count = count;
        if (count - _seen > ArduinoMega.RingLength)
        {
            missed = count - _seen;
            _seen = count - ArduinoMega.RingLength;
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

        var slot = (int)(_seen % ArduinoMega.RingLength);
        cycle = new LoggedCycle(
            (int)reading[ArduinoMega.AddressOffset + slot],
            (int)reading[ArduinoMega.DataOffset + slot],
            reading[ArduinoMega.ReadWriteOffset + slot] == 1);
        _seen++;
        return true;
    }

    private static long Count(ReadOnlySpan<double> reading) =>
        reading.Length > ArduinoMega.CountOffset ? (long)reading[ArduinoMega.CountOffset] : 0;
}
