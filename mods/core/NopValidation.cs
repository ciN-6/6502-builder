using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The NOP validation, <c>core.nop</c>, carried by <em>Bus monitor</em>: it sends nothing and watches the processor run
/// NOPs from a data bus hard-wired to <c>$EA</c>, through the Arduino Mega's bus monitor (<see cref="ArduinoMega"/>). A
/// streak is <see cref="Length"/> NOPs after a reset; its metric is work units per simulated second.
/// </summary>
public sealed class NopValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.nop";

    /// <summary>How many NOPs make a streak.</summary>
    public const int Length = 16;

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.nop";

    /// <inheritdoc/>
    public string InterfacePart => ArduinoMega.Data.Id;

    /// <inheritdoc/>
    public int StreakLength => Length;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new NopJudge();
}

/// <summary>
/// The judge of the NOP validation. It reads the cycles the Arduino Mega's sketch logs at each rising edge of its pin 2
/// (A15–A0, D7–D0, R/W), as the Arduino read them, and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// A streak starts with a reset sequence: a read of <c>$FFFC</c>, then of <c>$FFFD</c>, then a read at the address
/// those two bytes make, which is the first fetch. A work unit is one correct NOP: a fetch of <c>$EA</c> at cycle n,
/// any read at n + 1, and the next fetch at n + 2, one address further, also of <c>$EA</c>; every cycle a read.
/// </para>
/// <para>
/// A write, another byte where a NOP was expected, a fetch at another address, or cycles the Arduino logged faster
/// than they could be read, break the streak; it starts again only from another reset. Nothing counts before a reset.
/// </para>
/// </remarks>
public sealed class NopJudge : IJudge
{
    /// <summary>The opcode of NOP.</summary>
    public const int Nop = 0xEA;

    /// <summary>The gaps it keeps: what it compared.</summary>
    public const string ReadWriteGap = "core.nop.gap.read-write", AddressGap = "core.nop.gap.address",
        OpcodeGap = "core.nop.gap.opcode", MissedGap = "core.nop.gap.missed";

    private const int VectorLow = 0xFFFC, VectorHigh = 0xFFFD;

    private enum State
    {
        /// <summary>No streak: waiting for a read of $FFFC.</summary>
        WaitingForReset,

        /// <summary>The low byte of the vector was read.</summary>
        ReadVectorLow,

        /// <summary>Both bytes of the vector were read: the next cycle must fetch there.</summary>
        ReadVectorHigh,

        /// <summary>A NOP was fetched: the next cycle is its second.</summary>
        Fetched,

        /// <summary>A NOP's second cycle passed: the next cycle fetches the next NOP.</summary>
        SecondCycle,
    }

    private State _state;
    private long _seen;
    private int _vector;
    private int _fetch;

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        _state = State.WaitingForReset;
        _seen = Count(context);
    }

    /// <inheritdoc/>
    public void Observe(IJudgeContext context)
    {
        var count = Count(context);
        if (count < _seen)
        {
            // The Arduino started again from nothing: a new run of the sketch.
            Begin(context);
            return;
        }
        if (count - _seen > ArduinoMega.RingLength)
        {
            context.Break(new Gap(MissedGap, ArduinoMega.RingLength, count - _seen));
            _state = State.WaitingForReset;
            _seen = count - ArduinoMega.RingLength;
        }

        var reading = context.Reading;
        for (var cycle = _seen; cycle < count; cycle++)
        {
            var slot = (int)(cycle % ArduinoMega.RingLength);
            Cycle(context, (int)reading[ArduinoMega.AddressOffset + slot], (int)reading[ArduinoMega.DataOffset + slot],
                reading[ArduinoMega.ReadWriteOffset + slot] == 1);
        }
        _seen = count;
    }

    private static long Count(IJudgeContext context) =>
        context.Reading.Length > ArduinoMega.CountOffset ? (long)context.Reading[ArduinoMega.CountOffset] : 0;

    /// <summary>One cycle the Arduino logged, in order.</summary>
    private void Cycle(IJudgeContext context, int address, int data, bool read)
    {
        switch (_state)
        {
            case State.Fetched:
                if (!read)
                {
                    Break(context, new Gap(ReadWriteGap, 1, 0), address, data, read);
                    return;
                }
                _state = State.SecondCycle;
                return;

            case State.SecondCycle:
                var next = (_fetch + 1) & 0xFFFF;
                if (!read)
                    Break(context, new Gap(ReadWriteGap, 1, 0), address, data, read);
                else if (address != next)
                    Break(context, new Gap(AddressGap, next, address), address, data, read);
                else if (data != Nop)
                    Break(context, new Gap(OpcodeGap, Nop, data), address, data, read);
                else
                {
                    context.WorkUnit();
                    _fetch = address;
                    _state = State.Fetched;
                }
                return;

            case State.ReadVectorHigh:
                if (read && address == _vector)
                {
                    context.StartStreak();
                    if (data != Nop)
                    {
                        Break(context, new Gap(OpcodeGap, Nop, data), address, data, read);
                        return;
                    }
                    _fetch = address;
                    _state = State.Fetched;
                    return;
                }
                break;

            case State.ReadVectorLow:
                if (read && address == VectorHigh)
                {
                    _vector |= data << 8;
                    _state = State.ReadVectorHigh;
                    return;
                }
                break;
        }

        WaitForReset(address, data, read);
    }

    /// <summary>The streak breaks; the cycle that broke it may itself start a reset sequence.</summary>
    private void Break(IJudgeContext context, in Gap gap, int address, int data, bool read)
    {
        context.Break(gap);
        WaitForReset(address, data, read);
    }

    private void WaitForReset(int address, int data, bool read)
    {
        if (read && address == VectorLow)
        {
            _vector = data;
            _state = State.ReadVectorLow;
        }
        else
        {
            _state = State.WaitingForReset;
        }
    }
}
