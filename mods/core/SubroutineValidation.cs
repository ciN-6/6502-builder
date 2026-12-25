using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Subroutines validation, <c>core.subroutines</c>: it sends nothing and watches the processor call a subroutine and
/// return from it, through the Arduino Mega's bus monitor (<see cref="ArduinoMega"/>). A work unit is an <c>rts</c> that
/// reads back, at the same two addresses, the two bytes a <c>jsr</c> wrote there: the return address. A trial is 8 of
/// them, measured in work units per simulated second.
/// </summary>
public sealed class SubroutineValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.subroutines";

    /// <summary>How many work units make a trial: eight returns that read back what the call wrote.</summary>
    public const int Length = 8;

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.subroutines";

    /// <inheritdoc/>
    public string InterfacePart => ArduinoMega.Data.Id;

    /// <inheritdoc/>
    public int TrialLength => Length;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new SubroutineJudge();
}

/// <summary>
/// The judge of the Subroutines validation. It reads the cycles the Arduino Mega's sketch logs (A15–A0, D7–D0, R/W at each
/// rising edge of its pin 2), as the Arduino read them, and nothing else; <see cref="SubroutineRecognizer"/> finds the
/// <c>jsr</c> and the <c>rts</c> in them.
/// </summary>
/// <remarks>
/// <para>
/// The first <c>jsr</c> opens the trial. The judge keeps the last byte written at each address of page 1, by any write
/// (a <c>jsr</c>, but a <c>pha</c> or an interrupt as well, which change what the stack holds there). An <c>rts</c> reads
/// two bytes: when the judge knows what was last written at both addresses, the <c>rts</c> is a work unit if it reads
/// the same two bytes, and breaks the trial if not (the gap says the return address expected and the one read). An
/// <c>rts</c> on an address that nothing wrote is ignored: no work unit, no gap. Any depth of the stack counts.
/// </para>
/// <para>
/// A reset of the processor breaks nothing, the trial staying open: the judge only forgets what it knows of the stack, the
/// calls waiting, so a program of fewer calls than a trial can finish it after another reset. Cycles the Arduino logged
/// faster than they were read, or clock edges its sketch missed, break the trial and make the judge forget the stack too.
/// </para>
/// <para>
/// Accepted limit: without RAM, the 65C22 holds the last byte of the data bus, and the <c>rts</c> reads the same byte
/// twice. A <c>jsr</c> placed so that its return address has two equal bytes (<c>$8D8D</c>, for instance) reads back
/// what it wrote, and the judge counts it as right, which needs no RAM.
/// </para>
/// </remarks>
public sealed class SubroutineJudge : IJudge
{
    /// <summary>The gaps it keeps: what it compared.</summary>
    public const string AddressGap = "core.subroutines.gap.address", MissedGap = "core.subroutines.gap.missed",
        TooFastGap = "core.subroutines.gap.too-fast";

    private const int Page = 256;

    private readonly ArduinoCycles _cycles = new();
    private readonly SubroutineRecognizer _recognizer = new();
    private readonly int[] _written = new int[Page];
    private readonly bool[] _known = new bool[Page];
    private int _previousData;
    private bool _open;

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        _open = false;
        Forget();
        _cycles.Begin(context.Reading);
    }

    /// <inheritdoc/>
    public void Observe(IJudgeContext context)
    {
        var reading = context.Reading;
        switch (_cycles.Update(reading, out var missed))
        {
            case CycleUpdate.Restarted:
                // The Arduino started again from nothing: a new run of the sketch.
                Begin(context);
                return;
            case CycleUpdate.Missed:
                Break(context, new Gap(MissedGap, ArduinoMega.RingLength, missed));
                Forget();
                break;
        }

        while (_cycles.TryNext(reading, out var cycle))
        {
            if (ArduinoCycles.BreakIfTooFast(context, cycle, TooFastGap))
            {
                _open = false;
                Forget();
            }
            Cycle(context, cycle);
        }
    }

    private void Cycle(IJudgeContext context, in LoggedCycle cycle)
    {
        if (!cycle.IsRead && cycle.Address >> 8 == 1)
        {
            _written[cycle.Address & 0xFF] = cycle.Data;
            _known[cycle.Address & 0xFF] = true;
        }

        switch (_recognizer.Push(cycle.Address, cycle.Data, cycle.IsRead))
        {
            case BusEvent.Jsr:
                if (!_open)
                {
                    _open = true;
                    context.StartTrial();
                }
                break;

            case BusEvent.Rts when _open:
                // The last cycle read the high byte, the one before it the low byte.
                var low = _recognizer.StackAddress & 0xFF;
                var high = (low + 1) & 0xFF;
                if (!_known[low] || !_known[high])
                    break;
                if (_written[low] == _previousData && _written[high] == cycle.Data)
                    context.WorkUnit();
                else
                    Break(context, new Gap(AddressGap, (_written[high] << 8) | _written[low], (cycle.Data << 8) | _previousData));
                break;

            case BusEvent.Reset:
                Forget();
                break;
        }
        _previousData = cycle.Data;
    }

    private void Break(IJudgeContext context, in Gap gap)
    {
        _open = false;
        context.Break(gap);
    }

    private void Forget()
    {
        _recognizer.Clear();
        Array.Clear(_known);
    }
}
