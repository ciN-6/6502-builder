namespace RetroComputer.Modding.Testing.Tests;

/// <summary>Small parts written for the tests, the way a modder would write theirs.</summary>
internal static class TestParts
{
    public static readonly PartData InverterData = new(
        "test.inverter",
        "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "Y", PinKind.PushPull)],
        new ModulePackage(2),
        new Money(10));

    public static readonly PartData FlipFlopData = new(
        "test.flip-flop",
        "test.part.flip-flop",
        [new(1, "D", PinKind.Input), new(2, "CLK", PinKind.Input), new(3, "Q", PinKind.PushPull)],
        new ModulePackage(3),
        new Money(20));

    public static readonly PartData TieData = new(
        "test.tie",
        "test.part.tie",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1),
        new Money(1));

    public static readonly PartData TriggerData = new(
        "test.trigger",
        "test.part.trigger",
        [new(1, "GO", PinKind.Input)],
        new ModulePackage(1),
        new Money(1));
}

/// <summary>Drives Y with the opposite of A, at once; X when A has no level.</summary>
internal sealed class Inverter : IChip
{
    public int InputsChangedCalls { get; private set; }

    public void OnInputsChanged(IChipContext context)
    {
        InputsChangedCalls++;
        var a = context.Read(1);
        context.Drive(2, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>On a rising edge of CLK, latches D and drives it on Q after <see cref="DelayNs"/>.</summary>
internal sealed class FlipFlop : IChip
{
    public const long DelayNs = 10;

    private bool _clockWasHigh;
    private NetValue _latched;

    public void OnInputsChanged(IChipContext context)
    {
        var clockIsHigh = context.Read(2).IsHigh();
        if (clockIsHigh && !_clockWasHigh)
        {
            var d = context.Read(1);
            _latched = d.IsHigh() ? NetValue.Strong1 : d.IsLow() ? NetValue.Strong0 : NetValue.X;
            context.Schedule(DelayNs, 0);
        }
        _clockWasHigh = clockIsHigh;
    }

    public void OnScheduledEvent(IChipContext context, int eventId) => context.Drive(3, _latched);
}

/// <summary>Drives OUT with a fixed value.</summary>
internal sealed class Tie(NetValue value) : IChip
{
    public void OnInputsChanged(IChipContext context) => context.Drive(1, value);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>When GO rises, schedules one event per entry of its plan and logs each event as it arrives.</summary>
internal sealed class Trigger((long DelayNs, int EventId)[] plan, List<(long Time, int EventId)> log) : IChip
{
    private bool _wasHigh;

    public void OnInputsChanged(IChipContext context)
    {
        var isHigh = context.Read(1).IsHigh();
        if (isHigh && !_wasHigh)
        {
            foreach (var (delay, id) in plan)
                context.Schedule(delay, id);
        }
        _wasHigh = isHigh;
    }

    public void OnScheduledEvent(IChipContext context, int eventId) => log.Add((context.Now, eventId));
}

/// <summary>Draws from the seeded source on each placement call and each event, then schedules the next event.</summary>
internal sealed class Dice(List<ulong> draws) : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        if (draws.Count == 0)
            Roll(context);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) => Roll(context);

    private void Roll(IChipContext context)
    {
        draws.Add(context.Random.NextUInt64());
        context.Schedule(1, 0);
    }
}
