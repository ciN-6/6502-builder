using System.Collections.Immutable;
using System.Linq;
using RetroComputer.Modding;

namespace RetroComputer.Simulation;

/// <summary>
/// The engine: runs a compiled circuit in simulated nanoseconds. Sources schedule their edges; after each
/// event, combinational logic settles with no delay through a worklist of the chips one of whose nets
/// changed. A net's value follows <see cref="NetDrivers"/>: the strongest drivers win.
/// </summary>
/// <remarks>
/// <para>
/// The engine owns only what exists while the power is on: net values, chip state, simulated time
/// (ADR-0007). The rules layer hands it a <see cref="Circuit"/> with <see cref="Load"/> at power-on and
/// again at each change to the build, even while it runs; chips that stay in place keep their state.
/// </para>
/// <para>
/// <see cref="Load"/> allocates; <see cref="Advance"/>, <see cref="Read(int)"/> and what chips do through
/// their context do not, as long as no more than <see cref="EventsReservedPerPart"/> events per part are
/// pending at once.
/// </para>
/// </remarks>
public sealed class SimulationEngine
{
    /// <summary>Rounds of settling after which a net that still changes goes <see cref="NetValue.X"/>.</summary>
    public const int MaxSettlingRounds = 1000;

    /// <summary>How long a pin or a held hole group stays free of conflict before a short circuit it enters is reported again: a game value.</summary>
    public const long ShortCircuitQuietNanoseconds = 100_000_000;

    /// <summary>Room in the event queue reserved for each part, so that scheduling does not allocate.</summary>
    public const int EventsReservedPerPart = 64;

    private readonly EventQueue _events = new();
    private readonly Dictionary<int, PartSlot> _slotById = [];

    private CompiledCircuit? _circuit;
    private PartSlot[] _slots = [];
    private NetValue[] _netValues = [];
    private NetDrivers[] _own = [];

    /// <summary>
    /// How many pins of each net drive each value, at <c>net × <see cref="Values"/> + value</c>, and which values any does,
    /// one bit each: kept as the parts drive (<see cref="DriveChanged"/>), so that a net's drivers are known without
    /// walking its pins. Counted again at each compilation.
    /// </summary>
    private int[] _driveCounts = [];
    private byte[] _driven = [];

    /// <summary>The parts on each net, each once, in the order of its pins; and those of them that read it in volts.</summary>
    private NetParts _parts = NetParts.None(), _voltReaders = NetParts.None();
    private NetLinks? _links;

    /// <summary>The analog nets, and what they need; <see langword="null"/> when the circuit has none.</summary>
    private AnalogNets? _analog;
    private NetSources[] _outputs = [];
    private double[] _netVolts = [];
    private bool[] _netSolved = [];

    /// <summary>The elements that may burn out, whose current is followed, and which of them touch each net.</summary>
    private (PartSlot Part, int Element)[] _limited = [];
    private int[] _netLimitStart = [];
    private int[] _netLimits = [];
    private bool[] _limitDirty = [];
    private int[] _dirtyLimits = [];
    private int _dirtyLimitCount;

    /// <summary>When the next of them burns out, if nothing changes until then.</summary>
    private long _nextBurn = ElementOverload.Never;

    /// <summary>The chips that heat, and when the next of them burns out, if nothing changes until then.</summary>
    private PartSlot[] _heated = [];
    private long _nextHeat = ChipHeat.Never;
    private bool _heatMoved;

    /// <summary>The supplies of the circuit, and when the next of them burns out, if nothing changes until then.</summary>
    private PartSlot[] _supplies = [];
    private long _nextSupplyBurn = ElementOverload.Never;

    /// <summary>The probes of the circuit's instruments, which are told of the voltage at their tips.</summary>
    private ProbeLine[] _probes = [];

    /// <summary>The chips whose ground jumped, waiting for their pulses, a spare to swap with, and those the probes are to hear of.</summary>
    private PartSlot[] _struck = [];
    private PartSlot[] _striking = [];
    private Ringing[] _ringings = [];
    private Ringing[] _rung = [];
    private int[] _ringingStart = [];
    private int _rungCount;
    private PartSlot[] _bounced = [];
    private int _struckCount;
    private int _bouncedCount;

    private bool[] _netShorted = [];

    /// <summary>When the last short of each held hole group ended, by its place in <see cref="CompiledCircuit.NetHeldPart"/>, as <see cref="PartSlot.ConflictEnded"/> for a pin.</summary>
    private long[] _heldConflictEnded = [];
    private long[] _netAtOneSince = [];
    private long[] _netTimeAtOne = [];
    private bool[] _netDirty = [];
    private int[] _dirtyNets = [];
    private int _dirtyCount;
    private int[] _changedNets = [];
    private int _changedCount;
    private PartSlot[] _settleQueue = [];
    private int _settleHead;
    private int _settleCount;
    private SimulationReport[] _reports = new SimulationReport[64];
    private int _reportCount;

    /// <summary>The part whose chip is being called, to name it if it throws.</summary>
    private PartSlot? _calling;

    /// <summary>Starts an engine with nothing to run at time 0, its random source drawn from the seed.</summary>
    public SimulationEngine(ulong seed)
    {
        Random = new SeededRandom(seed);
    }

    /// <summary>The simulated time, in nanoseconds since power-on.</summary>
    public long Now { get; private set; }

    /// <summary>How many scheduled events have been delivered since power-on.</summary>
    public long EventCount { get; private set; }

    internal SeededRandom Random { get; }

    /// <summary>
    /// What happened since the reports were last cleared, in order: short circuits as they start (a flickering one once), elements
    /// as they burn out, a part's exception. The caller reads them after each call and clears them.
    /// </summary>
    public ReadOnlySpan<SimulationReport> Reports => _reports.AsSpan(0, _reportCount);

    /// <summary>
    /// Whether a part threw: the engine stopped cleanly at that moment, as <see cref="Fault"/> says, and
    /// runs no further. The same seed replays it.
    /// </summary>
    public bool IsStopped => Fault is not null;

    /// <summary>The exception that stopped the engine and the part that threw it, or <see langword="null"/>.</summary>
    public PartFault? Fault { get; private set; }

    /// <summary>Forgets the reports read.</summary>
    public void ClearReports()
    {
        Array.Clear(_reports, 0, _reportCount);
        _reportCount = 0;
    }

    /// <summary>
    /// Compiles the circuit into nets and runs it from now on, then settles. A part with the same id and
    /// the same chip instance as in the previous circuit stays in place: it keeps its state, its drives
    /// and its pending events, and hears about its nets only if their values changed. A new part's chip is
    /// called at once; a part no longer in the circuit is dropped with its events.
    /// </summary>
    /// <remarks>A part that throws stops the engine (<see cref="IsStopped"/>); the exception does not come out of the call.</remarks>
    /// <exception cref="ArgumentException">The circuit names a part, a pin or a hole that does not exist.</exception>
    /// <exception cref="InvalidOperationException">The engine stopped; power on again with a new one.</exception>
    public void Load(Circuit circuit)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        if (IsStopped)
            throw new InvalidOperationException("The engine stopped on a part's exception; power on again with a new engine.");
        var compiled = new CompiledCircuit(circuit);

        // What each pin of a part staying in place saw, to tell it only about the nets that change.
        var seenBefore = new List<(PartSlot Slot, NetValue[] Seen, double[] Volts)>();
        var shortedBefore = new List<(PartSlot Slot, int Pin)>();
        var kept = new HashSet<PartSlot>(ReferenceEqualityComparer.Instance);
        var slots = new PartSlot[circuit.Parts.Count];
        var newSlots = new List<PartSlot>();
        for (var p = 0; p < slots.Length; p++)
        {
            var part = circuit.Parts[p];
            if (_slotById.TryGetValue(part.Id, out var slot) && StaysInPlace(slot, part))
            {
                var seen = new NetValue[slot.NetOfPin.Length];
                var volts = new double[seen.Length];
                for (var pin = 0; pin < seen.Length; pin++)
                {
                    var net = slot.NetOfPin[pin];
                    seen[pin] = net < 0 ? NetValue.Z : _netValues[net];
                    volts[pin] = net < 0 ? 0 : VoltageOfNet(net);
                    if (net >= 0 && _netShorted[net])
                        shortedBefore.Add((slot, pin));
                }
                seenBefore.Add((slot, seen, volts));
                foreach (var element in part.BurntElements ?? [])
                    slot.Burnt[element] = true;
                if (part.Burnt && !slot.WholeBurnt)
                {
                    if (slot.Supply is not null)
                        slot.BurnSupply();
                    else
                        slot.BurnWhole();
                }
                slot.RaiseDamage(Math.Min(part.Damage, ChipDamage.Steps), tell: false);
                kept.Add(slot);
                slots[p] = slot;
            }
            else
            {
                // A part with no chip has nothing to keep but its elements' overload.
                slots[p] = new PartSlot(this, part);
                if (slot is not null && part.Chip is null && slot.Chip is null && ReferenceEquals(slot.Data, part.Data))
                    slots[p].TakeOverloadsOf(slot);
                newSlots.Add(slots[p]);
            }
            slots[p].Rewire(compiled.NetOfPin[p]);
            slots[p].PieceOfPin = compiled.PiecesOfMetalOf(circuit, p);
        }

        // A short between hole groups held at a level has no pin to remember it by: name it by a hole.
        var heldShortedBefore = new List<(int PartId, string Hole)>();
        var heldEndedBefore = new Dictionary<(int PartId, string Hole), long>();
        if (_circuit is { } before)
        {
            for (var net = 0; net < before.NetCount; net++)
            {
                for (var h = before.NetHeldStart[net]; h < before.NetHeldStart[net + 1]; h++)
                {
                    var held = (_slots[before.NetHeldPart[h]].Id, before.NetHeldHole[h]);
                    if (_netShorted[net])
                        heldShortedBefore.Add(held);
                    // As a pin's, the conflict ends here; it starts again if the new circuit still has it.
                    heldEndedBefore[held] = _netShorted[net] ? Now : _heldConflictEnded[h];
                }
            }
        }

        foreach (var old in _slots)
        {
            if (kept.Contains(old)) continue;
            old.Generation++;
            old.Detached = true;
        }

        // Each conflict ends and starts again where the new circuit still has it: a pin may have moved to another net.
        foreach (var slot in slots)
        {
            for (var pin = 0; pin < slot.Conflicting.Length; pin++)
                slot.SetConflict(pin, false, Now);
        }

        _circuit = compiled;
        _slots = slots;
        _slotById.Clear();
        foreach (var slot in slots)
            _slotById.Add(slot.Id, slot);
        _heated = Array.FindAll(slots, slot => slot.CanHeat);
        _heatMoved = true;
        _supplies = Array.FindAll(slots, slot => slot.Supply is not null);
        FindSuppliesHolds(compiled);
        FindNextSupplyBurn();

        var netCount = compiled.NetCount;
        _netValues = new NetValue[netCount];
        _netShorted = new bool[netCount];
        _heldConflictEnded = new long[compiled.NetHeldPart.Length];
        for (var h = 0; h < _heldConflictEnded.Length; h++)
        {
            _heldConflictEnded[h] = heldEndedBefore.GetValueOrDefault(
                (slots[compiled.NetHeldPart[h]].Id, compiled.NetHeldHole[h]), -ShortCircuitQuietNanoseconds);
        }
        _netAtOneSince = new long[netCount];
        _netTimeAtOne = new long[netCount];
        _netDirty = new bool[netCount];
        _dirtyNets = new int[netCount];
        _dirtyCount = 0;
        _changedNets = new int[netCount];
        _changedCount = 0;
        _settleQueue = new PartSlot[slots.Length];
        _settleHead = 0;
        _settleCount = 0;
        _events.EnsureCapacity(slots.Length * EventsReservedPerPart);
        _own = new NetDrivers[netCount];
        CountDrives(compiled, slots);
        _parts = NetParts.Of(compiled, slots, static (_, _) => true);
        _voltReaders = NetParts.Of(compiled, slots, static (slot, pin) => slot.ReadsVolts[pin]);
        _links = LinksOf(compiled, slots);
        _analog = AnalogNetsOf(compiled, slots, _links);
        _outputs = new NetSources[_analog is null ? 0 : netCount];
        _netVolts = new double[_outputs.Length];
        _netSolved = new bool[_outputs.Length];
        FollowLimits();

        // A short that lasts through the recompilation is not reported again.
        foreach (var (slot, pin) in shortedBefore)
        {
            if (slot.NetOfPin[pin] >= 0)
                _netShorted[slot.NetOfPin[pin]] = true;
        }
        foreach (var (partId, hole) in heldShortedBefore)
        {
            if (compiled.TryNetOfHole(partId, hole, out var net))
                _netShorted[net] = true;
        }
        for (var net = 0; net < netCount; net++)
            _own[net] = OwnDrivers(net);
        if (_analog is not null)
        {
            for (var net = 0; net < netCount; net++)
                MarkDirty(net);
            SolveDirtyAnalogNets(_analog);
            _dirtyCount = 0;
            Array.Clear(_netDirty);
        }
        for (var net = 0; net < netCount; net++)
        {
            _netValues[net] = Resolve(net);
            _netAtOneSince[net] = Now;
            if (_analog is not null)
                _netVolts[net] = WorkedOutVolts(_analog, net, _netValues[net]);
        }
        foreach (var slot in slots)
            slot.RestartVisualSums();
        _probes = ProbesOf(circuit, compiled, slots);
        FindBounces(circuit, compiled, slots);
        FindRingings(compiled, slots);

        foreach (var (slot, seen, volts) in seenBefore)
        {
            for (var pin = 0; pin < seen.Length; pin++)
            {
                var now = slot.NetOfPin[pin] < 0 ? NetValue.Z : _netValues[slot.NetOfPin[pin]];
                if (now != seen[pin] || (slot.ReadsVolts[pin] && Math.Abs(slot.Voltage(pin + 1) - volts[pin]) > AnalogNets.VoltsTolerance))
                {
                    QueueToSettle(slot);
                    break;
                }
            }
        }
        foreach (var slot in newSlots)
            QueueToSettle(slot);

        try
        {
            Settle();
        }
        catch (Exception exception) when (_calling is not null)
        {
            Stop(exception);
        }
    }

    /// <summary>
    /// Advances simulated time, delivering every event due up to <see cref="Now"/> plus
    /// <paramref name="nanoseconds"/> in the order <see cref="IChipContext.Schedule"/> documents, and
    /// settling after each.
    /// </summary>
    /// <remarks>
    /// A part that throws stops the engine at that moment (<see cref="IsStopped"/>); the exception does
    /// not come out of the call. A stopped engine does not advance.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The time is negative.</exception>
    public void Advance(long nanoseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nanoseconds);
        if (IsStopped) return;

        var target = Now + nanoseconds;
        try
        {
            while (true)
            {
                // The current was constant until now: what burns out at an instant burns before the events due at it.
                var nextBurn = Math.Min(Math.Min(_nextBurn, _nextHeat), _nextSupplyBurn);
                if (nextBurn <= target && !_events.HasDueBefore(nextBurn))
                {
                    Now = nextBurn;
                    if (_nextBurn <= Now)
                        BurnOutDue();
                    if (_nextSupplyBurn <= Now)
                        BurnSuppliesDue();
                    if (_nextHeat <= Now)
                    {
                        DamageDue();
                        BurnOneChip();
                    }
                    Settle();
                    continue;
                }
                if (!_events.TryDequeueDue(target, out var due)) break;

                Now = due.Time;
                var part = due.Part;
                if (due.Generation != part.Generation) continue;

                EventCount++;
                _calling = part;
                part.Chip!.OnScheduledEvent(part, due.EventId);
                part.Observer?.Observe(part);
                _calling = null;
                CountRises(part);
                Settle();
            }
            Now = target;
        }
        catch (Exception exception) when (_calling is not null)
        {
            Stop(exception);
        }
    }

    /// <summary>
    /// An instrument's reading, as its chip last wrote it (<see cref="IChipContext.Reading"/>); empty for a part with
    /// no reading, or no part with that id in the circuit. Valid until the engine runs again.
    /// </summary>
    public ReadOnlySpan<double> ReadingOf(int partId) =>
        _slotById.TryGetValue(partId, out var slot) ? slot.Reading : ReadOnlySpan<double>.Empty;

    /// <summary>
    /// A part's visual value, as its chip last set it (<see cref="IChipContext.SetVisual"/>); 0 for a channel never set,
    /// or no part with that id in the circuit.
    /// </summary>
    /// <param name="partId">The part's id in the build.</param>
    /// <param name="channel">The channel's index, in the order the part's data declares them.</param>
    /// <exception cref="IndexOutOfRangeException">The part has no such visual channel.</exception>
    public double Visual(int partId, int channel) =>
        _slotById.TryGetValue(partId, out var slot) ? slot.Visual(channel) : 0;

    /// <summary>
    /// A part's visual value summed over simulated time since the circuit was last loaded, in value × nanoseconds; 0 for
    /// no part with that id in the circuit. The rules layer takes differences of it, as of <see cref="TimeAtOne"/>, to
    /// give the view each visual value averaged between two snapshots.
    /// </summary>
    /// <exception cref="IndexOutOfRangeException">The part has no such visual channel.</exception>
    public double VisualSum(int partId, int channel) =>
        _slotById.TryGetValue(partId, out var slot) ? slot.VisualSum(channel) : 0;

    /// <summary>
    /// Watches a part of the circuit loaded last for a validation: the observer is called after each call to the part's
    /// chip (<see cref="IChip.OnInputsChanged"/>, <see cref="IChip.OnScheduledEvent"/>,
    /// <see cref="IChip.OnControlChanged"/>) and, for a part with no chip, each time one of its nets changes. It replaces
    /// the part's observer, if any, and stays while the part stays in place. An exception it throws is the part's: it
    /// stops the engine. Allocates nothing.
    /// </summary>
    /// <param name="partId">The part's id in the build.</param>
    /// <param name="observer">What watches it; <see langword="null"/> for nothing.</param>
    /// <returns>What the observer sees of the part, to read it at once; <see langword="null"/> if no part has that id.</returns>
    public IObservedPart? Observe(int partId, IPartObserver? observer)
    {
        if (!_slotById.TryGetValue(partId, out var slot)) return null;
        slot.Observer = observer;
        return slot;
    }

    /// <summary>Whether a pin of some copy of a part lies on a piece of metal: a copy with a chip only while it is powered on.</summary>
    internal bool PieceOfMetalHolds(int piece, string partId, int pin)
    {
        foreach (var slot in _slots)
        {
            if (slot.Data.Id == partId && (slot.IsOn || slot.Chip is null) && (uint)(pin - 1) < (uint)slot.PieceOfPin.Length && slot.PieceOfPin[pin - 1] == piece)
                return true;
        }
        return false;
    }

    /// <summary>Whether the circuit loaded last holds a part with this id.</summary>
    public bool HasPart(int partId) => _slotById.ContainsKey(partId);

    /// <summary>
    /// The player operated a control of a part: its new value is kept, the contacts it drives are made or broken
    /// (<see cref="ContactData"/>), and, while the part is powered on, its chip hears of it
    /// (<see cref="IChip.OnControlChanged"/>), then the circuit settles. No simulated time passes, and nothing is
    /// compiled again: the nets a contact joins act as one until it breaks, and every chip keeps its state.
    /// Setting the value it already has does nothing.
    /// </summary>
    /// <remarks>A part that throws stops the engine (<see cref="IsStopped"/>); the exception does not come out of the call.</remarks>
    /// <param name="partId">The part's id in the build.</param>
    /// <param name="control">The control's index, in the order the part's data declares them.</param>
    /// <param name="value">Its new value.</param>
    /// <exception cref="ArgumentException">No part of the circuit has that id, or that control.</exception>
    public void SetControl(int partId, int control, int value)
    {
        if (!_slotById.TryGetValue(partId, out var part))
            throw new ArgumentException($"No part {partId} is in the circuit.", nameof(partId));
        if ((uint)control >= (uint)part.Controls.Length)
            throw new ArgumentException($"'{part.Data.Id}' has no control {control}.", nameof(control));
        if (part.Controls[control] == value) return;

        part.Controls[control] = value;
        var contactsChanged = false;
        foreach (var (made, link) in part.SwitchedLinks)
        {
            if (made != control) continue;
            _links!.SetClosed(link, value != 0);
            MarkDirty(_links.Links[link].FirstNet);
            MarkDirty(_links.Links[link].SecondNet);
            contactsChanged = true;
            if (_analog is null) continue;

            // Nets behind the contact may turn analog, or stop being so.
            _analog.FindAnalogNets();
            foreach (var net in _links.Neighbourhood(_links.Links[link].FirstNet))
                MarkDirty(net);
        }

        foreach (var (knob, link, element) in part.VariableLinks)
        {
            if (knob != control) continue;
            // Turning a knob changes a resistance: the nets it joins are worked out again, nothing is compiled.
            _links!.SetOhms(link, part.OhmsOf((VariableResistorData)part.Data.AnalogElements[element]));
            foreach (var net in _links.Neighbourhood(_links.Links[link].FirstNet))
                MarkDirty(net);
            MarkLimit(part.LimitOfElement[element]);
            contactsChanged = true;
        }

        var tellsChip = part.IsOn && part.Chip is not null && !part.WholeBurnt;
        if (IsStopped || !(tellsChip || contactsChanged)) return;
        try
        {
            if (tellsChip)
            {
                _calling = part;
                part.Chip!.OnControlChanged(part, control);
                part.Observer?.Observe(part);
                _calling = null;
                CountRises(part);
            }
            Settle();
        }
        catch (Exception exception) when (_calling is not null)
        {
            Stop(exception);
        }
    }

    /// <summary>The value of the net a hole or pin is on; <see cref="NetValue.Z"/> if no pin is on it.</summary>
    /// <exception cref="ArgumentException">The part, the pin or the hole does not exist.</exception>
    public NetValue Read(CircuitPoint point)
    {
        if (_circuit is null)
            throw new ArgumentException($"No circuit is loaded: {point}.", nameof(point));

        var net = _circuit.NetOf(point);
        return net < 0 ? NetValue.Z : _netValues[net];
    }

    /// <summary>The voltage of the net a hole or pin is on, as a chip reads it (<see cref="IChipContext.Voltage"/>); 0 if no pin is on it.</summary>
    /// <exception cref="ArgumentException">The part, the pin or the hole does not exist.</exception>
    public double Voltage(CircuitPoint point)
    {
        var net = NetOf(point);
        return net < 0 ? 0 : VoltageOfNet(net);
    }

    /// <summary>The voltage of a net, by its number: the nominal one of its value for a net that is not analog.</summary>
    /// <exception cref="IndexOutOfRangeException">There is no such net.</exception>
    public double VoltageOfNet(int net) => _analog is null ? AnalogNets.NominalVolts(_netValues[net]) : _netVolts[net];

    /// <summary>The current of an analog element of a part, in amperes, as its chip reads it (<see cref="IChipContext.Current"/>).</summary>
    /// <exception cref="ArgumentException">No part of the circuit has that id, or that element.</exception>
    public double Current(int partId, int element) =>
        _slotById.TryGetValue(partId, out var slot) ? slot.Current(element) : throw new ArgumentException($"No part {partId} is in the circuit.", nameof(partId));

    /// <summary>
    /// The overload of an element of a part, by its number (<see cref="PartData.ElementCount"/>), from 0 to 1, at which it
    /// burns out; 0 for one that never burns out and for one that did, and for no part with that id in the circuit.
    /// </summary>
    /// <exception cref="IndexOutOfRangeException">The part has no such element.</exception>
    public double Overload(int partId, int element) =>
        _slotById.TryGetValue(partId, out var slot) && !slot.Burnt[element] && slot.Overloads[element] is { } overload ? overload.At(Now) : 0;

    /// <summary>Whether an element of a part burnt out, by its number; false for no part with that id in the circuit.</summary>
    /// <exception cref="IndexOutOfRangeException">The part has no such element.</exception>
    public bool IsBurnt(int partId, int element) => _slotById.TryGetValue(partId, out var slot) && slot.Burnt[element];

    /// <summary>
    /// A fingerprint of the simulation state: simulated time, events delivered, every net's value and
    /// short, the voltage of every analog net, every part's power and drives, the elements burnt or overloaded. The same circuit with the same seed after the same events
    /// always gives the same fingerprint, on every machine; tests freeze it to catch a change of behaviour.
    /// </summary>
    /// <remarks>FNV-1a over 64 bits; it does not see inside chips, only what they drive.</remarks>
    public ulong StateFingerprint()
    {
        var hash = FnvOffset;
        hash = Mix(hash, (ulong)Now);
        hash = Mix(hash, (ulong)EventCount);
        for (var net = 0; net < _netValues.Length; net++)
        {
            hash = Mix(hash, (ulong)_netValues[net] | (_netShorted[net] ? 0x100UL : 0));
            if (_analog is not null && _analog.IsAnalog(net))
                hash = Mix(hash, (ulong)BitConverter.DoubleToInt64Bits(_netVolts[net]));
        }
        foreach (var slot in _slots)
        {
            hash = Mix(hash, (ulong)(uint)slot.Id);
            hash = Mix(hash, slot.IsOn ? 1UL : 0);
            foreach (var drive in slot.Drives)
                hash = Mix(hash, (ulong)drive);
        }
        foreach (var (part, element) in _limited)
        {
            var overload = part.Burnt[element] ? 1 : part.Overloads[element]!.At(Now);
            if (overload > 0)
                hash = Mix(Mix(hash, (ulong)(uint)part.Id << 32 | (uint)element), (ulong)BitConverter.DoubleToInt64Bits(overload));
        }
        foreach (var slot in _supplies)
        {
            if (slot.SupplyOverload!.At(Now) is > 0 and var overload)
                hash = Mix(Mix(hash, (ulong)(uint)slot.Id << 32 | 0xFFFFFFFDUL), (ulong)BitConverter.DoubleToInt64Bits(overload));
        }
        foreach (var slot in _heated)
        {
            var heat = slot.HeatAt(Now);
            if (heat > 0)
                hash = Mix(Mix(hash, (ulong)(uint)slot.Id << 32 | 0xFFFFFFFFUL), (ulong)BitConverter.DoubleToInt64Bits(heat));
        }
        foreach (var slot in _heated)
        {
            if (slot.Damage > 0)
                hash = Mix(Mix(hash, (ulong)(uint)slot.Id << 32 | 0xFFFFFFFEUL), (ulong)slot.Damage);
        }
        return hash;
    }

    /// <summary>How many values a <see cref="NetValue"/> takes.</summary>
    private const int Values = (int)NetValue.X + 1;

    private const ulong FnvOffset = 0xCBF29CE484222325UL, FnvPrime = 0x100000001B3UL;

    private static ulong Mix(ulong hash, ulong value)
    {
        for (var i = 0; i < 8; i++)
        {
            hash ^= (byte)(value >> (8 * i));
            hash *= FnvPrime;
        }
        return hash;
    }

    /// <summary>How many nets the circuit loaded last has; they are numbered from 0.</summary>
    public int NetCount => _netValues.Length;

    /// <summary>
    /// The number of the net a hole or pin is on, or −1 if no pin is on it. The same circuit always
    /// numbers its nets the same way, as <see cref="CircuitNets"/> does.
    /// </summary>
    /// <exception cref="ArgumentException">No circuit is loaded, or the part, the pin or the hole does not exist.</exception>
    public int NetOf(CircuitPoint point)
    {
        if (_circuit is null)
            throw new ArgumentException($"No circuit is loaded: {point}.", nameof(point));
        return _circuit.NetOf(point);
    }

    /// <summary>The value of a net, by its number.</summary>
    /// <exception cref="IndexOutOfRangeException">There is no such net.</exception>
    public NetValue ValueOfNet(int net) => _netValues[net];

    /// <summary>
    /// How long, in simulated nanoseconds, a net has been at 1 (strong or weak) since the circuit was
    /// last loaded. The rules layer takes differences of it to give the view each net's fraction of time
    /// at 1 between two snapshots.
    /// </summary>
    /// <exception cref="IndexOutOfRangeException">There is no such net.</exception>
    public long TimeAtOne(int net) =>
        _netTimeAtOne[net] + (_netValues[net].IsHigh() ? Now - _netAtOneSince[net] : 0);

    /// <summary>Sets a net's value, counting the time it stayed at 1.</summary>
    private void SetNetValue(int net, NetValue value)
    {
        if (_netValues[net].IsHigh())
            _netTimeAtOne[net] += Now - _netAtOneSince[net];
        _netValues[net] = value;
        _netAtOneSince[net] = Now;
        MarkLimits(net);
    }

    /// <summary>A pin on a net went from driving one value to another.</summary>
    internal void DriveChanged(int net, NetValue from, NetValue to)
    {
        var at = net * Values;
        if (from != NetValue.Z && --_driveCounts[at + (int)from] == 0)
            _driven[net] &= (byte)~(1 << (int)from);
        if (to != NetValue.Z && _driveCounts[at + (int)to]++ == 0)
            _driven[net] |= (byte)(1 << (int)to);
    }

    private void CountDrives(CompiledCircuit compiled, PartSlot[] slots)
    {
        _driveCounts = new int[compiled.NetCount * Values];
        _driven = new byte[compiled.NetCount];
        for (var net = 0; net < compiled.NetCount; net++)
        {
            for (var p = compiled.NetPinStart[net]; p < compiled.NetPinStart[net + 1]; p++)
                DriveChanged(net, NetValue.Z, slots[compiled.NetPinPart[p]].Drives[compiled.NetPinIndex[p]]);
        }
    }

    internal void MarkDirty(int net)
    {
        if (_netDirty[net]) return;
        _netDirty[net] = true;
        _dirtyNets[_dirtyCount++] = net;
    }

    /// <summary>A chip changed a source element of its part: its net follows, and the chip hears of the current it now has.</summary>
    internal void SetSource(PartSlot part, int element)
    {
        if (_analog is null || part.Burnt[element]) return;
        MarkLimit(part.LimitOfElement[element]);
        _analog.SetSource(part.SourceOfElement[element], part.ElementSiemens[element], part.ElementVolts[element]);
        MarkDirty(part.NetOfPin[((SourceElementData)part.Data.AnalogElements[element]).Pin - 1]);
        QueueToSettle(part);
    }

    internal void Schedule(PartSlot part, long delayNanoseconds, int eventId) =>
        _events.Enqueue(Now + delayNanoseconds, part, part.Generation, eventId);

    private static bool StaysInPlace(PartSlot slot, CircuitPart part) =>
        ReferenceEquals(slot.Data, part.Data) && slot.Chip is not null && ReferenceEquals(slot.Chip, part.Chip);

    /// <summary>Settles the nets and the parts, then follows the currents they leave: no simulated time passes meanwhile.</summary>
    private void Settle()
    {
        SettleNets();
        if (_struckCount > 0 || _rungCount > 0)
            Strike();
        FollowCurrents();
        FollowSupplies();
        if (_heatMoved)
            FindNextHeat();
        TellProbes();
        if (_bouncedCount > 0)
            TellBounces();
    }

    // ---- False pulses: ringing and ground bounce. ----

    /// <summary>How many times in a row pulses may bring on other pulses before the engine stops handing them out.</summary>
    private const int MaxStrikePasses = 8;

    /// <summary>
    /// Works out, for each chip with outputs enough to bounce, the edge pins they reach, how near its capacitor is, and whether
    /// its rises are worth counting: only where a pulse would be felt by a pin or seen by a probe.
    /// </summary>
    private void FindBounces(Circuit circuit, CompiledCircuit compiled, PartSlot[] slots)
    {
        _struck = new PartSlot[slots.Length];
        _striking = new PartSlot[slots.Length];
        _bounced = new PartSlot[slots.Length];
        _struckCount = 0;
        _bouncedCount = 0;

        var probed = new HashSet<int>();
        foreach (var line in _probes)
            probed.Add(line.Part.NetOfPin[line.TipPin - 1]);

        for (var p = 0; p < slots.Length; p++)
        {
            var slot = slots[p];
            (slot.Victims, slot.WatchesRises, slot.Rising, slot.Struck, slot.Bounced) = ([], false, 0, false, false);
            if (slot.Chip is null) continue;

            var outputs = slot.Data.Pins.Where(pin => pin.Kind is PinKind.PushPull or PinKind.TriState or PinKind.OpenDrain or PinKind.Bidirectional).ToList();
            if (outputs.Count < GroundBounce.Outputs) continue;

            var victims = new List<(int Net, PartSlot Receiver, int Pin)>();
            var watched = false;
            foreach (var net in outputs.Select(pin => slot.NetOfPin[pin.Number - 1]).Distinct())
            {
                watched |= probed.Contains(net);
                for (var i = compiled.NetPinStart[net]; i < compiled.NetPinStart[net + 1]; i++)
                {
                    var receiver = slots[compiled.NetPinPart[i]];
                    var pin = compiled.NetPinIndex[i] + 1;
                    if (receiver.Chip is not null && receiver.Data.Pins[pin - 1].Edge is not null)
                        victims.Add((net, receiver, pin));
                }
            }
            slot.Victims = [.. victims];
            slot.WatchesRises = watched || victims.Count > 0;
            if (slot.WatchesRises)
                slot.BounceVolts = GroundBounce.Volts(CapacitorMils(circuit, p));
        }
    }

    /// <summary>
    /// How far the nearest capacitor that protects a part is, from the nearest of its leads to the nearest pin of the part; none
    /// if no capacitor within reach lies between the nets of the part's power and ground pins.
    /// </summary>
    private double? CapacitorMils(Circuit circuit, int chip)
    {
        if (circuit.Parts[chip].PinPlaces is not { } places) return null;

        var data = circuit.Parts[chip].Data;
        var power = data.Pins.Where(pin => pin.Kind == PinKind.Power).Select(pin => _slots[chip].NetOfPin[pin.Number - 1]).ToHashSet();
        var ground = data.Pins.Where(pin => pin.Kind == PinKind.Ground).Select(pin => _slots[chip].NetOfPin[pin.Number - 1]).ToHashSet();
        double? nearest = null;
        for (var c = 0; c < circuit.Parts.Count; c++)
        {
            var capacitor = circuit.Parts[c];
            if (capacitor.Data.Decoupling is not { } leads || capacitor.PinPlaces is not { } leadPlaces) continue;

            var (first, second) = (_slots[c].NetOfPin[leads.FirstPin - 1], _slots[c].NetOfPin[leads.SecondPin - 1]);
            if (!(power.Contains(first) && ground.Contains(second)) && !(power.Contains(second) && ground.Contains(first))) continue;

            foreach (var lead in (ReadOnlySpan<int>)[leads.FirstPin, leads.SecondPin])
            {
                foreach (var pin in data.Pins)
                {
                    if (!data.HasLeg(pin.Number)) continue;
                    var mils = Distance(leadPlaces[lead - 1], places[pin.Number - 1]);
                    if (mils <= leads.ReachMils && (nearest is null || mils < nearest))
                        nearest = mils;
                }
            }
        }
        return nearest;
    }

    private static double Distance(WorkbenchPoint a, WorkbenchPoint b) =>
        Math.Sqrt((double)(a.XMils - b.XMils) * (a.XMils - b.XMils) + (double)(a.YMils - b.YMils) * (a.YMils - b.YMils));

    /// <summary>A call of a part's chip ended: its ground jumped if enough of its outputs went up during it.</summary>
    private void CountRises(PartSlot part)
    {
        if (part.Rising >= GroundBounce.Outputs && !part.Struck)
        {
            part.Struck = true;
            _struck[_struckCount++] = part;
        }
        part.Rising = 0;
    }

    /// <summary>
    /// Works out where an edge rings (ADR-0002): each pair of an output that declares its edges and an edge pin on its net
    /// that the wires between them make fall back, after the rise, under what that pin surely reads as 1. Computed once, from
    /// the way by wires from the one to the other: a branch off the way counts for nothing.
    /// </summary>
    private void FindRingings(CompiledCircuit compiled, PartSlot[] slots)
    {
        var ringings = new List<Ringing>();
        _ringingStart = new int[compiled.NetCount + 1];
        for (var net = 0; net < compiled.NetCount; net++)
        {
            _ringingStart[net] = ringings.Count;
            var (start, end) = (compiled.NetPinStart[net], compiled.NetPinStart[net + 1]);
            for (var d = start; d < end; d++)
            {
                var driver = slots[compiled.NetPinPart[d]];
                var output = driver.Data.Pins[compiled.NetPinIndex[d]];
                // A perfect output never rings.
                if (output.EdgeNanoseconds <= 0 || output.OutputOhms <= 0) continue;

                for (var r = start; r < end; r++)
                {
                    var receiver = slots[compiled.NetPinPart[r]];
                    var input = receiver.Data.Pins[compiled.NetPinIndex[r]];
                    if (r == d || receiver.Chip is null || input.Edge is not { } thresholds) continue;

                    var mils = compiled.PathMils(CircuitPoint.AtPin(driver.Id, output.Number), CircuitPoint.AtPin(receiver.Id, input.Number));
                    var shape = new EdgeShape(output.EdgeNanoseconds, output.OutputOhms, mils);
                    if (AnalogNets.NominalVolts(NetValue.Strong1) * shape.LowestAfterPeak() < thresholds.HighVolts)
                        ringings.Add(new Ringing(driver, compiled.NetPinIndex[d], receiver, input.Number));
                }
            }
        }
        _ringingStart[compiled.NetCount] = ringings.Count;
        _ringings = [.. ringings];
        _rung = new Ringing[_ringings.Length];
        _rungCount = 0;
    }

    /// <summary>A net went from low to high: queues the pins it rings at, if the output that rings there is what raised it.</summary>
    private void Ring(int net)
    {
        for (var i = _ringingStart[net]; i < _ringingStart[net + 1]; i++)
        {
            var ringing = _ringings[i];
            if (ringing.Queued || ringing.Driver.Drives[ringing.DriverPin] != NetValue.Strong1) continue;
            ringing.Queued = true;
            _rung[_rungCount++] = ringing;
        }
    }

    /// <summary>
    /// Hands the false pulses of the edges that rang to the pins they ring at, and of the grounds that jumped to the edge pins
    /// their chips hold low, then settles what follows, which may make other edges ring and other grounds jump. A pin hears
    /// of the edge itself first. Allocates nothing.
    /// </summary>
    private void Strike()
    {
        for (var pass = 0; pass < MaxStrikePasses && (_struckCount > 0 || _rungCount > 0); pass++)
        {
            // The grounds that jumped up to here: those the pulses of this pass make jump wait for the nets to settle.
            (_struck, _striking) = (_striking, _struck);
            var count = _struckCount;
            _struckCount = 0;
            for (var i = 0; i < count; i++)
                _striking[i].Struck = false;

            for (var i = 0; i < _rungCount; i++)
            {
                var ringing = _rung[i];
                ringing.Queued = false;
                Pulse(ringing.Receiver, ringing.ReceiverPin);
            }
            _rungCount = 0;
            for (var i = 0; i < count; i++)
            {
                var chip = _striking[i];
                if (!chip.Bounced)
                {
                    chip.Bounced = true;
                    _bounced[_bouncedCount++] = chip;
                }
                if (chip.BounceVolts < GroundBounce.StrikeVolts) continue;

                foreach (var (net, receiver, pin) in chip.Victims)
                {
                    if (LowOutput(chip, net) >= 0)
                        Pulse(receiver, pin);
                }
            }
            SettleNets();
        }

        // Past the last pass, what still waits is dropped.
        DropStrikes();
    }

    private void Pulse(PartSlot receiver, int pin)
    {
        if (!receiver.IsOn || receiver.WholeBurnt) return;
        _calling = receiver;
        receiver.Chip!.OnFalsePulse(receiver, pin);
        receiver.Observer?.Observe(receiver);
        _calling = null;
        CountRises(receiver);
    }

    private void DropStrikes()
    {
        for (var i = 0; i < _struckCount; i++)
            _struck[i].Struck = false;
        _struckCount = 0;
        for (var i = 0; i < _rungCount; i++)
            _rung[i].Queued = false;
        _rungCount = 0;
    }

    /// <summary>An output and an edge pin of its net that its edges ring at, by the pin's index on the one and number on the other.</summary>
    private sealed class Ringing(PartSlot driver, int driverPin, PartSlot receiver, int receiverPin)
    {
        public PartSlot Driver { get; } = driver;
        public int DriverPin { get; } = driverPin;
        public PartSlot Receiver { get; } = receiver;
        public int ReceiverPin { get; } = receiverPin;
        public bool Queued { get; set; }
    }

    /// <summary>The index of the pin by which a chip holds a net at 0 now, or −1 if it does not.</summary>
    private int LowOutput(PartSlot chip, int net)
    {
        if (!_netValues[net].IsLow()) return -1;
        for (var pin = 0; pin < chip.Drives.Length; pin++)
        {
            if (chip.NetOfPin[pin] == net && chip.Drives[pin] == NetValue.Strong0)
                return pin;
        }
        return -1;
    }

    /// <summary>
    /// Tells each probe on an output that a jumping ground holds low of the spike there: up by what the ground jumps, and back
    /// down <see cref="GroundBounce.PulseNanoseconds"/> later. Allocates nothing.
    /// </summary>
    private void TellBounces()
    {
        var circuit = _circuit!;
        foreach (var line in _probes)
        {
            var part = line.Part;
            if (!part.IsOn || part.WholeBurnt) continue;

            var net = part.NetOfPin[line.TipPin - 1];
            var (volts, shape) = (0.0, default(EdgeShape));
            for (var i = 0; i < _bouncedCount; i++)
            {
                var chip = _bounced[i];
                var pin = LowOutput(chip, net);
                if (pin < 0 || chip.BounceVolts <= volts) continue;

                volts = chip.BounceVolts;
                for (var p = circuit.NetPinStart[net]; p < circuit.NetPinStart[net + 1]; p++)
                {
                    if (_slots[circuit.NetPinPart[p]] == chip && circuit.NetPinIndex[p] == pin)
                        shape = line.Shapes[p - circuit.NetPinStart[net]];
                }
            }
            if (volts == 0) continue;

            var low = line.Volts;
            Tell(line, new SignalEdge(Now, low, low + volts, shape));
            Tell(line, new SignalEdge(Now + GroundBounce.PulseNanoseconds, low + volts, low, shape));
        }

        for (var i = 0; i < _bouncedCount; i++)
            _bounced[i].Bounced = false;
        _bouncedCount = 0;
    }

    private void Tell(ProbeLine line, in SignalEdge edge)
    {
        _calling = line.Part;
        line.Part.Chip!.OnSignal(line.Part, line.Probe, in edge);
        line.Part.Observer?.Observe(line.Part);
        _calling = null;
    }

    // ---- Probes. ----

    /// <summary>What an output whose part says nothing of its edges draws as, in nanoseconds: it never rings.</summary>
    private const double UndeclaredEdgeNanoseconds = 8;

    /// <summary>
    /// The probes of a new compilation, each to be read again: with the shape each pin of its tip's net would give an edge
    /// there, by the wires on the way, and how far apart its two ends are planted.
    /// </summary>
    private static ProbeLine[] ProbesOf(Circuit circuit, CompiledCircuit compiled, PartSlot[] slots)
    {
        var lines = new List<ProbeLine>();
        for (var p = 0; p < slots.Length; p++)
        {
            var slot = slots[p];
            var part = circuit.Parts[p];
            for (var probe = 0; probe < slot.Data.Probes.Count; probe++)
            {
                var (tip, ground) = (slot.Data.Probes[probe].TipPin, slot.Data.Probes[probe].GroundPin);
                slot.ProbeSpans[probe] = SpanMils(part, tip, ground);
                if (slot.Chip is null) continue;

                var net = slot.NetOfPin[tip - 1];
                var shapes = new EdgeShape[compiled.NetPinStart[net + 1] - compiled.NetPinStart[net]];
                for (var i = 0; i < shapes.Length; i++)
                {
                    var at = compiled.NetPinStart[net] + i;
                    var (driver, pin) = (slots[compiled.NetPinPart[at]], compiled.NetPinIndex[at] + 1);
                    var data = driver.Data.Pins[pin - 1];
                    shapes[i] = data.EdgeNanoseconds > 0
                        ? new EdgeShape(data.EdgeNanoseconds, data.OutputOhms,
                            compiled.PathMils(CircuitPoint.AtPin(driver.Id, pin), CircuitPoint.AtPin(slot.Id, tip)))
                        : new EdgeShape(UndeclaredEdgeNanoseconds, data.OutputOhms, 0);
                }
                lines.Add(new ProbeLine(slot, probe, tip, shapes));
            }
        }
        return [.. lines];
    }

    private static double SpanMils(CircuitPart part, int tip, int ground)
    {
        bool tipPlanted = false, groundPlanted = false;
        foreach (var planted in part.PlantedPins ?? [])
        {
            tipPlanted |= planted.Pin == tip;
            groundPlanted |= planted.Pin == ground;
        }
        if (!tipPlanted || !groundPlanted) return -1;
        if (part.PinPlaces is not { } places) return 0;
        var (a, b) = (places[tip - 1], places[ground - 1]);
        return Math.Sqrt((double)(a.XMils - b.XMils) * (a.XMils - b.XMils) + (double)(a.YMils - b.YMils) * (a.YMils - b.YMils));
    }

    /// <summary>
    /// Tells each probe whose tip moved in voltage since it was last told, with the shape of the output that drives the new
    /// level; one to be read again is told a change from its voltage to itself. Allocates nothing.
    /// </summary>
    private void TellProbes()
    {
        if (_probes.Length == 0) return;
        var circuit = _circuit!;
        foreach (var line in _probes)
        {
            var part = line.Part;
            if (!part.IsOn || part.WholeBurnt)
            {
                line.Volts = double.NaN;
                continue;
            }

            var net = part.NetOfPin[line.TipPin - 1];
            var volts = VoltageOfNet(net);
            var before = line.Volts;
            if (Math.Abs(volts - before) <= AnalogNets.VoltsTolerance) continue;
            line.Volts = volts;

            var shape = new EdgeShape(UndeclaredEdgeNanoseconds, 0, 0);
            var level = volts >= 2.5 ? NetValue.Strong1 : NetValue.Strong0;
            for (var p = circuit.NetPinStart[net]; p < circuit.NetPinStart[net + 1]; p++)
            {
                if (_slots[circuit.NetPinPart[p]].Drives[circuit.NetPinIndex[p]] != level) continue;
                shape = line.Shapes[p - circuit.NetPinStart[net]];
                break;
            }

            Tell(line, new SignalEdge(Now, double.IsNaN(before) ? volts : before, volts, shape));
        }
    }

    /// <summary>A probe of an instrument: its tip's pin, the shape each pin of its net gives an edge, and the voltage last told.</summary>
    private sealed class ProbeLine(PartSlot part, int probe, int tipPin, EdgeShape[] shapes)
    {
        public PartSlot Part { get; } = part;
        public int Probe { get; } = probe;
        public int TipPin { get; } = tipPin;
        public EdgeShape[] Shapes { get; } = shapes;
        public double Volts { get; set; } = double.NaN;
    }

    // ---- Chips that burn out from heat. ----

    internal void HeatMoved() => _heatMoved = true;

    private void FindNextHeat()
    {
        _heatMoved = false;
        _nextHeat = ChipHeat.Never;
        foreach (var slot in _heated)
        {
            if (!slot.WholeBurnt)
                _nextHeat = Math.Min(_nextHeat, Math.Min(slot.HeatBurnsAt, slot.NextDamageAt));
        }
    }

    /// <summary>Takes every chip whose Heat reached its next step of damage at this instant up to it.</summary>
    private void DamageDue()
    {
        foreach (var slot in _heated)
        {
            if (!slot.WholeBurnt && slot.NextDamageAt <= Now)
                slot.DamageDue(Now);
        }
    }

    internal void ChipDamaged(PartSlot slot, int step) =>
        Report(new SimulationReport(SimulationReportKind.ChipDamaged, Now, slot.Id, 0, null, step));

    /// <summary>
    /// The step of damage a chip reached from heat, 0 (healthy) to <see cref="ChipDamage.Steps"/>: some of the levels its outputs
    /// take come out inverted, drawn from the seed, at 1 % from the first step, 5 % from the second and 15 % from the third. It
    /// only goes up, and stays when the Heat falls and the power is cut; 0 for a part that does not heat and for no part with that id.
    /// </summary>
    public int Damage(int partId) => _slotById.TryGetValue(partId, out var slot) ? slot.Damage : 0;

    /// <summary>
    /// Burns out one chip whose Heat reached 1 at this instant: drawn from the seed when several did. The nets settle after
    /// it, and the next call draws again only among those still at 1 and still in conflict.
    /// </summary>
    private void BurnOneChip()
    {
        var due = 0;
        foreach (var slot in _heated)
        {
            if (!slot.WholeBurnt && slot.HeatBurnsAt <= Now)
                due++;
        }
        if (due == 0)
        {
            _heatMoved = true;
            return;
        }

        var drawn = due == 1 ? 0 : Random.NextInt32(due);
        foreach (var slot in _heated)
        {
            if (slot.WholeBurnt || slot.HeatBurnsAt > Now || drawn-- > 0) continue;
            slot.BurnWhole();
            Report(new SimulationReport(SimulationReportKind.ChipBurnOut, Now, slot.Id, 0, null));
            return;
        }
    }

    /// <summary>A chip's Heat, from 0 to 1, as of <see cref="Now"/>; 1 for a chip burnt out, 0 for a part that does not heat and for no part with that id.</summary>
    public double Heat(int partId) => _slotById.TryGetValue(partId, out var slot) ? slot.HeatAt(Now) : 0;

    /// <summary>Whether a part burnt out as a whole (a chip from heat, a supply from a short circuit); false for no part with that id in the circuit.</summary>
    public bool IsWholeBurnt(int partId) => _slotById.TryGetValue(partId, out var slot) && slot.WholeBurnt;

    // ---- Supplies that burn out from a short. ----

    /// <summary>Gives each supply the nets its hole groups hold, with their levels: what its short is looked for on.</summary>
    private static void FindSuppliesHolds(CompiledCircuit circuit, PartSlot[] slots)
    {
        var held = new Dictionary<PartSlot, List<(int Net, bool High)>>(ReferenceEqualityComparer.Instance);
        for (var net = 0; net < circuit.NetCount; net++)
        {
            for (var h = circuit.NetHeldStart[net]; h < circuit.NetHeldStart[net + 1]; h++)
            {
                var slot = slots[circuit.NetHeldPart[h]];
                if (slot.Supply is null) continue;
                if (!held.TryGetValue(slot, out var list))
                    held.Add(slot, list = []);
                list.Add((net, circuit.NetHeldLevel[h] == NetValue.Strong1));
            }
        }
        foreach (var slot in slots)
        {
            var list = held.GetValueOrDefault(slot) ?? [];
            slot.HeldNets = new int[list.Count];
            slot.HeldHigh = new bool[list.Count];
            for (var i = 0; i < list.Count; i++)
                (slot.HeldNets[i], slot.HeldHigh[i]) = list[i];
        }
    }

    private void FindSuppliesHolds(CompiledCircuit circuit) => FindSuppliesHolds(circuit, _slots);

    /// <summary>
    /// Gives each supply the current it now carries: its short-circuit current while a net it holds is held at the other level
    /// by a supply, itself or another; none otherwise. Allocates nothing.
    /// </summary>
    private void FollowSupplies()
    {
        if (_supplies.Length == 0) return;
        var moved = false;
        foreach (var slot in _supplies)
        {
            if (slot.WholeBurnt) continue;
            var shorted = IsSupplyShorted(slot);
            if (shorted == slot.SupplyShorted) continue;
            slot.SupplyShorted = shorted;
            slot.SupplyOverload!.Follow(shorted ? slot.Supply!.ShortCircuitAmperes : 0, Now);
            moved = true;
        }
        if (moved)
            FindNextSupplyBurn();
    }

    private bool IsSupplyShorted(PartSlot slot)
    {
        for (var i = 0; i < slot.HeldNets.Length; i++)
        {
            if (_netShorted[slot.HeldNets[i]] && OtherLevelIsHeld(slot.HeldNets[i], !slot.HeldHigh[i]))
                return true;
        }
        for (var pin = 0; pin < slot.Drives.Length; pin++)
        {
            var net = slot.NetOfPin[pin];
            if (net >= 0 && slot.Drives[pin] is NetValue.Strong0 or NetValue.Strong1 && _netShorted[net]
                && OtherLevelIsHeld(net, slot.Drives[pin] != NetValue.Strong1))
                return true;
        }
        return false;
    }

    /// <summary>Whether a supply holds the net, or one a made contact joins to it, at a level.</summary>
    private bool OtherLevelIsHeld(int net, bool high)
    {
        var linked = _links is { } links && links.IsLinked(net);
        var joined = linked ? _links!.JoinedNets(net) : [];
        foreach (var supply in _supplies)
        {
            if (supply.WholeBurnt) continue;
            for (var i = 0; i < supply.HeldNets.Length; i++)
            {
                if (supply.HeldHigh[i] == high && (supply.HeldNets[i] == net || (linked && joined.Contains(supply.HeldNets[i]))))
                    return true;
            }
            for (var pin = 0; pin < supply.Drives.Length; pin++)
            {
                var other = supply.NetOfPin[pin];
                if (other < 0 || supply.Drives[pin] != (high ? NetValue.Strong1 : NetValue.Strong0)) continue;
                if (other == net || (linked && joined.Contains(other)))
                    return true;
            }
        }
        return false;
    }

    private void FindNextSupplyBurn()
    {
        _nextSupplyBurn = ElementOverload.Never;
        foreach (var slot in _supplies)
        {
            if (!slot.WholeBurnt)
                _nextSupplyBurn = Math.Min(_nextSupplyBurn, slot.SupplyOverload!.BurnsAt);
        }
    }

    /// <summary>Burns out every supply whose instant has come, together: each holds and drives nothing from now on, reported once.</summary>
    private void BurnSuppliesDue()
    {
        foreach (var slot in _supplies)
        {
            if (slot.WholeBurnt || slot.SupplyOverload!.BurnsAt > Now) continue;
            slot.BurnSupply();
            foreach (var net in slot.HeldNets)
                MarkDirty(net);
            Report(new SimulationReport(SimulationReportKind.SupplyBurnOut, Now, slot.Id, 0, null));
        }
        FindNextSupplyBurn();
    }

    /// <summary>
    /// A supply's overload, from 0 to 1, at which it burns out: it builds up while a net it holds is held at the other level
    /// by a supply and never goes down; 1 for one that burnt out, and 0 for a part that is no supply and for no part with that id.
    /// </summary>
    public double SupplyOverload(int partId) =>
        !_slotById.TryGetValue(partId, out var slot) || slot.SupplyOverload is not { } overload ? 0 : slot.WholeBurnt ? 1 : overload.At(Now);

    // ---- Elements that burn out. ----

    /// <summary>Lists the elements of a new compilation that may burn out, and marks them all: their currents are to work out.</summary>
    private void FollowLimits()
    {
        var limited = new List<(PartSlot Part, int Element)>();
        var ofNet = new List<int>?[_netValues.Length];
        foreach (var slot in _slots)
        {
            for (var e = 0; e < slot.Overloads.Length; e++)
            {
                slot.LimitOfElement[e] = slot.Overloads[e] is null || slot.Burnt[e] ? -1 : limited.Count;
                if (slot.LimitOfElement[e] < 0) continue;
                limited.Add((slot, e));
                foreach (var pin in PinsOf(slot.Data, e))
                    (ofNet[slot.NetOfPin[pin - 1]] ??= []).Add(slot.LimitOfElement[e]);
            }
        }

        _limited = [.. limited];
        _netLimitStart = new int[ofNet.Length + 1];
        var all = new List<int>();
        for (var net = 0; net < ofNet.Length; net++)
        {
            all.AddRange(ofNet[net] ?? []);
            _netLimitStart[net + 1] = all.Count;
        }
        _netLimits = [.. all];
        _limitDirty = new bool[_limited.Length];
        _dirtyLimits = new int[_limited.Length];
        _dirtyLimitCount = 0;
        for (var limit = 0; limit < _limited.Length; limit++)
            MarkLimit(limit);
        FindNextBurn();
    }

    private static IEnumerable<int> PinsOf(PartData data, int element) => element < data.AnalogElements.Count
        ? data.AnalogElements[element].Pins
        : [data.Resistors[element - data.AnalogElements.Count].FirstPin, data.Resistors[element - data.AnalogElements.Count].SecondPin];

    /// <summary>The net's voltage moved: the elements that touch it may have another current.</summary>
    private void MarkLimits(int net)
    {
        for (var i = _netLimitStart[net]; i < _netLimitStart[net + 1]; i++)
            MarkLimit(_netLimits[i]);
    }

    private void MarkLimit(int limit)
    {
        if (limit < 0 || _limitDirty[limit]) return;
        _limitDirty[limit] = true;
        _dirtyLimits[_dirtyLimitCount++] = limit;
    }

    /// <summary>Gives each element marked the current it now has, which says when it burns out.</summary>
    private void FollowCurrents()
    {
        var moved = false;
        for (var i = 0; i < _dirtyLimitCount; i++)
        {
            var (part, element) = _limited[_dirtyLimits[i]];
            _limitDirty[_dirtyLimits[i]] = false;
            if (!part.Burnt[element])
                moved |= part.Overloads[element]!.Follow(part.Flow(element), Now);
        }
        _dirtyLimitCount = 0;
        if (moved)
            FindNextBurn();
    }

    private void FindNextBurn()
    {
        _nextBurn = ElementOverload.Never;
        foreach (var (part, element) in _limited)
        {
            if (!part.Burnt[element])
                _nextBurn = Math.Min(_nextBurn, part.Overloads[element]!.BurnsAt);
        }
    }

    /// <summary>Burns out every element whose instant has come: each an open circuit from now on, reported once.</summary>
    private void BurnOutDue()
    {
        foreach (var (part, element) in _limited)
        {
            if (part.Burnt[element] || part.Overloads[element]!.BurnsAt > Now) continue;
            part.Burnt[element] = true;
            Report(new SimulationReport(SimulationReportKind.BurnOut, Now, part.Id, 0, null, element));
            if (part.LinkOfElement[element] is >= 0 and var link)
            {
                // Nothing is compiled again: the nets it joined are worked out anew without it.
                _links!.Open(link);
                _analog?.FindAnalogNets();
                foreach (var net in _links.Neighbourhood(_links.Links[link].FirstNet))
                    MarkDirty(net);
            }
            else if (element < part.Data.AnalogElements.Count && part.Data.AnalogElements[element] is SourceElementData source)
            {
                _analog!.SetSource(part.SourceOfElement[element], 0, 0);
                MarkDirty(part.NetOfPin[source.Pin - 1]);
            }

            // Its chip hears of the current gone, even where no voltage moves.
            QueueToSettle(part);
        }
        FindNextBurn();
    }

    private void SettleNets()
    {
        var rounds = 0;
        while (true)
        {
            ResolveDirtyNets();
            if (_settleCount == 0) return;

            if (++rounds > MaxSettlingRounds)
            {
                GiveUpOnChangingNets();
                return;
            }

            for (var count = _settleCount; count > 0; count--)
            {
                var part = DequeueToSettle();
                part.QueuedToSettle = false;
                Settle(part);
            }
        }
    }

    /// <summary>
    /// One of the part's nets changed: switch it on or off if its supply came or went, otherwise tell
    /// it, if it is on.
    /// </summary>
    private void Settle(PartSlot part)
    {
        _calling = part;
        if (part.WholeBurnt)
        {
            // A burnt chip hears of nothing.
            part.Observer?.Observe(part);
            _calling = null;
            return;
        }
        if (part.Chip is not { } chip)
        {
            // A part with no chip is queued only when something watches it.
            part.Observer?.Observe(part);
            _calling = null;
            return;
        }
        var supplyIsRight = part.SupplyIsRight();
        if (supplyIsRight && !part.IsOn)
        {
            part.IsOn = true;
            part.Generation++;
            part.ReleaseAll();
            chip.OnPowerOn(part);
            chip.OnInputsChanged(part);
            CountRises(part);
        }
        else if (!supplyIsRight && part.IsOn)
        {
            part.IsOn = false;
            part.Generation++;
            part.ReleaseAll();
            part.ResetHeat(Now);
        }
        else if (part.IsOn)
        {
            chip.OnInputsChanged(part);
            CountRises(part);
        }
        part.Observer?.Observe(part);
        _calling = null;
    }

    /// <summary>The part being called threw: stop here and report it.</summary>
    private void Stop(Exception exception)
    {
        var part = _calling!;
        _calling = null;
        Fault = new PartFault(part.Data.ModId, part.Data.Id, part.Id, exception);
        Report(new SimulationReport(SimulationReportKind.PartException, Now, part.Id, 0, Fault));
        DropStrikes();
        _bouncedCount = 0;
        while (_settleCount > 0)
            DequeueToSettle().QueuedToSettle = false;
    }

    /// <summary>The nets that changed in the last round go X, and settling stops.</summary>
    private void GiveUpOnChangingNets()
    {
        for (var i = 0; i < _changedCount; i++)
        {
            var net = _changedNets[i];
            SetNetValue(net, NetValue.X);
            if (_analog is not null && !_analog.IsAnalog(net))
                _netVolts[net] = AnalogNets.NominalVolts(NetValue.X);
            MarkLimits(net);
        }

        while (_settleCount > 0)
            DequeueToSettle().QueuedToSettle = false;
    }

    private void ResolveDirtyNets()
    {
        _changedCount = 0;

        // A net's drivers reach the nets linked to it by contacts and resistors: they are resolved again with it. From an
        // analog net, the calculation of the voltages says how far.
        if (_links is { } links)
        {
            for (var i = 0; i < _dirtyCount; i++)
            {
                if (_analog is not null && _analog.IsAnalog(_dirtyNets[i])) continue;
                foreach (var linked in links.Neighbourhood(_dirtyNets[i]))
                {
                    if (_analog is null || !_analog.IsAnalog(linked))
                        MarkDirty(linked);
                }
            }
        }
        var analogDirty = false;
        for (var i = 0; i < _dirtyCount; i++)
        {
            var net = _dirtyNets[i];
            _own[net] = OwnDrivers(net);
            analogDirty |= _analog is not null && _analog.IsAnalog(net);
        }
        // Most rounds of a running program move logic nets only: there are then no voltages to work out.
        if (analogDirty)
            SolveDirtyAnalogNets(_analog!);

        for (var i = 0; i < _dirtyCount; i++)
        {
            var net = _dirtyNets[i];
            _netDirty[net] = false;

            var value = Resolve(net);
            if (_analog is not null)
                SetNetVolts(net, WorkedOutVolts(_analog, net, value));
            if (value == _netValues[net]) continue;

            if (value.IsHigh() && _netValues[net].IsLow())
                Ring(net);
            SetNetValue(net, value);
            _changedNets[_changedCount++] = net;
            foreach (var part in _parts.On(net))
                QueueToSettle(part);
        }
        _dirtyCount = 0;
    }

    /// <summary>
    /// Works out the voltages that follow from the dirty analog nets, whose drivers are up to date, and marks dirty every
    /// net they reach. Each group of nets is worked out once.
    /// </summary>
    private void SolveDirtyAnalogNets(AnalogNets analog)
    {
        var changed = _dirtyCount;
        for (var i = 0; i < changed; i++)
        {
            if (analog.IsAnalog(_dirtyNets[i]))
                _outputs[_dirtyNets[i]] = OutputsOn(_dirtyNets[i]);
        }
        for (var i = 0; i < changed; i++)
        {
            var net = _dirtyNets[i];
            if (_netSolved[net] || !analog.IsAnalog(net)) continue;
            foreach (var solved in analog.Solve(net, _outputs))
            {
                _netSolved[solved] = true;
                MarkDirty(solved);
            }
        }
        for (var i = 0; i < _dirtyCount; i++)
            _netSolved[_dirtyNets[i]] = false;
    }

    /// <summary>The voltage of a net that was just resolved: worked out for an analog one, otherwise its value's.</summary>
    private static double WorkedOutVolts(AnalogNets analog, int net, NetValue value) =>
        analog.IsAnalog(net) ? analog.Volts(net) : AnalogNets.NominalVolts(value);

    /// <summary>Sets a net's voltage, unless it moved too little to count, and calls the parts that read it in volts.</summary>
    private void SetNetVolts(int net, double volts)
    {
        if (Math.Abs(volts - _netVolts[net]) <= AnalogNets.VoltsTolerance) return;
        _netVolts[net] = volts;
        MarkLimits(net);
        foreach (var part in _voltReaders.On(net))
            QueueToSettle(part);
    }

    /// <summary>What the net's own pins bring to it in volts.</summary>
    private NetSources OutputsOn(int net)
    {
        var circuit = _circuit!;
        var outputs = new NetSources();
        for (var p = circuit.NetPinStart[net]; p < circuit.NetPinStart[net + 1]; p++)
        {
            var part = _slots[circuit.NetPinPart[p]];
            outputs.Add(part.Drives[circuit.NetPinIndex[p]], part.OutputOhms[circuit.NetPinIndex[p]]);
        }
        // A held hole group is a perfect source.
        for (var h = circuit.NetHeldStart[net]; h < circuit.NetHeldStart[net + 1]; h++)
        {
            if (!_slots[circuit.NetHeldPart[h]].WholeBurnt)
                outputs.Add(circuit.NetHeldLevel[h], 0);
        }
        return outputs;
    }

    /// <summary>The drivers that pins driving each set of values make, by that set's bits, the bit of <see cref="NetValue.Z"/> left out.</summary>
    private static readonly ImmutableArray<NetDrivers> DriversOfValues = [.. Enumerable.Range(0, 1 << (Values - 1)).Select(DriversOf)];

    private static NetDrivers DriversOf(int values)
    {
        var drivers = new NetDrivers();
        for (var value = 1; value < Values; value++)
        {
            if ((values & 1 << (value - 1)) != 0)
                drivers.Add((NetValue)value);
        }
        return drivers;
    }

    /// <summary>What the net's own pins drive onto it.</summary>
    private NetDrivers OwnDrivers(int net)
    {
        var circuit = _circuit!;
        var drivers = DriversOfValues[_driven[net] >> 1];
        for (var h = circuit.NetHeldStart[net]; h < circuit.NetHeldStart[net + 1]; h++)
        {
            if (!_slots[circuit.NetHeldPart[h]].WholeBurnt)
                drivers.Add(circuit.NetHeldLevel[h]);
        }
        return drivers;
    }

    /// <summary>
    /// The net's value from the drivers of every net (<see cref="_own"/>, up to date for this net and those linked to
    /// it) and the links between them; a short circuit starting on it, or on the nets made contacts join it to, is
    /// reported once, and not again while it flickers (<see cref="ReportShort"/>).
    /// </summary>
    private NetValue Resolve(int net)
    {
        var isAnalog = _analog is not null && _analog.IsAnalog(net);
        if (_links is not { } links || !links.IsLinked(net))
        {
            var own = _own[net];
            if (own.IsShorted || _netShorted[net])
                MarkConflicts(net, own.IsShorted);
            if (own.IsShorted && !_netShorted[net])
                ReportShort([net]);
            _netShorted[net] = own.IsShorted;
            return isAnalog ? _analog!.Value(net, own) : own.Value;
        }

        // Nets a made contact joins are one: their drivers count together, and one short is reported for all.
        var joined = links.JoinedNets(net);
        var drivers = new NetDrivers();
        var wasShorted = false;
        foreach (var each in joined)
        {
            drivers.Add(_own[each]);
            wasShorted |= _netShorted[each];
        }
        if (drivers.IsShorted || wasShorted)
        {
            foreach (var each in joined)
                MarkConflicts(each, drivers.IsShorted);
        }
        if (drivers.IsShorted && !wasShorted)
            ReportShort(joined);
        _netShorted[net] = drivers.IsShorted;
        return isAnalog ? _analog!.Value(net, drivers) : links.Resolve(net, _own);
    }

    /// <summary>
    /// Puts in conflict every pin driving the net strongly while its drivers, or those of the nets joined to it, disagree,
    /// and ends the conflict of the others: both sides of the short, and any third driver.
    /// </summary>
    private void MarkConflicts(int net, bool shorted)
    {
        var circuit = _circuit!;
        for (var p = circuit.NetPinStart[net]; p < circuit.NetPinStart[net + 1]; p++)
        {
            var slot = _slots[circuit.NetPinPart[p]];
            var index = circuit.NetPinIndex[p];
            slot.SetConflict(index, shorted && slot.Drives[index] is NetValue.Strong0 or NetValue.Strong1, Now);
        }
        if (shorted) return;
        for (var h = circuit.NetHeldStart[net]; h < circuit.NetHeldStart[net + 1]; h++)
            _heldConflictEnded[h] = Now;
    }

    /// <summary>Whether a pin of a part drives strongly a net whose strong drivers disagree, now; false for no part with that id in the circuit.</summary>
    /// <param name="partId">The part's id in the build.</param>
    /// <param name="pin">The pin's number, from 1.</param>
    /// <exception cref="IndexOutOfRangeException">The part has no such pin.</exception>
    public bool IsInConflict(int partId, int pin) => _slotById.TryGetValue(partId, out var slot) && slot.Conflicting[pin - 1];

    /// <summary>How long a pin of a part has been in conflict since power-on, in simulated nanoseconds, the conflict going on now included; 0 for no part with that id.</summary>
    /// <exception cref="IndexOutOfRangeException">The part has no such pin.</exception>
    public long ConflictNanoseconds(int partId, int pin) =>
        _slotById.TryGetValue(partId, out var slot)
            ? slot.ConflictTotal[pin - 1] + (slot.Conflicting[pin - 1] ? Now - slot.ConflictSince[pin - 1] : 0)
            : 0;

    /// <summary>
    /// Tells which pins of a part were in conflict at any time since the previous call for it, the conflict going on now
    /// included, so that a conflict shorter than the time between two calls is not lost; pin <c>n</c> at index <c>n − 1</c> of
    /// <paramref name="pins"/>. Allocates nothing.
    /// </summary>
    /// <param name="partId">The part's id in the build.</param>
    /// <param name="pins">Where to write, at most as long as the part's pins; the rest stays as it was.</param>
    /// <returns>Whether any pin was; false, and nothing written, for no part with that id in the circuit.</returns>
    public bool TakePinConflicts(int partId, Span<bool> pins)
    {
        if (!_slotById.TryGetValue(partId, out var slot))
            return false;
        var any = false;
        for (var pin = 0; pin < pins.Length && pin < slot.ConflictSeen.Length; pin++)
        {
            pins[pin] = slot.ConflictSeen[pin];
            any |= pins[pin];
            slot.ConflictSeen[pin] = slot.Conflicting[pin];
        }
        return any;
    }

    /// <summary>
    /// Reports a short circuit starting on the nets, naming the first pin that drives them strongly or, failing one, the
    /// first hole group held at a level, by its part and its first hole, among those free of conflict for
    /// <see cref="ShortCircuitQuietNanoseconds"/>; none of them, and it is the same short flickering: nothing is reported.
    /// </summary>
    private void ReportShort(ReadOnlySpan<int> nets)
    {
        var circuit = _circuit!;
        foreach (var net in nets)
        {
            for (var p = circuit.NetPinStart[net]; p < circuit.NetPinStart[net + 1]; p++)
            {
                var slot = _slots[circuit.NetPinPart[p]];
                var index = circuit.NetPinIndex[p];
                if (slot.Drives[index] is not (NetValue.Strong0 or NetValue.Strong1) || !WasQuiet(slot.ConflictEnded[index])) continue;
                Report(new SimulationReport(SimulationReportKind.ShortCircuit, Now, slot.Id, index + 1, null));
                return;
            }
        }
        foreach (var net in nets)
        {
            for (var h = circuit.NetHeldStart[net]; h < circuit.NetHeldStart[net + 1]; h++)
            {
                var slot = _slots[circuit.NetHeldPart[h]];
                if (slot.WholeBurnt || !WasQuiet(_heldConflictEnded[h])) continue;
                Report(new SimulationReport(SimulationReportKind.ShortCircuit, Now, slot.Id, 0, null, Hole: circuit.NetHeldHole[h]));
                return;
            }
        }
    }

    private bool WasQuiet(long conflictEnded) => Now - conflictEnded >= ShortCircuitQuietNanoseconds;

    /// <summary>
    /// The links of a new compilation between its nets, its contacts made as their controls are set, and each part's
    /// share of them; <see langword="null"/> when no part links nets.
    /// </summary>
    private static NetLinks? LinksOf(CompiledCircuit compiled, PartSlot[] slots)
    {
        foreach (var slot in slots)
        {
            slot.SwitchedLinks = [];
            slot.VariableLinks = [];
            Array.Fill(slot.LinkOfElement, -1);
        }
        if (compiled.Links.Count == 0)
            return null;

        var netLinks = new NetLink[compiled.Links.Count];
        for (var l = 0; l < netLinks.Length; l++)
            netLinks[l] = compiled.Links[l].Link;
        var links = new NetLinks(compiled.NetCount, netLinks);
        var switched = new List<(int Control, int Link)>[slots.Length];
        var variable = new List<(int Control, int Link, int Element)>[slots.Length];
        for (var l = 0; l < compiled.Links.Count; l++)
        {
            var (part, control, _, element) = compiled.Links[l];
            if (element >= 0)
            {
                slots[part].LinkOfElement[element] = l;
                if (slots[part].Burnt[element])
                    links.Open(l);
                if (element >= slots[part].Data.AnalogElements.Count || slots[part].Data.AnalogElements[element] is not VariableResistorData resistor)
                    continue;

                // A knob's resistance is where the slot, which keeps the value, has it set.
                var knob = slots[part].Data.ControlIndex(resistor.ControlId);
                links.SetOhms(l, slots[part].OhmsOf(resistor));
                (variable[part] ??= []).Add((knob, l, element));
                continue;
            }
            if (control < 0) continue;
            links.SetClosed(l, slots[part].Controls[control] != 0);
            (switched[part] ??= []).Add((control, l));
        }
        for (var p = 0; p < slots.Length; p++)
        {
            if (switched[p] is { } list)
                slots[p].SwitchedLinks = [.. list];
            if (variable[p] is { } knobs)
                slots[p].VariableLinks = [.. knobs];
        }
        return links;
    }

    /// <summary>
    /// The analog nets of a new compilation, its source elements as the chips last set them; <see langword="null"/> when no
    /// part has an analog element or an analog pin.
    /// </summary>
    private static AnalogNets? AnalogNetsOf(CompiledCircuit compiled, PartSlot[] slots, NetLinks? links)
    {
        var any = false;
        var sources = new List<AnalogSource>();
        var pins = new List<int>();
        foreach (var slot in slots)
        {
            for (var e = 0; e < slot.Data.AnalogElements.Count; e++)
            {
                any = true;
                if (slot.Data.AnalogElements[e] is not SourceElementData source) continue;
                slot.SourceOfElement[e] = sources.Count;
                sources.Add(new AnalogSource(slot.NetOfPin[source.Pin - 1], slot.Burnt[e] ? 0 : slot.ElementSiemens[e], slot.ElementVolts[e]));
            }
            foreach (var pin in slot.Data.Pins)
            {
                if (pin.Kind == PinKind.Analog)
                    pins.Add(slot.NetOfPin[pin.Number - 1]);
            }
            foreach (var element in slot.Data.AnalogElements)
            {
                // A resistance a knob sets gives the nets it joins their voltages.
                if (element is not VariableResistorData variable) continue;
                pins.Add(slot.NetOfPin[variable.FirstPin - 1]);
                pins.Add(slot.NetOfPin[variable.SecondPin - 1]);
            }
        }
        return any || pins.Count > 0 ? new AnalogNets(links ?? new NetLinks(compiled.NetCount, []), sources, pins) : null;
    }

    /// <summary>Adds a report; past the room reserved, the list grows, which allocates.</summary>
    private void Report(in SimulationReport report)
    {
        if (_reportCount == _reports.Length)
            Array.Resize(ref _reports, _reports.Length * 2);
        _reports[_reportCount++] = report;
    }

    private void QueueToSettle(PartSlot part)
    {
        if (part.QueuedToSettle || (part.Chip is null && part.Observer is null)) return;
        part.QueuedToSettle = true;
        _settleQueue[(_settleHead + _settleCount++) % _settleQueue.Length] = part;
    }

    private PartSlot DequeueToSettle()
    {
        var part = _settleQueue[_settleHead];
        _settleHead = (_settleHead + 1) % _settleQueue.Length;
        _settleCount--;
        return part;
    }
}
