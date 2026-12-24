using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// A judge's context fed cycles written by hand into a reading laid out as the Arduino Mega's, one rising edge of the
/// clock after another. It keeps what the judge said, in order.
/// </summary>
internal sealed class ArduinoBus : IJudgeContext
{
    private readonly double[] _reading = new double[ArduinoMega.Reading.Size];
    private readonly IJudge _judge;

    public ArduinoBus(IJudge judge)
    {
        _judge = judge;
        _judge.Begin(this);
    }

    /// <summary>What the judge said: <c>start</c>, <c>unit</c>, or <c>break</c> with the gap's key, expected and received.</summary>
    public List<string> Said { get; } = [];

    public long Now { get; private set; }

    public ReadOnlySpan<double> Reading => _reading;

    public NetValue Read(int pin) => NetValue.Z;

    private long _missed;

    /// <summary>The sketch misses <paramref name="cycles"/> rising edges, busy reading the one before.</summary>
    public void Miss(long cycles) => _missed += cycles;

    public void StartTrial() => Said.Add("start");

    public void WorkUnit() => Said.Add("unit");

    public void Break(in Gap gap) => Said.Add($"break {gap.Key} {gap.Expected} {gap.Received}");

    /// <summary>The Arduino logs one cycle, and the judge is called, unless <paramref name="observe"/> says the judge was busy elsewhere.</summary>
    public void Cycle(int address, int data, int readWrite, bool observe = true)
    {
        var count = (long)_reading[ArduinoMega.CountOffset];
        var slot = (int)(count % ArduinoMega.RingLength);
        _reading[ArduinoMega.AddressOffset + slot] = address;
        _reading[ArduinoMega.DataOffset + slot] = data;
        _reading[ArduinoMega.ReadWriteOffset + slot] = readWrite;
        _reading[ArduinoMega.MissedOffset + slot] = _missed;
        _reading[ArduinoMega.CountOffset] = count + 1;
        Now += 100_000_000;
        if (observe)
            _judge.Observe(this);
    }

    public void Cycles(IEnumerable<(int Address, int Data, int ReadWrite)> cycles, bool observeEach = true)
    {
        foreach (var (address, data, readWrite) in cycles)
            Cycle(address, data, readWrite, observeEach);
        if (!observeEach)
            _judge.Observe(this);
    }

    /// <summary>The Arduino starts again from nothing: a new run of its sketch.</summary>
    public void PowerCycle()
    {
        Array.Clear(_reading);
        _missed = 0;
        _judge.Begin(this);
    }
}
