using RetroComputer.Modding;

namespace RetroComputer.Simulation;

/// <summary>
/// A part as the engine runs it, and the context its chip is handed: one per part, made when the part is
/// first compiled and kept, with its drives, for as long as the part stays in place.
/// </summary>
internal sealed class PartSlot : IChipContext
{
    private const int Unwired = -1;

    private readonly SimulationEngine _engine;

    public PartSlot(SimulationEngine engine, CircuitPart part)
    {
        _engine = engine;
        Id = part.Id;
        Data = part.Data;
        Chip = part.Chip;
        Drives = new NetValue[part.Data.Pins.Count];
        NetOfPin = new int[part.Data.Pins.Count];
        Array.Fill(NetOfPin, Unwired);
    }

    public int Id { get; }
    public PartData Data { get; }
    public IChip? Chip { get; }

    /// <summary>What the part drives on each pin; pin <c>n</c> at index <c>n − 1</c>.</summary>
    public NetValue[] Drives { get; }

    /// <summary>The net of each pin, or −1 for a pin on no net; pin <c>n</c> at index <c>n − 1</c>.</summary>
    public int[] NetOfPin { get; private set; }

    /// <summary>Bumped when the part leaves the circuit, so that its pending events are dropped.</summary>
    public int Generation { get; set; }

    public bool QueuedToSettle { get; set; }

    /// <summary>Wires the pins to the nets of a new compilation.</summary>
    public void Rewire(int[] netOfPin) => NetOfPin = netOfPin;

    public long Now => _engine.Now;

    public SeededRandom Random => _engine.Random;

    public NetValue Read(int pin)
    {
        CheckPin(pin);
        var net = NetOfPin[pin - 1];
        return net == Unwired ? NetValue.Z : _engine.ValueOfNet(net);
    }

    public void Drive(int pin, NetValue value)
    {
        CheckPin(pin);
        if (Drives[pin - 1] == value) return;

        Drives[pin - 1] = value;
        var net = NetOfPin[pin - 1];
        if (net != Unwired)
            _engine.MarkDirty(net);
    }

    public void Schedule(long delayNanoseconds, int eventId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(delayNanoseconds);
        _engine.Schedule(this, delayNanoseconds, eventId);
    }

    private void CheckPin(int pin)
    {
        if ((uint)(pin - 1) >= (uint)Drives.Length)
            ThrowNoSuchPin(pin);
    }

    private void ThrowNoSuchPin(int pin) =>
        throw new ArgumentOutOfRangeException(nameof(pin), pin, $"'{Data.Id}' has pins 1 to {Drives.Length}.");
}
