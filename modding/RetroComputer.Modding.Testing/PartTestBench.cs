namespace RetroComputer.Modding.Testing;

/// <summary>
/// The part test bench: a small simulator of its own on which a test places parts, wires their pins to
/// the bench's nets, drives those nets, advances simulated time and reads the levels, with a fixed seed.
/// It is the bench modders get, and the one the game's own parts are tested on.
/// </summary>
/// <remarks>
/// <para>
/// It follows the contract's rules (<see cref="IChip"/>, <see cref="IChipContext"/>, <see cref="NetDrivers"/>)
/// without the engine. Every call that changes something settles the bench before it returns: nets
/// whose drivers changed take their new value and the parts wired to them get
/// <see cref="IChip.OnInputsChanged"/>, round after round, until nothing changes. A placed part is
/// powered on (<see cref="IChip.OnPowerOn"/>) and gets one such call at once, and another each time one
/// of its pins is wired. As in the engine, a net still changing after <see cref="MaxSettlingRounds"/>
/// rounds goes <see cref="NetValue.X"/>.
/// </para>
/// <para>
/// Placing and wiring allocate; driving, reading, advancing time and what parts do through their context
/// do not, as long as no more than <see cref="EventsReservedPerPart"/> events per placed part are pending
/// at once (past that the queue grows, which allocates). An exception a part throws comes out of the
/// bench call that ran it, and leaves the bench as it was at that moment.
/// </para>
/// </remarks>
public sealed class PartTestBench
{
    /// <summary>Rounds of settling after which a net that still changes goes <see cref="NetValue.X"/>.</summary>
    public const int MaxSettlingRounds = 1000;

    /// <summary>Room in the event queue reserved for each placed part, so that scheduling does not allocate.</summary>
    public const int EventsReservedPerPart = 64;

    private const int Unwired = -1;

    private readonly SeededRandom _random;
    private readonly List<PlacedPart> _parts = [];
    private readonly List<NetState> _nets = [];
    private readonly Queue<int> _partsToSettle = new();
    private readonly List<int> _dirtyNets = [];
    private readonly List<int> _changedNets = [];
    private readonly EventQueue _events = new();

    /// <summary>Starts an empty bench at time 0, its random source drawn from the seed.</summary>
    public PartTestBench(ulong seed)
    {
        _random = new SeededRandom(seed);
    }

    /// <summary>The simulated time, in nanoseconds.</summary>
    public long Now { get; private set; }

    /// <summary>Adds a net, driven by no one.</summary>
    public BenchNet AddNet()
    {
        _nets.Add(new NetState());
        _dirtyNets.EnsureCapacity(_nets.Count);
        _changedNets.EnsureCapacity(_nets.Count);
        return new BenchNet(_nets.Count - 1);
    }

    /// <summary>
    /// Places a part with its pins wired to nothing, powers it on (<see cref="IChip.OnPowerOn"/>: the bench
    /// does not model supplies, so a placed part is always powered) and settles it.
    /// </summary>
    public BenchPart Place(PartData data, IChip chip)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(chip);

        var part = new PlacedPart(this, _parts.Count, data, chip);
        _parts.Add(part);
        _partsToSettle.EnsureCapacity(_parts.Count);
        _events.EnsureCapacity(_parts.Count * EventsReservedPerPart);
        chip.OnPowerOn(part);
        QueueToSettle(part);
        Settle();
        return new BenchPart(part.Index);
    }

    /// <summary>Wires a pin, by its number, to a net, and settles.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    /// <exception cref="InvalidOperationException">The pin is already wired.</exception>
    public void Connect(BenchPart part, int pin, BenchNet net)
    {
        var placed = _parts[part.Index];
        placed.CheckPin(pin);
        var state = _nets[net.Index];
        if (placed.NetOfPin[pin - 1] != Unwired)
            throw new InvalidOperationException($"Pin {pin} of '{placed.Data.Id}' is already wired.");

        placed.NetOfPin[pin - 1] = net.Index;
        state.Pins.Add(new PinRef(placed.Index, pin));
        MarkDirty(net.Index);
        QueueToSettle(placed);
        Settle();
    }

    /// <summary>Wires a pin, by its name, to a net, and settles.</summary>
    /// <exception cref="ArgumentException">The part has no pin of that name, or several.</exception>
    /// <exception cref="InvalidOperationException">The pin is already wired.</exception>
    public void Connect(BenchPart part, string pinName, BenchNet net)
    {
        var data = _parts[part.Index].Data;
        var matches = data.Pins.Where(pin => pin.Name == pinName).ToList();
        if (matches.Count != 1)
        {
            throw new ArgumentException(
                matches.Count == 0
                    ? $"'{data.Id}' has no pin named '{pinName}'."
                    : $"'{data.Id}' has {matches.Count} pins named '{pinName}': wire them by number.",
                nameof(pinName));
        }

        Connect(part, matches[0].Number, net);
    }

    /// <summary>
    /// Drives a net from the bench, as one more driver beside the parts' pins: a strong or weak level, or
    /// <see cref="NetValue.Z"/> to release it. Settles.
    /// </summary>
    public void Drive(BenchNet net, NetValue value)
    {
        var state = _nets[net.Index];
        if (state.BenchDrive == value) return;

        state.BenchDrive = value;
        MarkDirty(net.Index);
        Settle();
    }

    /// <summary>The value of a net.</summary>
    public NetValue Read(BenchNet net) => _nets[net.Index].Value;

    /// <summary>
    /// Advances simulated time, delivering every event due up to <see cref="Now"/> plus
    /// <paramref name="nanoseconds"/>, in the order <see cref="IChipContext.Schedule"/> documents, and
    /// settling after each.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The time is negative.</exception>
    public void Advance(long nanoseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nanoseconds);

        var target = Now + nanoseconds;
        while (_events.TryDequeueDue(target, out var due))
        {
            Now = due.Time;
            var part = _parts[due.Part];
            part.Chip.OnScheduledEvent(part, due.EventId);
            Settle();
        }
        Now = target;
    }

    private void Settle()
    {
        var rounds = 0;
        while (true)
        {
            ResolveDirtyNets();
            if (_partsToSettle.Count == 0) return;

            if (++rounds > MaxSettlingRounds)
            {
                GiveUpOnChangingNets();
                return;
            }

            for (var count = _partsToSettle.Count; count > 0; count--)
            {
                var part = _parts[_partsToSettle.Dequeue()];
                part.QueuedToSettle = false;
                part.Chip.OnInputsChanged(part);
            }
        }
    }

    /// <summary>The nets that changed in the last round go X, and settling stops.</summary>
    private void GiveUpOnChangingNets()
    {
        for (var i = 0; i < _changedNets.Count; i++)
            _nets[_changedNets[i]].Value = NetValue.X;

        while (_partsToSettle.Count > 0)
            _parts[_partsToSettle.Dequeue()].QueuedToSettle = false;
    }

    private void ResolveDirtyNets()
    {
        _changedNets.Clear();
        for (var i = 0; i < _dirtyNets.Count; i++)
        {
            var state = _nets[_dirtyNets[i]];
            state.Dirty = false;

            var drivers = new NetDrivers();
            drivers.Add(state.BenchDrive);
            for (var p = 0; p < state.Pins.Count; p++)
            {
                var pin = state.Pins[p];
                drivers.Add(_parts[pin.Part].Drives[pin.Pin - 1]);
            }

            var value = drivers.Value;
            if (value == state.Value) continue;

            state.Value = value;
            _changedNets.Add(_dirtyNets[i]);
            for (var p = 0; p < state.Pins.Count; p++)
                QueueToSettle(_parts[state.Pins[p].Part]);
        }
        _dirtyNets.Clear();
    }

    private void MarkDirty(int net)
    {
        var state = _nets[net];
        if (state.Dirty) return;
        state.Dirty = true;
        _dirtyNets.Add(net);
    }

    private void QueueToSettle(PlacedPart part)
    {
        if (part.QueuedToSettle) return;
        part.QueuedToSettle = true;
        _partsToSettle.Enqueue(part.Index);
    }

    private readonly record struct PinRef(int Part, int Pin);

    private sealed class NetState
    {
        public readonly List<PinRef> Pins = [];
        public NetValue BenchDrive;
        public NetValue Value;
        public bool Dirty;
    }

    /// <summary>A placed part, and the context it is handed: one per part, made when it is placed.</summary>
    private sealed class PlacedPart : IChipContext
    {
        private readonly PartTestBench _bench;

        public PlacedPart(PartTestBench bench, int index, PartData data, IChip chip)
        {
            _bench = bench;
            Index = index;
            Data = data;
            Chip = chip;
            Drives = new NetValue[data.Pins.Count];
            NetOfPin = new int[data.Pins.Count];
            Array.Fill(NetOfPin, Unwired);
        }

        public int Index { get; }
        public PartData Data { get; }
        public IChip Chip { get; }
        public NetValue[] Drives { get; }
        public int[] NetOfPin { get; }
        public bool QueuedToSettle { get; set; }

        public long Now => _bench.Now;

        public SeededRandom Random => _bench._random;

        public NetValue Read(int pin)
        {
            CheckPin(pin);
            var net = NetOfPin[pin - 1];
            return net == Unwired ? NetValue.Z : _bench._nets[net].Value;
        }

        public void Drive(int pin, NetValue value)
        {
            CheckPin(pin);
            if (Drives[pin - 1] == value) return;

            Drives[pin - 1] = value;
            var net = NetOfPin[pin - 1];
            if (net != Unwired)
                _bench.MarkDirty(net);
        }

        public void Schedule(long delayNanoseconds, int eventId)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(delayNanoseconds);
            _bench._events.Enqueue(_bench.Now + delayNanoseconds, Index, eventId);
        }

        public void CheckPin(int pin)
        {
            if ((uint)(pin - 1) >= (uint)Drives.Length)
                ThrowNoSuchPin(pin);
        }

        private void ThrowNoSuchPin(int pin) =>
            throw new ArgumentOutOfRangeException(nameof(pin), pin, $"'{Data.Id}' has pins 1 to {Drives.Length}.");
    }
}
