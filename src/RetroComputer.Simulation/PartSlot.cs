using RetroComputer.Modding;

namespace RetroComputer.Simulation;

/// <summary>
/// A part as the engine runs it, and the context its chip is handed: one per part, made when the part is
/// first compiled and kept, with its drives, for as long as the part stays in place.
/// </summary>
internal sealed class PartSlot : IChipContext, IObservedPart
{
    private const int Unwired = -1;

    private readonly SimulationEngine _engine;
    private readonly int[] _powerPins;
    private readonly int[] _groundPins;
    private readonly double[] _reading;
    private readonly ReadOnlyMemory<byte> _content;
    private readonly bool[] _passive;
    private readonly double[] _visuals;
    private readonly long[] _visualSince;
    private readonly IReadOnlyList<AnalogElementData> _elements;
    private readonly double[] _visualSums;

    public PartSlot(SimulationEngine engine, CircuitPart part)
    {
        _engine = engine;
        Id = part.Id;
        Data = part.Data;
        Chip = part.Chip;
        Grade = part.Grade;
        Controls = new int[part.Data.Controls.Count];
        for (var i = 0; i < Controls.Length; i++)
            Controls[i] = part.Data.Controls[i].InitialValue;
        if (part.Controls is { } controls)
        {
            if (controls.Count != Controls.Length)
                throw new ArgumentException($"'{part.Data.Id}' has {Controls.Length} controls, not {controls.Count}.", nameof(part));
            for (var i = 0; i < Controls.Length; i++)
                Controls[i] = controls[i];
        }
        _reading = new double[part.Data.Reading?.Size ?? 0];
        _visuals = new double[part.Data.VisualChannels.Count];
        _visualSince = new long[_visuals.Length];
        _visualSums = new double[_visuals.Length];
        Array.Fill(_visualSince, engine.Now);
        _content = ContentOf(part);
        Drives = new NetValue[part.Data.Pins.Count];
        Conflicting = new bool[Drives.Length];
        WholeBurnt = part.Burnt;
        Damage = Math.Clamp(part.Damage, 0, ChipDamage.Steps);
        Asked = new NetValue[part.Data.Pins.Count];
        CanHeat = ChipHeat.Heats(part.Data, part.Chip);
        ConflictSeen = new bool[Drives.Length];
        ConflictSince = new long[Drives.Length];
        ConflictTotal = new long[Drives.Length];
        ConflictEnded = new long[Drives.Length];
        Array.Fill(ConflictEnded, -SimulationEngine.ShortCircuitQuietNanoseconds);
        NetOfPin = new int[part.Data.Pins.Count];
        Array.Fill(NetOfPin, Unwired);

        var power = new List<int>();
        var ground = new List<int>();
        _passive = new bool[part.Data.Pins.Count];
        foreach (var pin in part.Data.Pins)
        {
            _passive[pin.Number - 1] = pin.Kind == PinKind.Passive;
            if (pin.Kind == PinKind.Power) power.Add(pin.Number - 1);
            else if (pin.Kind == PinKind.Ground) ground.Add(pin.Number - 1);
        }
        OutputOhms = new double[part.Data.Pins.Count];
        ReadsVolts = new bool[part.Data.Pins.Count];
        foreach (var pin in part.Data.Pins)
        {
            OutputOhms[pin.Number - 1] = pin.OutputOhms;
            ReadsVolts[pin.Number - 1] = pin.Kind is PinKind.Analog or PinKind.Passive;
        }
        _elements = part.Data.AnalogElements;
        ElementSiemens = new double[_elements.Count];
        ElementVolts = new double[_elements.Count];
        SourceOfElement = new int[_elements.Count];
        for (var e = 0; e < _elements.Count; e++)
        {
            foreach (var pin in _elements[e].Pins)
                ReadsVolts[pin - 1] = true;
            if (_elements[e] is SourceElementData source)
                (ElementSiemens[e], ElementVolts[e]) = (source.Siemens, source.Volts);
        }

        Burnt = new bool[part.Data.ElementCount];
        foreach (var element in part.BurntElements ?? [])
            Burnt[element] = true;
        LinkOfElement = new int[Burnt.Length];
        LimitOfElement = new int[Burnt.Length];
        Overloads = new ElementOverload?[Burnt.Length];
        for (var e = 0; e < Burnt.Length; e++)
        {
            if (part.Data.MaxAmperes(e) is { } maxAmperes)
                Overloads[e] = new ElementOverload(maxAmperes);
        }

        ProbeSpans = new double[part.Data.Probes.Count];
        _powerPins = [.. power];
        _groundPins = [.. ground];

        Supply = part.Data.SupplyAt(part.Grade?.Id);
        if (Supply is not null)
            SupplyOverload = new ElementOverload(Supply.MaxAmperes);
    }

    /// <summary>What the part is when it is a supply at its grade (<see cref="PartData.SupplyAt"/>); <see langword="null"/> for one that is not.</summary>
    public SupplyData? Supply { get; }

    /// <summary>How far a supply has come towards burning out from a short, the current it carries following <see cref="SupplyShorted"/>.</summary>
    public ElementOverload? SupplyOverload { get; private set; }

    /// <summary>The net of each hole group it holds at a level, as a supply; the engine sets them at each compilation.</summary>
    public int[] HeldNets { get; set; } = [];

    /// <summary>For each of <see cref="HeldNets"/>, whether it is held high (5 V) rather than low.</summary>
    public bool[] HeldHigh { get; set; } = [];

    /// <summary>Whether the supply carries its short-circuit current now: a net it holds is held at the other level by a supply.</summary>
    public bool SupplyShorted { get; set; }

    /// <summary>
    /// Burns the supply out: it holds and drives nothing from now on, a part burnt as a whole (<see cref="BurnWhole"/>), and what
    /// it shows (a power LED) goes out.
    /// </summary>
    public void BurnSupply()
    {
        BurnWhole();
        SupplyShorted = false;
        for (var channel = 0; channel < _visuals.Length; channel++)
            SetVisual(channel, 0);
    }

    public int Id { get; }
    public PartData Data { get; }
    public IChip? Chip { get; }

    public GradeData? Grade { get; }

    /// <summary>The value of each of its controls, in the order its data declares them.</summary>
    public int[] Controls { get; }

    /// <summary>The engine's links its contacts are, each with the index of the control that makes it.</summary>
    public (int Control, int Link)[] SwitchedLinks { get; set; } = [];

    /// <summary>The engine's links its variable resistors are, each with the index of the knob that sets it and of the element.</summary>
    public (int Control, int Link, int Element)[] VariableLinks { get; set; } = [];

    /// <summary>What the part drives on each pin; pin <c>n</c> at index <c>n − 1</c>.</summary>
    public NetValue[] Drives { get; }

    /// <summary>Whether each pin drives strongly a net whose strong drivers disagree, now; pin <c>n</c> at index <c>n − 1</c>.</summary>
    public bool[] Conflicting { get; }

    /// <summary>Whether each pin was in conflict at some time since its conflicts were last taken, now included.</summary>
    public bool[] ConflictSeen { get; }

    /// <summary>When each pin's conflict going on now started, in simulated nanoseconds.</summary>
    public long[] ConflictSince { get; }

    /// <summary>How long each pin was in conflict before the one going on now, in simulated nanoseconds.</summary>
    public long[] ConflictTotal { get; }

    /// <summary>When each pin's last conflict ended, in simulated nanoseconds; long enough before power-on for a pin never in conflict.</summary>
    public long[] ConflictEnded { get; }

    /// <summary>Puts a pin in conflict or ends its conflict, at the simulated time <paramref name="now"/>.</summary>
    public void SetConflict(int index, bool on, long now)
    {
        if (on)
        {
            ConflictSeen[index] = true;
            if (Conflicting[index]) return;
            // The Heat so far was made with the pins in conflict until now.
            FoldHeat(now);
            Conflicting[index] = true;
            ConflictSince[index] = now;
            ConflictCount++;
        }
        else if (Conflicting[index])
        {
            FoldHeat(now);
            Conflicting[index] = false;
            ConflictTotal[index] += now - ConflictSince[index];
            ConflictEnded[index] = now;
            ConflictCount--;
        }
        else
        {
            return;
        }
        FollowHeat(now);
    }

    /// <summary>Whether the part is a chip that heats: a DIP with outputs, with a chip of its own.</summary>
    public bool CanHeat { get; }

    /// <summary>Whether the part burnt out as a whole (a chip from heat, a supply from a short circuit): all its outputs at <c>Z</c>, deaf to its inputs, heating no more.</summary>
    public bool WholeBurnt { get; set; }

    /// <summary>How many of its pins are in conflict now.</summary>
    public int ConflictCount { get; private set; }

    /// <summary>The instant its Heat reaches 1 if its pins in conflict stay as they are; <see cref="ChipHeat.Never"/> otherwise.</summary>
    public long HeatBurnsAt { get; private set; } = ChipHeat.Never;

    private double _heat;
    private long _heatSince;

    /// <summary>Its Heat at an instant no earlier than the last change, from 0 to 1; 1 once burnt.</summary>
    public double HeatAt(long now)
    {
        if (WholeBurnt) return 1;
        if (!CanHeat) return 0;
        var target = ChipHeat.TargetPerPin * ConflictCount;
        return Math.Clamp(target + (_heat - target) * Math.Exp(-(now - _heatSince) / ChipHeat.TimeConstantNanoseconds), 0, 1);
    }

    /// <summary>Takes the Heat as it is at <paramref name="now"/> as the point the gauge goes on from, before the pins in conflict change.</summary>
    private void FoldHeat(long now)
    {
        if (!CanHeat || WholeBurnt) return;
        _heat = HeatAt(now);
        _heatSince = now;
        RaiseDamage(ChipDamage.StepOf(_heat));
    }

    /// <summary>The pins in conflict changed at <paramref name="now"/>: the Heat goes on from where it is, towards another target.</summary>
    private void FollowHeat(long now)
    {
        if (!CanHeat || WholeBurnt) return;
        Retarget(now);
    }

    /// <summary>Works out when the Heat next reaches a step of damage and when it burns the chip out, from the Heat as it stands.</summary>
    private void Retarget(long now)
    {
        RaiseDamage(ChipDamage.StepOf(_heat));
        HeatBurnsAt = ChipHeat.BurnsAt(_heat, ConflictCount, now);
        NextDamageAt = Damage < ChipDamage.Steps ? ChipHeat.ReachesAt(ChipDamage.HeatOfStep(Damage + 1), _heat, ConflictCount, now) : ChipHeat.Never;
        _engine.HeatMoved();
    }

    /// <summary>The power went: the Heat is gone.</summary>
    public void ResetHeat(long now)
    {
        if (!CanHeat || WholeBurnt) return;
        // What it reached since the last change of its pins counts, though the Heat is gone: the damage is not.
        FoldHeat(now);
        RaiseDamage(ChipDamage.StepOf(_heat));
        _heat = 0;
        _heatSince = now;
        Retarget(now);
    }

    /// <summary>
    /// The step of damage the chip reached, 0 to <see cref="ChipDamage.Steps"/>: it only goes up, and is kept when the Heat falls
    /// and when the power is cut.
    /// </summary>
    public int Damage { get; private set; }

    /// <summary>The instant its Heat reaches the next step of damage if its pins in conflict stay as they are; <see cref="ChipHeat.Never"/> otherwise.</summary>
    public long NextDamageAt { get; private set; } = ChipHeat.Never;

    /// <summary>What it last asked of each pin, before damage inverted it; pin <c>n</c> at index <c>n − 1</c>.</summary>
    private NetValue[] Asked { get; }

    /// <summary>Goes up to a step of damage, if it is above the one it has: told once, as it happens.</summary>
    public void RaiseDamage(int step, bool tell = true)
    {
        if (step <= Damage || step > ChipDamage.Steps || WholeBurnt) return;
        Damage = step;
        if (tell)
            _engine.ChipDamaged(this, step);
    }

    /// <summary>The Heat reached the next step at <see cref="NextDamageAt"/>.</summary>
    public void DamageDue(long now)
    {
        var due = Damage + 1;
        FoldHeat(now);
        RaiseDamage(due);
        Retarget(now);
    }

    /// <summary>Burns the part out as a whole, a chip from heat or a supply (see <see cref="BurnSupply"/>): its Heat is 1 for good, and it heats no more.</summary>
    public void BurnWhole()
    {
        WholeBurnt = true;
        HeatBurnsAt = ChipHeat.Never;
        NextDamageAt = ChipHeat.Never;
        IsOn = false;
        Generation++;
        ReleaseAll();
        _engine.HeatMoved();
    }

    /// <summary>The internal resistance of each pin's output, 0 for a perfect one; pin <c>n</c> at index <c>n − 1</c>.</summary>
    public double[] OutputOhms { get; }

    /// <summary>Whether the part is called when the voltage of each pin changes, not only its value; pin <c>n</c> at index <c>n − 1</c>.</summary>
    public bool[] ReadsVolts { get; }

    /// <summary>The conductance and the equivalent voltage of each of its source elements, as its chip last set them; 0 for the others.</summary>
    public double[] ElementSiemens { get; }

    /// <inheritdoc cref="ElementSiemens"/>
    public double[] ElementVolts { get; }

    /// <summary>The engine's number for each of its source elements; meaningless for the others.</summary>
    public int[] SourceOfElement { get; }

    /// <summary>Whether each of its elements burnt out, by its number (<see cref="PartData.ElementCount"/>).</summary>
    public bool[] Burnt { get; }

    /// <summary>The overload of each of its elements, by its number; <see langword="null"/> for one that never burns out.</summary>
    public ElementOverload?[] Overloads { get; }

    /// <summary>The engine's link each of its elements is, by its number; −1 for one that joins no two nets.</summary>
    public int[] LinkOfElement { get; }

    /// <summary>Where each of its elements is among those the engine follows the current of, by its number; −1 for the others.</summary>
    public int[] LimitOfElement { get; }

    /// <summary>Takes over what a part with no chip went through under another circuit: the overload of its elements that did not burn.</summary>
    public void TakeOverloadsOf(PartSlot before)
    {
        if (Supply is not null && before.Supply == Supply && before.SupplyOverload is not null)
        {
            SupplyOverload = before.SupplyOverload;
            SupplyShorted = before.SupplyShorted;
        }
        for (var e = 0; e < Overloads.Length; e++)
        {
            if (!before.Burnt[e])
                Overloads[e] = before.Overloads[e];
        }
    }

    /// <summary>The current through one of its elements, by its number, resistors included; 0 once it burnt out.</summary>
    public double Flow(int element)
    {
        if (element < _elements.Count) return Current(element);
        if (Burnt[element]) return 0;
        var resistor = Data.Resistors[element - _elements.Count];
        return (Voltage(resistor.FirstPin) - Voltage(resistor.SecondPin)) / resistor.Ohms;
    }

    /// <summary>The net of each pin, or −1 for a pin on no net; pin <c>n</c> at index <c>n − 1</c>.</summary>
    public int[] NetOfPin { get; private set; }

    /// <summary>
    /// Bumped when the part is switched on or off or leaves the circuit, so that its pending events are
    /// dropped.
    /// </summary>
    public int Generation { get; set; }

    /// <summary>Whether the chip is powered on.</summary>
    public bool IsOn { get; set; }

    /// <summary>Whether the part is no longer in the circuit.</summary>
    public bool Detached { get; set; }

    /// <summary>Whether its supply pins are at the right level: power pins at 1, ground pins at 0.</summary>
    public bool SupplyIsRight()
    {
        foreach (var pin in _powerPins)
        {
            if (!SupplyLevel(pin).IsHigh()) return false;
        }
        foreach (var pin in _groundPins)
        {
            if (!SupplyLevel(pin).IsLow()) return false;
        }
        return true;
    }

    /// <summary>Releases every pin, and puts its source elements back as its data declares them.</summary>
    public void ReleaseAll()
    {
        for (var pin = 1; pin <= Drives.Length; pin++)
            Drive(pin, NetValue.Z);
        for (var e = 0; e < _elements.Count; e++)
        {
            if (_elements[e] is SourceElementData source)
                SetElement(e, source.Siemens, source.Volts);
        }
    }

    /// <summary>Whether its outputs that go up are counted: a bounce of its ground could be felt or seen somewhere.</summary>
    public bool WatchesRises { get; set; }

    /// <summary>How many of its outputs went from 0 to 1 during the call of its chip under way.</summary>
    public int Rising { get; set; }

    /// <summary>The edge pins a bounce of its ground reaches, each with the net it shares with one of the chip's outputs.</summary>
    public (int Net, PartSlot Receiver, int Pin)[] Victims { get; set; } = [];

    /// <summary>How far its ground jumps when it bounces, in volts, with the capacitor that protects it (<see cref="GroundBounce"/>).</summary>
    public double BounceVolts { get; set; }

    /// <summary>Its ground jumped and the pulses are still to hand out.</summary>
    public bool Struck { get; set; }

    /// <summary>Its ground jumped and the probes are still to be told.</summary>
    public bool Bounced { get; set; }

    public bool QueuedToSettle { get; set; }

    /// <summary>What watches the part for a validation, called after its chip; none by default.</summary>
    public IPartObserver? Observer { get; set; }

    /// <summary>How far apart the two ends of each probe are planted, in thousandths of an inch; −1 while one is nowhere.</summary>
    public double[] ProbeSpans { get; }

    public double ProbeSpanMils(int probe) => ProbeSpans[CheckProbe(probe)];

    public bool ProbeIsGrounded(int probe)
    {
        var net = NetOfPin[Data.Probes[CheckProbe(probe)].GroundPin - 1];
        return net != Unwired && _engine.ValueOfNet(net).IsLow();
    }

    private int CheckProbe(int probe) => (uint)probe < (uint)ProbeSpans.Length
        ? probe
        : throw new ArgumentOutOfRangeException(nameof(probe), probe, $"'{Data.Id}' has {ProbeSpans.Length} probes.");

    NetValue IInterfacePart.Read(int pin)
    {
        CheckPin(pin);
        var net = NetOfPin[pin - 1];
        return net == Unwired ? NetValue.Z : _engine.ValueOfNet(net);
    }

    ReadOnlySpan<double> IInterfacePart.Reading => _reading;

    /// <summary>Wires the pins to the nets of a new compilation.</summary>
    public void Rewire(int[] netOfPin) => NetOfPin = netOfPin;

    /// <summary>The piece of metal of each pin (<see cref="CompiledCircuit.PiecesOfMetalOf"/>), set at each compilation.</summary>
    public int[] PieceOfPin { get; set; } = [];

    public bool SharesPieceOfMetal(int pin, string partId, int otherPin) =>
        (uint)(pin - 1) < (uint)PieceOfPin.Length
            ? _engine.PieceOfMetalHolds(PieceOfPin[pin - 1], partId, otherPin)
            : throw new ArgumentOutOfRangeException(nameof(pin), pin, $"'{Data.Id}' has pins 1 to {PieceOfPin.Length}.");

    public long Now => _engine.Now;

    public SeededRandom Random => _engine.Random;

    /// <summary>Its reading, kept for as long as the part stays in place.</summary>
    public Span<double> Reading => _reading;

    /// <summary>Its non-volatile memory, kept for as long as the part stays in place.</summary>
    public ReadOnlySpan<byte> Content => _content.Span;

    public int Control(int index)
    {
        if ((uint)index >= (uint)Controls.Length)
            ThrowNoSuchControl(index);
        return Controls[index];
    }

    /// <summary>
    /// The value of the pin's net. A floating input, on no net or on a net no one drives, is a CMOS
    /// input left in the air: it reads noise, a weak 0 or 1 drawn from the seed at each read. A passive
    /// lead is not an input: it reads Z and draws nothing.
    /// </summary>
    public NetValue Read(int pin)
    {
        CheckPin(pin);
        var net = NetOfPin[pin - 1];
        var value = net == Unwired ? NetValue.Z : _engine.ValueOfNet(net);
        if (value != NetValue.Z || _passive[pin - 1]) return value;
        return _engine.Random.NextBoolean() ? NetValue.Weak1 : NetValue.Weak0;
    }

    public double Voltage(int pin)
    {
        CheckPin(pin);
        var net = NetOfPin[pin - 1];
        return net == Unwired ? 0 : _engine.VoltageOfNet(net);
    }

    public double Current(int element)
    {
        if ((uint)element >= (uint)_elements.Count)
            ThrowNoSuchElement(element);
        if (Burnt[element]) return 0;
        return _elements[element] switch
        {
            OneWayElementData oneWay => oneWay.CurrentAt(Voltage(oneWay.Anode), Voltage(oneWay.Cathode)),
            SourceElementData source => ElementSiemens[element] * (ElementVolts[element] - Voltage(source.Pin)),
            VariableResistorData variable => (Voltage(variable.FirstPin) - Voltage(variable.SecondPin)) / OhmsOf(variable),
            _ => 0,
        };
    }

    /// <summary>The resistance a knob sets at present.</summary>
    public double OhmsOf(VariableResistorData variable)
    {
        var control = Data.ControlIndex(variable.ControlId);
        return variable.OhmsAt(Controls[control], Data.Controls[control].ValueCount);
    }

    public void SetElement(int element, double siemens, double volts)
    {
        if ((uint)element >= (uint)_elements.Count || _elements[element] is not SourceElementData)
            ThrowNoSuchElement(element);
        SourceElementData.Check(siemens, volts);
        if (ElementSiemens[element] == siemens && ElementVolts[element] == volts) return;

        ElementSiemens[element] = siemens;
        ElementVolts[element] = volts;
        _engine.SetSource(this, element);
    }

    public void SetVisual(int channel, double value)
    {
        if ((uint)channel >= (uint)_visuals.Length)
            ThrowNoSuchVisual(channel);
        var now = _engine.Now;
        _visualSums[channel] += _visuals[channel] * (now - _visualSince[channel]);
        _visuals[channel] = value;
        _visualSince[channel] = now;
    }

    /// <summary>A visual channel's value, as the chip last set it.</summary>
    public double Visual(int channel) => _visuals[channel];

    /// <summary>A visual channel's value summed over simulated time since <see cref="RestartVisualSums"/>, in value × nanoseconds.</summary>
    public double VisualSum(int channel) => _visualSums[channel] + _visuals[channel] * (_engine.Now - _visualSince[channel]);

    /// <summary>Sums the visual values again from now: the circuit was loaded again.</summary>
    public void RestartVisualSums()
    {
        Array.Clear(_visualSums);
        Array.Fill(_visualSince, _engine.Now);
    }

    public void Drive(int pin, NetValue value)
    {
        CheckPin(pin);
        if (Asked[pin - 1] == value) return;

        // A change of the level it asks for: a damaged chip draws whether the inverse comes out instead, until the next change.
        Asked[pin - 1] = value;
        if (Damage > 0)
            value = Flawed(value);
        if (Drives[pin - 1] == value) return;

        if (WatchesRises && value == NetValue.Strong1 && Drives[pin - 1] == NetValue.Strong0)
            Rising++;
        var before = Drives[pin - 1];
        Drives[pin - 1] = value;
        var net = NetOfPin[pin - 1];
        if (net != Unwired)
        {
            // A part taken out of the circuit keeps the nets it had, which are no longer the engine's.
            if (!Detached)
                _engine.DriveChanged(net, before, value);
            _engine.MarkDirty(net);
        }
    }

    /// <summary>What comes out of an output asked for <paramref name="value"/> by a damaged chip: the inverse level at the rate of its step, a draw each time.</summary>
    private NetValue Flawed(NetValue value)
    {
        if (value is NetValue.Z or NetValue.X) return value;
        if (_engine.Random.NextInt32(100) >= ChipDamage.Percent(Damage)) return value;
        return value switch
        {
            NetValue.Strong0 => NetValue.Strong1,
            NetValue.Strong1 => NetValue.Strong0,
            NetValue.Weak0 => NetValue.Weak1,
            NetValue.Weak1 => NetValue.Weak0,
            _ => value,
        };
    }

    public void Schedule(long delayNanoseconds, int eventId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(delayNanoseconds);
        _engine.Schedule(this, delayNanoseconds, eventId);
    }

    /// <summary>The bytes the part comes with: those given, or an erased chip's.</summary>
    private static ReadOnlyMemory<byte> ContentOf(CircuitPart part)
    {
        if (part.Data.Content is not { } content)
        {
            if (!part.Content.IsEmpty)
                throw new ArgumentException($"'{part.Data.Id}' holds no content, yet {part.Content.Length} bytes were given.", nameof(part));
            return ReadOnlyMemory<byte>.Empty;
        }
        if (part.Content.IsEmpty)
            return content.NewErased();
        if (part.Content.Length != content.Size)
            throw new ArgumentException($"'{part.Data.Id}' holds {content.Size} bytes, not {part.Content.Length}.", nameof(part));
        return part.Content;
    }

    private NetValue SupplyLevel(int index)
    {
        var net = NetOfPin[index];
        return net == Unwired ? NetValue.Z : _engine.ValueOfNet(net);
    }

    private void CheckPin(int pin)
    {
        if ((uint)(pin - 1) >= (uint)Drives.Length)
            ThrowNoSuchPin(pin);
    }

    private void ThrowNoSuchControl(int index) =>
        throw new ArgumentOutOfRangeException(nameof(index), index, $"'{Data.Id}' has {Controls.Length} controls.");

    private void ThrowNoSuchElement(int element) =>
        throw new ArgumentOutOfRangeException(nameof(element), element, $"'{Data.Id}' has {_elements.Count} analog elements, and only a source element changes.");

    private void ThrowNoSuchVisual(int channel) =>
        throw new ArgumentOutOfRangeException(nameof(channel), channel, $"'{Data.Id}' has {_visuals.Length} visual channels.");

    private void ThrowNoSuchPin(int pin) =>
        throw new ArgumentOutOfRangeException(nameof(pin), pin, $"'{Data.Id}' has pins 1 to {Drives.Length}.");
}
