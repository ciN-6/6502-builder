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
/// By default the bench does not model supplies: a placed part is always powered. A bench made with
/// <c>modelsSupplies</c> powers a part as the engine does: only while its <see cref="PinKind.Power"/> pins are
/// at 1 and its <see cref="PinKind.Ground"/> pins at 0; off, its pins are released and its pending events dropped.
/// </para>
/// <para>
/// A part's contacts and resistors (<see cref="PartData.Contacts"/>, <see cref="PartData.Resistors"/>) join the
/// nets its pins are wired to by the contract's rule (<see cref="NetLinks"/>): nets a made contact joins act as one
/// and read the same value, and a resistor brings a level, weak, to a net no strong driver holds. A part with no
/// chip, such as a resistor or a push-button, is placed with none.
/// </para>
/// <para>
/// Its analog nets are the engine's (<see cref="AnalogNets"/>): analog elements (<see cref="PartData.AnalogElements"/>),
/// analog pins and the resistors that lead to them give nets a voltage, read with <see cref="Voltage"/>, and
/// <see cref="Current"/> gives an element's. What the bench drives strongly is perfect, like a supply's rail.
/// </para>
/// <para>
/// An element with a limit (<see cref="PartData.MaxAmperes"/>) builds up its overload as in the engine
/// (<see cref="ElementOverload"/>, read with <see cref="Overload"/>) and burns out at its exact instant while
/// <see cref="Advance"/> runs: an open circuit from then on (<see cref="IsBurnt"/>).
/// </para>
/// <para>
/// A part that is a supply (<see cref="PartData.SupplyAt"/>) is overloaded while a net its strongly driven pins are on is also
/// driven at the other level by a pin of a supply, itself or another, as in the engine: it carries its short-circuit current,
/// builds up its overload (<see cref="SupplyOverload"/>) and burns out at its exact instant (<see cref="IsSupplyBurnt"/>),
/// its pins released and its chip deaf from then on. Hole groups held at a level are not modelled by the bench.
/// </para>
/// <para>
/// A part placed at a grade sees it (<see cref="IChipContext.Grade"/>); its controls start at 0 and
/// <see cref="SetControl(BenchPart, string, int)"/> operates them as the player would. A part with non-volatile memory
/// (<see cref="PartData.Content"/>) is placed erased, as a new one from the inventory, or with the bytes a test gives.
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

    private NetLinks _links = new(0, []);
    private NetDrivers[] _own = [];

    /// <summary>The analog nets, and what they need; <see langword="null"/> while no part has an analog element or an analog pin.</summary>
    private AnalogNets? _analog;
    private NetSources[] _outputs = [];

    private readonly bool _modelsSupplies;

    /// <summary>A voltage, a link or a source moved: the currents of the elements with a limit are to work out again.</summary>
    private bool _currentsMoved;

    /// <summary>When the next element burns out, if nothing changes until then.</summary>
    private long _nextBurn = ElementOverload.Never;

    /// <summary>When the next supply burns out, if nothing changes until then.</summary>
    private long _nextSupplyBurn = ElementOverload.Never;

    /// <summary>Starts an empty bench at time 0, its random source drawn from the seed.</summary>
    /// <param name="seed">The seed of its random source.</param>
    /// <param name="modelsSupplies">
    /// Whether a part is powered only while its supply pins are at the right level, as in the engine; otherwise,
    /// the default, a placed part is always powered.
    /// </param>
    public PartTestBench(ulong seed, bool modelsSupplies = false)
    {
        _random = new SeededRandom(seed);
        _modelsSupplies = modelsSupplies;
    }

    /// <summary>The simulated time, in nanoseconds.</summary>
    public long Now { get; private set; }

    /// <summary>Adds a net, driven by no one.</summary>
    public BenchNet AddNet()
    {
        _nets.Add(new NetState());
        _dirtyNets.EnsureCapacity(_nets.Count);
        _changedNets.EnsureCapacity(_nets.Count);
        Array.Resize(ref _own, _nets.Count);
        Array.Resize(ref _outputs, _nets.Count);
        LinkNets();
        return new BenchNet(_nets.Count - 1);
    }

    /// <summary>
    /// Places a part with its pins wired to nothing and settles it: it is powered on at once
    /// (<see cref="IChip.OnPowerOn"/>), unless the bench models supplies and the part has supply pins, which are
    /// not yet at the right level.
    /// </summary>
    /// <param name="data">The part's data.</param>
    /// <param name="chip">Its chip; <see langword="null"/> for a part with none, such as a resistor.</param>
    /// <param name="grade">The id of the grade it is placed at; none by default, or the part has no grades.</param>
    /// <param name="content">
    /// For a part with non-volatile memory, its bytes, as many as <see cref="PartData.Content"/> says, copied; none, the
    /// default, for an erased chip.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The part has no such grade, or bytes are given for a part with no content or of another size than its content.
    /// </exception>
    public BenchPart Place(PartData data, IChip? chip, string? grade = null, byte[]? content = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        GradeData? placedGrade = null;
        if (grade is not null)
            placedGrade = data.Grade(grade) ?? throw new ArgumentException($"'{data.Id}' has no grade '{grade}'.", nameof(grade));

        byte[] bytes = [];
        if (data.Content is { } declared)
        {
            if (content is not null && content.Length != declared.Size)
                throw new ArgumentException($"'{data.Id}' holds {declared.Size} bytes, not {content.Length}.", nameof(content));
            bytes = content is null ? declared.NewErased() : [.. content];
        }
        else if (content is not null)
            throw new ArgumentException($"'{data.Id}' holds no content.", nameof(content));

        var part = new PlacedPart(this, _parts.Count, data, chip, placedGrade, bytes);
        _parts.Add(part);
        _partsToSettle.EnsureCapacity(_parts.Count);
        _events.EnsureCapacity(_parts.Count * EventsReservedPerPart);
        QueueToSettle(part);
        Settle();
        return new BenchPart(part.Index);
    }

    /// <summary>
    /// Operates one of a part's controls, by its id, as the player would: sets its value and, while the part is
    /// powered, tells its chip (<see cref="IChip.OnControlChanged"/>), then settles. Setting the value it already
    /// has does nothing.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="controlId">The control's id, as the part's data declares it.</param>
    /// <param name="value">For a selector the index of its position, for a switch or a push-button 1 for on, 0 for off.</param>
    /// <exception cref="ArgumentException">The part has no such control.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The control takes no such value.</exception>
    public void SetControl(BenchPart part, string controlId, int value)
    {
        var placed = _parts[part.Index];
        var index = placed.Data.ControlIndex(controlId);
        if (index < 0)
            throw new ArgumentException($"'{placed.Data.Id}' has no control '{controlId}'.", nameof(controlId));
        if (value < 0 || value >= placed.Data.Controls[index].ValueCount)
            throw new ArgumentOutOfRangeException(nameof(value), value, $"The control '{controlId}' takes values 0 to {placed.Data.Controls[index].ValueCount - 1}.");
        if (placed.Controls[index] == value) return;

        placed.Controls[index] = value;
        foreach (var (control, link) in placed.SwitchedLinks)
        {
            if (control != index) continue;
            _links.SetClosed(link, value != 0);
            MarkDirty(_links.Links[link].FirstNet);
            MarkDirty(_links.Links[link].SecondNet);
            if (_analog is null) continue;

            // Nets behind the contact may turn analog, or stop being so.
            _analog.FindAnalogNets();
            foreach (var net in _links.Neighbourhood(_links.Links[link].FirstNet))
                MarkDirty(net);
        }
        foreach (var (control, link, resistor) in placed.VariableLinks)
        {
            if (control != index) continue;
            // A knob changes a resistance: the nets it joins are solved again, nothing is linked anew.
            _currentsMoved = true;
            _links.SetOhms(link, resistor.OhmsAt(value, placed.Data.Controls[index].ValueCount));
            foreach (var net in _links.Neighbourhood(_links.Links[link].FirstNet))
                MarkDirty(net);
        }
        if (placed.IsOn)
            placed.Chip?.OnControlChanged(placed, index);
        Settle();
    }

    /// <summary>The value a control of a part is set to, by its id.</summary>
    /// <exception cref="ArgumentException">The part has no such control.</exception>
    public int ControlValue(BenchPart part, string controlId)
    {
        var placed = _parts[part.Index];
        var index = placed.Data.ControlIndex(controlId);
        if (index < 0)
            throw new ArgumentException($"'{placed.Data.Id}' has no control '{controlId}'.", nameof(controlId));
        return placed.Controls[index];
    }

    /// <summary>
    /// A part's reading, as its chip last wrote it (<see cref="IChipContext.Reading"/>), field after field as its data's
    /// <see cref="PartData.Reading"/> lays them out; empty for a part with no reading. Valid until the bench runs again.
    /// </summary>
    public ReadOnlySpan<double> Reading(BenchPart part) => _parts[part.Index].Reading;

    /// <summary>A visual channel's value, by its id, as the part's chip last set it (<see cref="IChipContext.SetVisual"/>); 0 until then.</summary>
    /// <exception cref="ArgumentException">The part has no such visual channel.</exception>
    public double Visual(BenchPart part, string channelId) => _parts[part.Index].Visual(VisualIndex(part, channelId));

    /// <summary>
    /// A visual channel's value, by its id, summed over simulated time since the part was placed, in value × nanoseconds.
    /// The difference of two sums over the time between them is the value's average over that window, as the view shows
    /// it: an LED's brightness over a frame.
    /// </summary>
    /// <exception cref="ArgumentException">The part has no such visual channel.</exception>
    public double VisualSum(BenchPart part, string channelId) => _parts[part.Index].VisualSum(VisualIndex(part, channelId));

    private int VisualIndex(BenchPart part, string channelId)
    {
        var channels = _parts[part.Index].Data.VisualChannels;
        for (var c = 0; c < channels.Count; c++)
        {
            if (channels[c].Id == channelId) return c;
        }
        throw new ArgumentException($"'{_parts[part.Index].Data.Id}' has no visual channel '{channelId}'.", nameof(channelId));
    }

    /// <summary>Whether the part is powered: always, unless the bench models supplies.</summary>
    public bool IsPowered(BenchPart part) => _parts[part.Index].IsOn;

    /// <summary>
    /// Places the two ends of a part's probe, by its id: from now on the chip is told each change of the voltage at its tip
    /// (<see cref="IChip.OnSignal"/>), with the shape given, after first being told to read it again. The span is what
    /// <see cref="IChipContext.ProbeSpanMils"/> answers, −1 for an end planted nowhere; the probe is grounded while its ground
    /// pin is on a net at 0.
    /// </summary>
    /// <exception cref="ArgumentException">The part has no such probe.</exception>
    public void SetProbe(BenchPart part, string probeId, double spanMils, EdgeShape shape)
    {
        var placed = _parts[part.Index];
        var probe = ProbeIndex(placed, probeId);
        placed.ProbeSpans[probe] = spanMils;
        placed.ProbeShapes[probe] = shape;
        placed.ProbeVolts[probe] = double.NaN;
        placed.ProbeSet[probe] = true;
        Settle();
    }

    /// <summary>Hands a powered part's chip an edge on one of its probes, by its id, whatever its tip is wired to, and settles.</summary>
    /// <exception cref="ArgumentException">The part has no such probe.</exception>
    public void Signal(BenchPart part, string probeId, SignalEdge edge)
    {
        var placed = _parts[part.Index];
        var probe = ProbeIndex(placed, probeId);
        if (placed.IsOn)
            placed.Chip!.OnSignal(placed, probe, in edge);
        Settle();
    }

    /// <summary>
    /// Hands a powered part's chip a false pulse on one of its pins (<see cref="IChip.OnFalsePulse"/>), such as the one the
    /// engine gives for ground bounce, and settles. The bench works out no ground bounce by itself.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    public void FalsePulse(BenchPart part, int pin)
    {
        var placed = _parts[part.Index];
        placed.CheckPin(pin);
        if (placed.IsOn)
            placed.Chip?.OnFalsePulse(placed, pin);
        Settle();
    }

    private static int ProbeIndex(PlacedPart part, string probeId)
    {
        for (var i = 0; i < part.Data.Probes.Count; i++)
        {
            if (part.Data.Probes[i].Id == probeId) return i;
        }
        throw new ArgumentException($"'{part.Data.Id}' has no probe '{probeId}'.", nameof(probeId));
    }

    /// <summary>Tells each probe set whose tip changed voltage.</summary>
    private void TellProbes()
    {
        foreach (var part in _parts)
        {
            if (!part.IsOn) continue;
            for (var probe = 0; probe < part.ProbeSet.Length; probe++)
            {
                if (!part.ProbeSet[probe]) continue;
                var volts = part.Voltage(part.Data.Probes[probe].TipPin);
                var before = part.ProbeVolts[probe];
                if (Math.Abs(volts - before) <= AnalogNets.VoltsTolerance) continue;
                part.ProbeVolts[probe] = volts;
                var edge = new SignalEdge(Now, double.IsNaN(before) ? volts : before, volts, part.ProbeShapes[probe]);
                part.Chip!.OnSignal(part, probe, in edge);
            }
        }
    }

    /// <summary>Wires a pin, by its number, to a net, and settles.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    /// <exception cref="InvalidOperationException">The pin is already wired.</exception>
    public void Connect(BenchPart part, int pin, BenchNet net)
    {
        var placed = _parts[part.Index];
        placed.CheckPin(pin);
        if (!placed.Data.HasLeg(pin))
            throw new ArgumentException($"Pin {pin} of '{placed.Data.Id}' has no leg to wire.", nameof(pin));
        var state = _nets[net.Index];
        if (placed.NetOfPin[pin - 1] != Unwired)
            throw new InvalidOperationException($"Pin {pin} of '{placed.Data.Id}' is already wired.");

        placed.NetOfPin[pin - 1] = net.Index;
        placed.ReachedNetOfPin[pin - 1] = net.Index;
        state.Pins.Add(new PinRef(placed.Index, pin));
        MarkDirty(net.Index);
        if (_analog is not null || placed.Data.Contacts.Count > 0 || placed.Data.Resistors.Count > 0 || placed.HasAnalogPins)
            LinkNets();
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

    /// <summary>The voltage of a net, as a chip reads it (<see cref="IChipContext.Voltage"/>): the nominal one of its value for a net that is not analog.</summary>
    public double Voltage(BenchNet net) => VoltageOfNet(net.Index);

    /// <summary>
    /// The current of one of a part's analog elements, in amperes, as its chip reads it (<see cref="IChipContext.Current"/>),
    /// by its index in <see cref="PartData.AnalogElements"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such element.</exception>
    public double Current(BenchPart part, int element) => _parts[part.Index].Current(element);

    /// <summary>
    /// The overload of one of a part's elements, by its number (<see cref="PartData.ElementCount"/>), from 0 to 1, at which it
    /// burns out; 0 for one that never does, and for one that did.
    /// </summary>
    /// <exception cref="IndexOutOfRangeException">The part has no such element.</exception>
    public double Overload(BenchPart part, int element) =>
        _parts[part.Index] is var placed && !placed.Burnt[element] && placed.Overloads[element] is { } overload ? overload.At(Now) : 0;

    /// <summary>Whether one of a part's elements burnt out, by its number (<see cref="PartData.ElementCount"/>).</summary>
    /// <exception cref="IndexOutOfRangeException">The part has no such element.</exception>
    public bool IsBurnt(BenchPart part, int element) => _parts[part.Index].Burnt[element];

    /// <summary>
    /// A supply's overload, from 0 to 1, at which it burns out (<see cref="SupplyData"/>): it builds up while a net its pins drive
    /// is driven at the other level by a supply and never goes down; 1 once burnt out, 0 for a part that is no supply.
    /// </summary>
    public double SupplyOverload(BenchPart part) =>
        _parts[part.Index] is { SupplyOverload: { } overload } placed ? (placed.SupplyBurnt ? 1 : overload.At(Now)) : 0;

    /// <summary>Whether a supply burnt out from a short: it drives nothing, and its chip hears nothing, from then on.</summary>
    public bool IsSupplyBurnt(BenchPart part) => _parts[part.Index].SupplyBurnt;

    private double VoltageOfNet(int net) => _analog is null ? AnalogNets.NominalVolts(_nets[net].Value) : _nets[net].Volts;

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
        while (true)
        {
            // What burns out at an instant burns before the events due at it, as in the engine.
            var nextBurn = Math.Min(_nextBurn, _nextSupplyBurn);
            if (nextBurn <= target && !_events.HasDueBefore(nextBurn))
            {
                Now = nextBurn;
                if (_nextBurn <= Now)
                    BurnOutDue();
                if (_nextSupplyBurn <= Now)
                    BurnSuppliesDue();
                Settle();
                continue;
            }
            if (!_events.TryDequeueDue(target, out var due)) break;

            Now = due.Time;
            var part = _parts[due.Part];
            if (due.Generation != part.Generation) continue;
            part.Chip!.OnScheduledEvent(part, due.EventId);
            Settle();
        }
        Now = target;
    }

    private void Settle()
    {
        SettleNets();
        FollowSupplies();
        TellProbes();
        if (!_currentsMoved) return;

        _currentsMoved = false;
        foreach (var part in _parts)
        {
            for (var e = 0; e < part.Overloads.Length; e++)
            {
                if (!part.Burnt[e])
                    part.Overloads[e]?.Follow(part.Flow(e), Now);
            }
        }
        FindNextBurn();
    }

    /// <summary>Gives each supply the current it now carries: its short-circuit current while a net it drives is driven at the other level by a supply.</summary>
    private void FollowSupplies()
    {
        var moved = false;
        foreach (var part in _parts)
        {
            if (part.Supply is not { } supply || part.SupplyBurnt) continue;
            var shorted = IsSupplyShorted(part);
            if (shorted == part.SupplyShorted) continue;
            part.SupplyShorted = shorted;
            part.SupplyOverload!.Follow(shorted ? supply.ShortCircuitAmperes : 0, Now);
            moved = true;
        }
        if (moved)
            FindNextSupplyBurn();
    }

    private bool IsSupplyShorted(PlacedPart part)
    {
        for (var pin = 0; pin < part.Drives.Length; pin++)
        {
            var net = part.NetOfPin[pin];
            if (net == Unwired || part.Drives[pin] is not (NetValue.Strong0 or NetValue.Strong1)) continue;
            if (OtherLevelIsDriven(net, part.Drives[pin] != NetValue.Strong1))
                return true;
        }
        return false;
    }

    private bool OtherLevelIsDriven(int net, bool high)
    {
        var linked = _links.IsLinked(net);
        var joined = linked ? _links.JoinedNets(net) : [];
        foreach (var supply in _parts)
        {
            if (supply.Supply is null || supply.SupplyBurnt) continue;
            for (var pin = 0; pin < supply.Drives.Length; pin++)
            {
                var other = supply.NetOfPin[pin];
                if (other == Unwired || supply.Drives[pin] != (high ? NetValue.Strong1 : NetValue.Strong0)) continue;
                if (other == net || (linked && joined.Contains(other)))
                    return true;
            }
        }
        return false;
    }

    private void FindNextSupplyBurn()
    {
        _nextSupplyBurn = ElementOverload.Never;
        foreach (var part in _parts)
        {
            if (part.SupplyOverload is { } overload && !part.SupplyBurnt)
                _nextSupplyBurn = Math.Min(_nextSupplyBurn, overload.BurnsAt);
        }
    }

    /// <summary>Burns out every supply whose instant has come, together: its pins let go, its chip hears nothing, its visuals go out.</summary>
    private void BurnSuppliesDue()
    {
        foreach (var part in _parts)
        {
            if (part.SupplyOverload is not { } overload || part.SupplyBurnt || overload.BurnsAt > Now) continue;
            part.SupplyBurnt = true;
            part.SupplyShorted = false;
            part.IsOn = false;
            part.Generation++;
            part.ReleaseAll();
            part.ClearVisuals();
        }
        FindNextSupplyBurn();
    }

    private void FindNextBurn()
    {
        _nextBurn = ElementOverload.Never;
        foreach (var part in _parts)
        {
            for (var e = 0; e < part.Overloads.Length; e++)
            {
                if (!part.Burnt[e] && part.Overloads[e] is { } overload)
                    _nextBurn = Math.Min(_nextBurn, overload.BurnsAt);
            }
        }
    }

    /// <summary>Burns out every element whose instant has come: each an open circuit from now on.</summary>
    private void BurnOutDue()
    {
        foreach (var part in _parts)
        {
            for (var e = 0; e < part.Overloads.Length; e++)
            {
                if (part.Burnt[e] || part.Overloads[e] is not { } overload || overload.BurnsAt > Now) continue;
                part.Burnt[e] = true;
                QueueToSettle(part);
            }
        }
        _nextBurn = ElementOverload.Never;
        _currentsMoved = true;
        LinkNets();
    }

    private void SettleNets()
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
                Settle(part);
            }
        }
    }

    /// <summary>
    /// One of the part's nets changed, or it was just placed: switch it on or off if its supply came or went,
    /// otherwise tell it, if it is on.
    /// </summary>
    private void Settle(PlacedPart part)
    {
        if (part.Chip is null || part.SupplyBurnt) return;
        var supplyIsRight = !_modelsSupplies || part.SupplyIsRight();
        if (supplyIsRight && !part.IsOn)
        {
            part.IsOn = true;
            part.Generation++;
            part.ReleaseAll();
            part.Chip.OnPowerOn(part);
            part.Chip.OnInputsChanged(part);
        }
        else if (!supplyIsRight && part.IsOn)
        {
            part.IsOn = false;
            part.Generation++;
            part.ReleaseAll();
        }
        else if (part.IsOn)
        {
            part.Chip.OnInputsChanged(part);
        }
    }

    /// <summary>The nets that changed in the last round go X, and settling stops.</summary>
    private void GiveUpOnChangingNets()
    {
        _currentsMoved = true;
        for (var i = 0; i < _changedNets.Count; i++)
        {
            _nets[_changedNets[i]].Value = NetValue.X;
            if (_analog is not null && !_analog.IsAnalog(_changedNets[i]))
                _nets[_changedNets[i]].Volts = AnalogNets.NominalVolts(NetValue.X);
        }

        while (_partsToSettle.Count > 0)
            _parts[_partsToSettle.Dequeue()].QueuedToSettle = false;
    }

    private void ResolveDirtyNets()
    {
        _changedNets.Clear();

        // A net's drivers reach the nets linked to it: they are resolved again with it. From an analog net, the calculation
        // of the voltages says how far.
        for (var i = 0; i < _dirtyNets.Count; i++)
        {
            if (_analog is not null && _analog.IsAnalog(_dirtyNets[i])) continue;
            foreach (var linked in _links.Neighbourhood(_dirtyNets[i]))
            {
                if (_analog is null || !_analog.IsAnalog(linked))
                    MarkDirty(linked);
            }
        }

        for (var i = 0; i < _dirtyNets.Count; i++)
        {
            var state = _nets[_dirtyNets[i]];
            var drivers = new NetDrivers();
            drivers.Add(state.BenchDrive);
            for (var p = 0; p < state.Pins.Count; p++)
            {
                var pin = state.Pins[p];
                drivers.Add(_parts[pin.Part].Drives[pin.Pin - 1]);
            }
            _own[_dirtyNets[i]] = drivers;
        }
        if (_analog is not null)
            SolveDirtyAnalogNets(_analog);

        for (var i = 0; i < _dirtyNets.Count; i++)
        {
            var state = _nets[_dirtyNets[i]];
            state.Dirty = false;

            var isAnalog = _analog is not null && _analog.IsAnalog(_dirtyNets[i]);
            var value = isAnalog
                ? _analog!.Value(_dirtyNets[i], _links.Joined(_dirtyNets[i], _own))
                : _links.Resolve(_dirtyNets[i], _own);
            if (_analog is not null)
                SetVolts(state, isAnalog ? _analog.Volts(_dirtyNets[i]) : AnalogNets.NominalVolts(value));
            if (value == state.Value) continue;

            _currentsMoved = true;
            state.Value = value;
            _changedNets.Add(_dirtyNets[i]);
            for (var p = 0; p < state.Pins.Count; p++)
                QueueToSettle(_parts[state.Pins[p].Part]);
        }
        _dirtyNets.Clear();
    }

    /// <summary>
    /// Works out the voltages that follow from the dirty analog nets and marks dirty every net they reach. Each group of
    /// nets is worked out once.
    /// </summary>
    private void SolveDirtyAnalogNets(AnalogNets analog)
    {
        var changed = _dirtyNets.Count;
        for (var i = 0; i < changed; i++)
        {
            if (analog.IsAnalog(_dirtyNets[i]))
                _outputs[_dirtyNets[i]] = OutputsOn(_nets[_dirtyNets[i]]);
        }
        for (var i = 0; i < changed; i++)
        {
            var net = _dirtyNets[i];
            if (_nets[net].Solved || !analog.IsAnalog(net)) continue;
            foreach (var solved in analog.Solve(net, _outputs))
            {
                _nets[solved].Solved = true;
                MarkDirty(solved);
            }
        }
        for (var i = 0; i < _dirtyNets.Count; i++)
            _nets[_dirtyNets[i]].Solved = false;
    }

    /// <summary>What the bench and the pins on a net bring to it in volts.</summary>
    private NetSources OutputsOn(NetState state)
    {
        var outputs = new NetSources();
        outputs.Add(state.BenchDrive, 0);
        for (var p = 0; p < state.Pins.Count; p++)
        {
            var (part, pin) = state.Pins[p];
            outputs.Add(_parts[part].Drives[pin - 1], _parts[part].OutputOhms[pin - 1]);
        }
        return outputs;
    }

    /// <summary>Sets a net's voltage, unless it moved too little to count, and calls the parts that read it in volts.</summary>
    private void SetVolts(NetState state, double volts)
    {
        if (Math.Abs(volts - state.Volts) <= AnalogNets.VoltsTolerance) return;
        state.Volts = volts;
        _currentsMoved = true;
        for (var p = 0; p < state.Pins.Count; p++)
        {
            var part = _parts[state.Pins[p].Part];
            if (part.ReadsVolts[state.Pins[p].Pin - 1])
                QueueToSettle(part);
        }
    }

    /// <summary>A chip changed a source element of its part: its net follows, and the chip hears of the current it now has.</summary>
    private void SetSource(PlacedPart part, int element, int net)
    {
        if (_analog is null || net == Unwired || part.Burnt[element]) return;
        _currentsMoved = true;
        _analog.SetSource(part.SourceOfElement[element], part.ElementSiemens[element], part.ElementVolts[element]);
        MarkDirty(net);
        QueueToSettle(part);
    }

    /// <summary>
    /// Links the nets anew from the contacts, resistors and analog elements of every part whose pins are wired, keeping
    /// which contacts each control makes, and marks every net to resolve again. Allocates, as wiring does.
    /// </summary>
    private void LinkNets()
    {
        var links = new List<NetLink>();
        var closed = new List<bool>();
        var burnt = new List<int>();
        _currentsMoved = true;
        var sources = new List<AnalogSource>();
        var analogPins = new List<int>();
        foreach (var part in _parts)
        {
            part.SwitchedLinks.Clear();
            part.VariableLinks.Clear();

            // Pins its contacts always join are one node, reached by whichever of them is wired.
            var node = new int[part.Data.Pins.Count];
            for (var pin = 0; pin < node.Length; pin++)
                node[pin] = pin;
            int Find(int pin) => node[pin] == pin ? pin : node[pin] = Find(node[pin]);
            foreach (var contact in part.Data.Contacts)
            {
                if (contact.ControlId is not null) continue;
                for (var c = 1; c < contact.Pins.Count; c++)
                    node[Find(contact.Pins[c] - 1)] = Find(contact.Pins[0] - 1);
            }
            var netOfNode = new int[node.Length];
            Array.Fill(netOfNode, Unwired);
            for (var pin = 0; pin < node.Length; pin++)
            {
                var net = part.NetOfPin[pin];
                if (net == Unwired) continue;
                var root = Find(pin);
                if (netOfNode[root] == Unwired)
                    netOfNode[root] = net;
                else if (netOfNode[root] != net)
                    Add(netOfNode[root], net, NetLinkKind.Contact, -1);
            }
            int NetOf(int pin) => netOfNode[Find(pin - 1)];
            for (var pin = 0; pin < node.Length; pin++)
                part.ReachedNetOfPin[pin] = NetOf(pin + 1);

            foreach (var contact in part.Data.Contacts)
            {
                if (contact.ControlId is null) continue;
                var control = part.Data.ControlIndex(contact.ControlId);
                for (var c = 1; c < contact.Pins.Count; c++)
                    Add(NetOf(contact.Pins[0]), NetOf(contact.Pins[c]), NetLinkKind.Contact, control);
            }
            for (var r = 0; r < part.Data.Resistors.Count; r++)
            {
                var resistor = part.Data.Resistors[r];
                AddElement(part.Data.AnalogElements.Count + r, NetOf(resistor.FirstPin), NetOf(resistor.SecondPin), NetLinkKind.Resistor, resistor.Ohms);
            }
            for (var e = 0; e < part.Data.AnalogElements.Count; e++)
            {
                if (part.Data.AnalogElements[e] is OneWayElementData oneWay)
                    AddElement(e, NetOf(oneWay.Anode), NetOf(oneWay.Cathode), NetLinkKind.OneWay, oneWay.Ohms, oneWay.ThresholdVolts);
                if (part.Data.AnalogElements[e] is VariableResistorData variable)
                {
                    var knob = part.Data.ControlIndex(variable.ControlId);
                    var (firstEnd, secondEnd) = (NetOf(variable.FirstPin), NetOf(variable.SecondPin));
                    if (firstEnd != Unwired && secondEnd != Unwired && firstEnd != secondEnd)
                    {
                        part.VariableLinks.Add((knob, links.Count, variable));
                        analogPins.Add(firstEnd);
                        analogPins.Add(secondEnd);
                    }
                    AddElement(e, firstEnd, secondEnd, NetLinkKind.Resistor, variable.OhmsAt(part.Controls[knob], part.Data.Controls[knob].ValueCount));
                }
                if (part.Data.AnalogElements[e] is not SourceElementData source || NetOf(source.Pin) == Unwired) continue;
                part.SourceOfElement[e] = sources.Count;
                sources.Add(new AnalogSource(NetOf(source.Pin), part.Burnt[e] ? 0 : part.ElementSiemens[e], part.ElementVolts[e]));
            }
            foreach (var pin in part.Data.Pins)
            {
                if (pin.Kind == PinKind.Analog && NetOf(pin.Number) != Unwired)
                    analogPins.Add(NetOf(pin.Number));
            }

            void AddElement(int element, int first, int second, NetLinkKind kind, double ohms, double threshold = 0)
            {
                var before = links.Count;
                Add(first, second, kind, -1, ohms, threshold);
                if (part.Burnt[element] && links.Count > before)
                    burnt.Add(before);
            }

            void Add(int first, int second, NetLinkKind kind, int control, double ohms = 0, double threshold = 0)
            {
                if (first == Unwired || second == Unwired || first == second) return;
                if (control >= 0)
                    part.SwitchedLinks.Add((control, links.Count));
                closed.Add(control < 0 || part.Controls[control] != 0);
                links.Add(new NetLink(first, second, kind, ohms, threshold));
            }
        }

        _links = new NetLinks(_nets.Count, links);
        for (var l = 0; l < links.Count; l++)
        {
            if (links[l].Kind == NetLinkKind.Contact)
                _links.SetClosed(l, closed[l]);
        }
        foreach (var link in burnt)
            _links.Open(link);

        // A bench that never had an analog net keeps to levels; its nets' voltages are then those of their values.
        var startsAnalog = _analog is null;
        _analog = sources.Count > 0 || analogPins.Count > 0 || links.Any(link => link.Kind == NetLinkKind.OneWay)
            ? new AnalogNets(_links, sources, analogPins)
            : null;
        if (_analog is not null && startsAnalog)
        {
            foreach (var state in _nets)
                state.Volts = AnalogNets.NominalVolts(state.Value);
        }
        for (var net = 0; net < _nets.Count; net++)
            MarkDirty(net);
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
        if (part.QueuedToSettle || part.Chip is null) return;
        part.QueuedToSettle = true;
        _partsToSettle.Enqueue(part.Index);
    }

    private readonly record struct PinRef(int Part, int Pin);

    private sealed class NetState
    {
        public readonly List<PinRef> Pins = [];
        public NetValue BenchDrive;
        public NetValue Value;
        public double Volts;
        public bool Solved;
        public bool Dirty;
    }

    /// <summary>A placed part, and the context it is handed: one per part, made when it is placed.</summary>
    private sealed class PlacedPart : IChipContext
    {
        private readonly PartTestBench _bench;

        public PlacedPart(PartTestBench bench, int index, PartData data, IChip? chip, GradeData? grade, byte[] content)
        {
            _bench = bench;
            _content = content;
            Index = index;
            Data = data;
            Chip = chip;
            Grade = grade;
            Drives = new NetValue[data.Pins.Count];
            NetOfPin = new int[data.Pins.Count];
            OutputOhms = [.. data.Pins.Select(pin => pin.OutputOhms)];
            HasAnalogPins = data.AnalogElements.Count > 0 || data.Pins.Any(pin => pin.Kind == PinKind.Analog);
            ReadsVolts = [.. data.Pins.Select(pin =>
                pin.Kind is PinKind.Analog or PinKind.Passive || data.AnalogElements.Any(element => element.Pins.Contains(pin.Number)))];
            ElementSiemens = [.. data.AnalogElements.Select(element => element is SourceElementData source ? source.Siemens : 0)];
            ElementVolts = [.. data.AnalogElements.Select(element => element is SourceElementData source ? source.Volts : 0)];
            SourceOfElement = new int[data.AnalogElements.Count];
            Burnt = new bool[data.ElementCount];
            Overloads = [.. Enumerable.Range(0, data.ElementCount).Select(element => data.MaxAmperes(element) is { } limit ? new ElementOverload(limit) : null)];
            Supply = data.SupplyAt(grade?.Id);
            SupplyOverload = Supply is null ? null : new ElementOverload(Supply.MaxAmperes);
            Array.Fill(NetOfPin, Unwired);
            ReachedNetOfPin = [.. NetOfPin];
            Controls = [.. data.Controls.Select(control => control.InitialValue)];
            ProbeSpans = [.. data.Probes.Select(_ => -1.0)];
            ProbeShapes = new EdgeShape[data.Probes.Count];
            ProbeVolts = new double[data.Probes.Count];
            ProbeSet = new bool[data.Probes.Count];
            _reading = new double[data.Reading?.Size ?? 0];
            _visuals = new double[data.VisualChannels.Count];
            _visualSince = new long[_visuals.Length];
            _visualSums = new double[_visuals.Length];
            Array.Fill(_visualSince, bench.Now);
        }

        private readonly double[] _reading;
        private readonly byte[] _content;
        private readonly double[] _visuals;
        private readonly long[] _visualSince;
        private readonly double[] _visualSums;

        public double[] ProbeSpans { get; }
        public EdgeShape[] ProbeShapes { get; }

        /// <summary>The voltage last told of each probe; NaN while it is only to be read again.</summary>
        public double[] ProbeVolts { get; }

        public bool[] ProbeSet { get; }

        public double ProbeSpanMils(int probe) => ProbeSpans[probe];

        public bool ProbeIsGrounded(int probe)
        {
            var net = NetOfPin[Data.Probes[probe].GroundPin - 1];
            return net != Unwired && _bench._nets[net].Value.IsLow();
        }

        public void SetVisual(int channel, double value)
        {
            if ((uint)channel >= (uint)_visuals.Length)
                ThrowNoSuchVisual(channel);
            _visualSums[channel] += _visuals[channel] * (_bench.Now - _visualSince[channel]);
            _visuals[channel] = value;
            _visualSince[channel] = _bench.Now;
        }

        public double Visual(int channel) => _visuals[channel];

        /// <summary>What it is when it is a supply at its grade.</summary>
        public SupplyData? Supply { get; }

        public ElementOverload? SupplyOverload { get; }

        public bool SupplyShorted { get; set; }

        public bool SupplyBurnt { get; set; }

        public void ClearVisuals()
        {
            for (var channel = 0; channel < _visuals.Length; channel++)
                SetVisual(channel, 0);
        }

        public double VisualSum(int channel) => _visualSums[channel] + _visuals[channel] * (_bench.Now - _visualSince[channel]);

        public Span<double> Reading => _reading;

        public ReadOnlySpan<byte> Content => _content;

        public int Index { get; }
        public PartData Data { get; }
        public IChip? Chip { get; }

        /// <summary>The links its contacts made by a control are, as (control index, link index).</summary>
        public List<(int Control, int Link)> SwitchedLinks { get; } = [];

        /// <summary>The links its variable resistors are, each with the knob that sets it and the resistor.</summary>
        public List<(int Control, int Link, VariableResistorData Resistor)> VariableLinks { get; } = [];
        public NetValue[] Drives { get; }
        public double[] OutputOhms { get; }

        /// <summary>Whether the part is called when the voltage of each pin changes, not only its value.</summary>
        public bool[] ReadsVolts { get; }

        /// <summary>Whether it makes a net it is wired to analog.</summary>
        public bool HasAnalogPins { get; }

        /// <summary>The conductance and the equivalent voltage of each of its source elements; 0 for the others.</summary>
        public double[] ElementSiemens { get; }

        /// <inheritdoc cref="ElementSiemens"/>
        public double[] ElementVolts { get; }

        /// <summary>The number of each of its source elements among the bench's.</summary>
        public int[] SourceOfElement { get; }

        /// <summary>Whether each of its elements burnt out, by its number.</summary>
        public bool[] Burnt { get; }

        /// <summary>The overload of each of its elements, by its number; <see langword="null"/> for one that never burns out.</summary>
        public ElementOverload?[] Overloads { get; }

        /// <summary>The current through one of its elements, by its number, resistors included; 0 once it burnt out.</summary>
        public double Flow(int element)
        {
            if (element < Data.AnalogElements.Count) return Current(element);
            var resistor = Data.Resistors[element - Data.AnalogElements.Count];
            var (first, second) = (ReachedNetOfPin[resistor.FirstPin - 1], ReachedNetOfPin[resistor.SecondPin - 1]);
            return Burnt[element] || first == Unwired || second == Unwired ? 0 : (_bench.VoltageOfNet(first) - _bench.VoltageOfNet(second)) / resistor.Ohms;
        }
        public int[] NetOfPin { get; }

        /// <summary>The net each pin is on, by its own wire or by another pin a contact always joins to it.</summary>
        public int[] ReachedNetOfPin { get; }
        public bool QueuedToSettle { get; set; }
        public int[] Controls { get; }
        public bool IsOn { get; set; }
        public int Generation { get; set; }

        public GradeData? Grade { get; }

        public long Now => _bench.Now;

        public int Control(int index)
        {
            if ((uint)index >= (uint)Controls.Length)
                ThrowNoSuchControl(index);
            return Controls[index];
        }

        public bool SupplyIsRight()
        {
            for (var pin = 0; pin < Drives.Length; pin++)
            {
                var kind = Data.Pins[pin].Kind;
                if (kind is not (PinKind.Power or PinKind.Ground)) continue;
                var net = NetOfPin[pin];
                var value = net == Unwired ? NetValue.Z : _bench._nets[net].Value;
                if (kind == PinKind.Power ? !value.IsHigh() : !value.IsLow()) return false;
            }
            return true;
        }

        public void ReleaseAll()
        {
            for (var pin = 1; pin <= Drives.Length; pin++)
                Drive(pin, NetValue.Z);
            for (var e = 0; e < Data.AnalogElements.Count; e++)
            {
                if (Data.AnalogElements[e] is SourceElementData source)
                    SetElement(e, source.Siemens, source.Volts);
            }
        }

        public double Voltage(int pin)
        {
            CheckPin(pin);
            var net = ReachedNetOfPin[pin - 1];
            return net == Unwired ? 0 : _bench.VoltageOfNet(net);
        }

        public double Current(int element)
        {
            if ((uint)element >= (uint)Data.AnalogElements.Count)
                ThrowNoSuchElement(element);
            if (Burnt[element]) return 0;
            return Data.AnalogElements[element] switch
            {
                OneWayElementData oneWay when ReachedNetOfPin[oneWay.Anode - 1] != Unwired && ReachedNetOfPin[oneWay.Cathode - 1] != Unwired =>
                    oneWay.CurrentAt(Voltage(oneWay.Anode), Voltage(oneWay.Cathode)),
                SourceElementData source when ReachedNetOfPin[source.Pin - 1] != Unwired =>
                    ElementSiemens[element] * (ElementVolts[element] - Voltage(source.Pin)),
                VariableResistorData variable when ReachedNetOfPin[variable.FirstPin - 1] != Unwired && ReachedNetOfPin[variable.SecondPin - 1] != Unwired =>
                    (Voltage(variable.FirstPin) - Voltage(variable.SecondPin)) / variable.OhmsAt(Controls[Data.ControlIndex(variable.ControlId)], Data.Controls[Data.ControlIndex(variable.ControlId)].ValueCount),
                _ => 0,
            };
        }

        public void SetElement(int element, double siemens, double volts)
        {
            if ((uint)element >= (uint)Data.AnalogElements.Count || Data.AnalogElements[element] is not SourceElementData source)
            {
                ThrowNoSuchElement(element);
                return;
            }
            SourceElementData.Check(siemens, volts);
            if (ElementSiemens[element] == siemens && ElementVolts[element] == volts) return;

            ElementSiemens[element] = siemens;
            ElementVolts[element] = volts;
            _bench.SetSource(this, element, ReachedNetOfPin[source.Pin - 1]);
        }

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
            _bench._events.Enqueue(_bench.Now + delayNanoseconds, Index, Generation, eventId);
        }

        public void CheckPin(int pin)
        {
            if ((uint)(pin - 1) >= (uint)Drives.Length)
                ThrowNoSuchPin(pin);
        }

        private void ThrowNoSuchControl(int index) =>
            throw new ArgumentOutOfRangeException(nameof(index), index, $"'{Data.Id}' has {Controls.Length} controls.");

        private void ThrowNoSuchElement(int element) =>
            throw new ArgumentOutOfRangeException(nameof(element), element, $"'{Data.Id}' has {Data.AnalogElements.Count} analog elements, and only a source element changes.");

        private void ThrowNoSuchVisual(int channel) =>
            throw new ArgumentOutOfRangeException(nameof(channel), channel, $"'{Data.Id}' has {_visuals.Length} visual channels.");

        private void ThrowNoSuchPin(int pin) =>
            throw new ArgumentOutOfRangeException(nameof(pin), pin, $"'{Data.Id}' has pins 1 to {Drives.Length}.");
    }
}
