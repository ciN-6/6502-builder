using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Stack validation, <c>core.stack</c>: it sends nothing and watches the processor call a subroutine and return from
/// it, through the Arduino Mega's bus monitor (<see cref="ArduinoMega"/>), with no RAM on the build. A trial is a
/// <c>jsr</c> that writes its return address at <c>$01FF</c> and <c>$01FE</c>, then the <c>rts</c> that reads those two
/// addresses: two work units, measured in work units per simulated second.
/// </summary>
public sealed class StackValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.stack";

    /// <summary>How many work units make a trial: the <c>jsr</c> and its <c>rts</c>.</summary>
    public const int Length = 2;

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.stack";

    /// <inheritdoc/>
    public string InterfacePart => ArduinoMega.Data.Id;

    /// <inheritdoc/>
    public int TrialLength => Length;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new StackJudge();
}

/// <summary>
/// The judge of the Stack validation. It reads the cycles the Arduino Mega's sketch logs (A15–A0, D7–D0, R/W at each
/// rising edge of its pin 2), as the Arduino read them, and nothing else; <see cref="SubroutineRecognizer"/> finds the
/// <c>jsr</c> and the <c>rts</c> in them.
/// </summary>
/// <remarks>
/// <para>
/// A <c>jsr</c> that writes its return address at <c>$01FF</c> and <c>$01FE</c> opens the trial and is its first work
/// unit; the <c>rts</c> that reads those two addresses is the second, whatever bytes it reads there. Meanwhile, a call
/// that writes elsewhere (a nested one) or an <c>rts</c> that reads elsewhere is ignored.
/// </para>
/// <para>
/// With no call waiting, a <c>jsr</c> that writes elsewhere breaks the trial: the stack pointer was not <c>$FF</c>. A
/// new <c>jsr</c> at <c>$01FF</c>, or a reset, while a call waits for its <c>rts</c> breaks the trial too, and the first
/// starts it again, the contract not letting a trial start over by itself. Cycles the Arduino logged faster than they
/// could be read, or clock edges its sketch missed, break it as well, and the judge forgets the call. Interrupts, <c>brk</c>, <c>pha</c> and <c>pla</c>
/// are never taken for a call or a return.
/// </para>
/// </remarks>
public sealed class StackJudge : IJudge
{
    /// <summary>Where the first call writes its return address: the high byte, with the low one at the address below.</summary>
    public const int CallAddress = 0x01FF;

    /// <summary>The gaps it keeps: what it compared.</summary>
    public const string AddressGap = "core.stack.gap.address", UnreturnedGap = "core.stack.gap.unreturned",
        MissedGap = "core.stack.gap.missed", TooFastGap = "core.stack.gap.too-fast";

    private readonly ArduinoCycles _cycles = new();
    private readonly SubroutineRecognizer _recognizer = new();
    private bool _waiting;

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        _waiting = false;
        _recognizer.Clear();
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
                context.Break(new Gap(MissedGap, ArduinoMega.RingLength, missed));
                _waiting = false;
                _recognizer.Clear();
                break;
        }

        while (_cycles.TryNext(reading, out var cycle))
        {
            if (cycle.Missed > 0)
            {
                context.Break(new Gap(TooFastGap, 0, cycle.Missed));
                _waiting = false;
                _recognizer.Clear();
            }
            Cycle(context, cycle);
        }
    }

    private void Cycle(IJudgeContext context, in LoggedCycle cycle)
    {
        switch (_recognizer.Push(cycle.Address, cycle.Data, cycle.IsRead))
        {
            case BusEvent.Jsr when _recognizer.StackAddress == CallAddress:
                if (_waiting)
                    context.Break(new Gap(UnreturnedGap, CallAddress, 0));
                context.StartTrial();
                context.WorkUnit();
                _waiting = true;
                break;

            case BusEvent.Jsr when !_waiting:
                context.Break(new Gap(AddressGap, CallAddress, _recognizer.StackAddress));
                break;

            case BusEvent.Rts when _waiting && _recognizer.StackAddress == CallAddress - 1:
                _waiting = false;
                context.WorkUnit();
                break;

            case BusEvent.Reset when _waiting:
                _waiting = false;
                context.Break(new Gap(UnreturnedGap, CallAddress, 0));
                break;
        }
    }
}
