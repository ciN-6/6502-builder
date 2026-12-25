using RetroComputer.Modding;

namespace RetroComputer.Simulation;

/// <summary>
/// A circuit compiled into nets: union-find over the holes each part's metal joins (a breadboard's strips
/// and rails), the pins its contacts always join, the holes pins are planted in, and wires. Every pin and hole is
/// a node; a net is a set of joined nodes holding at least one pin. Contacts a control makes, resistors and one-way
/// elements do not merge nets: they are <see cref="Links"/> between them. Holes are the ones of each part at its grade
/// (<see cref="PartData.HolesAt"/>); a hole group a grade holds at a level (<see cref="HoleGroupData.Level"/>) is a net
/// of its own even with no pin on it, and drives it (<see cref="NetHeldStart"/>). Built at each recompilation, never in the simulation loop.
/// </summary>
internal sealed class CompiledCircuit
{
    private const int NoNet = -1;

    private readonly Dictionary<int, PartNodes> _nodesOfPart = [];
    private readonly int[] _netOfNode;

    /// <summary>The strip each node is on: the metal of a part and the pins planted in it, wires apart.</summary>
    private readonly int[] _pieceOfNode;
    private readonly IReadOnlyList<CircuitWire> _wires;
    private Dictionary<int, List<(int Strip, int Mils)>>? _wiresFrom;

    /// <param name="circuit">The circuit to compile.</param>
    /// <exception cref="ArgumentException">A pin or a wire names a part, a pin or a hole that does not exist, or a pin is planted twice.</exception>
    public CompiledCircuit(Circuit circuit)
    {
        var parts = circuit.Parts;
        var nodeCount = 0;
        foreach (var part in parts)
        {
            var partHoles = part.Data.HolesAt(part.Grade?.Id);
            var holes = new Dictionary<string, int>(partHoles.Count, StringComparer.Ordinal);
            for (var h = 0; h < partHoles.Count; h++)
                holes.Add(partHoles[h].Name, h);

            var nodes = new PartNodes(part, nodeCount, nodeCount + part.Data.Pins.Count, holes);
            _nodesOfPart.Add(part.Id, nodes);
            nodeCount += part.Data.Pins.Count + partHoles.Count;
        }

        var sets = new UnionFind(nodeCount);
        foreach (var part in parts)
        {
            var nodes = _nodesOfPart[part.Id];
            foreach (var group in part.Data.HoleGroupsAt(part.Grade?.Id))
            {
                var first = nodes.HoleBase + nodes.Holes[group.Holes[0]];
                for (var h = 1; h < group.Holes.Count; h++)
                    sets.Union(first, nodes.HoleBase + nodes.Holes[group.Holes[h]]);
            }

            foreach (var contact in part.Data.Contacts)
            {
                if (contact.ControlId is not null) continue;
                for (var c = 1; c < contact.Pins.Count; c++)
                    sets.Union(nodes.PinBase + contact.Pins[0] - 1, nodes.PinBase + contact.Pins[c] - 1);
            }

            var planted = new HashSet<int>();
            foreach (var pin in part.PlantedPins ?? [])
            {
                if (!planted.Add(pin.Pin))
                    throw new ArgumentException($"Pin {pin.Pin} of part {part.Id} is planted twice.", nameof(circuit));
                sets.Union(NodeOf(CircuitPoint.AtPin(part.Id, pin.Pin)), NodeOf(CircuitPoint.AtHole(pin.HolderId, pin.Hole)));
            }
        }

        _pieceOfNode = new int[nodeCount];
        for (var node = 0; node < nodeCount; node++)
            _pieceOfNode[node] = sets.Find(node);
        _wires = circuit.Wires;

        foreach (var wire in circuit.Wires)
        {
            // Conductor i joins plug i of one end to plug i of the other.
            for (var conductor = 0; conductor < wire.From.Count; conductor++)
                sets.Union(NodeOf(wire.From[conductor]), NodeOf(wire.To[conductor]));
        }

        // Nets numbered in the order of parts and pins, so the same circuit always gives the same nets.
        var netOfRoot = new int[nodeCount];
        Array.Fill(netOfRoot, NoNet);
        NetOfPin = new int[parts.Count][];
        var pinsOfNet = new List<List<(int Part, int Pin)>>();
        for (var p = 0; p < parts.Count; p++)
        {
            var nodes = _nodesOfPart[parts[p].Id];
            var netOfPin = new int[parts[p].Data.Pins.Count];
            for (var pin = 0; pin < netOfPin.Length; pin++)
            {
                var root = sets.Find(nodes.PinBase + pin);
                if (netOfRoot[root] == NoNet)
                {
                    netOfRoot[root] = pinsOfNet.Count;
                    pinsOfNet.Add([]);
                }
                netOfPin[pin] = netOfRoot[root];
                pinsOfNet[netOfRoot[root]].Add((p, pin));
            }
            NetOfPin[p] = netOfPin;
        }

        // A held group is a net even with no pin on it: it drives it.
        var heldOfNet = new List<List<(int Part, string Hole, NetValue Level)>>();
        for (var p = 0; p < parts.Count; p++)
        {
            foreach (var group in parts[p].Data.HoleGroupsAt(parts[p].Grade?.Id))
            {
                if (group.Level is not { } level) continue;
                var root = sets.Find(_nodesOfPart[parts[p].Id].HoleBase + _nodesOfPart[parts[p].Id].Holes[group.Holes[0]]);
                if (netOfRoot[root] == NoNet)
                {
                    netOfRoot[root] = pinsOfNet.Count;
                    pinsOfNet.Add([]);
                }
                while (heldOfNet.Count < pinsOfNet.Count) heldOfNet.Add([]);
                heldOfNet[netOfRoot[root]].Add((p, group.Holes[0], level == HoleLevel.FiveVolts ? NetValue.Strong1 : NetValue.Strong0));
            }
        }
        while (heldOfNet.Count < pinsOfNet.Count) heldOfNet.Add([]);

        _netOfNode = new int[nodeCount];
        for (var node = 0; node < nodeCount; node++)
            _netOfNode[node] = netOfRoot[sets.Find(node)];

        NetCount = pinsOfNet.Count;
        NetHeldStart = new int[NetCount + 1];
        var heldCount = 0;
        foreach (var held in heldOfNet)
            heldCount += held.Count;
        NetHeldPart = new int[heldCount];
        NetHeldHole = new string[heldCount];
        NetHeldLevel = new NetValue[heldCount];
        var nextHeld = 0;
        for (var net = 0; net < NetCount; net++)
        {
            NetHeldStart[net] = nextHeld;
            foreach (var (part, hole, level) in heldOfNet[net])
            {
                NetHeldPart[nextHeld] = part;
                NetHeldHole[nextHeld] = hole;
                NetHeldLevel[nextHeld] = level;
                nextHeld++;
            }
        }
        NetHeldStart[NetCount] = nextHeld;
        NetPinStart = new int[NetCount + 1];
        var pinCount = 0;
        foreach (var pins in pinsOfNet)
            pinCount += pins.Count;
        NetPinPart = new int[pinCount];
        NetPinIndex = new int[pinCount];
        var next = 0;
        for (var net = 0; net < NetCount; net++)
        {
            NetPinStart[net] = next;
            foreach (var (part, pin) in pinsOfNet[net])
            {
                NetPinPart[next] = part;
                NetPinIndex[next] = pin;
                next++;
            }
        }
        NetPinStart[NetCount] = next;

        var links = new List<CompiledLink>();
        for (var p = 0; p < parts.Count; p++)
        {
            var data = parts[p].Data;
            var netOfPin = NetOfPin[p];
            foreach (var contact in data.Contacts)
            {
                if (contact.ControlId is null) continue;
                var control = data.ControlIndex(contact.ControlId);
                var first = netOfPin[contact.Pins[0] - 1];
                for (var c = 1; c < contact.Pins.Count; c++)
                {
                    var other = netOfPin[contact.Pins[c] - 1];
                    if (other != first)
                        links.Add(new CompiledLink(p, control, new NetLink(first, other, NetLinkKind.Contact)));
                }
            }
            for (var r = 0; r < data.Resistors.Count; r++)
            {
                var resistor = data.Resistors[r];
                var (first, second) = (netOfPin[resistor.FirstPin - 1], netOfPin[resistor.SecondPin - 1]);
                if (first != second)
                    links.Add(new CompiledLink(p, -1, new NetLink(first, second, NetLinkKind.Resistor, resistor.Ohms), data.AnalogElements.Count + r));
            }
            for (var e = 0; e < data.AnalogElements.Count; e++)
            {
                if (data.AnalogElements[e] is VariableResistorData variable)
                {
                    // Its resistance is the knob's value at compilation; turning the knob changes it afterwards.
                    var (firstEnd, secondEnd) = (netOfPin[variable.FirstPin - 1], netOfPin[variable.SecondPin - 1]);
                    if (firstEnd == secondEnd) continue;
                    var knob = data.ControlIndex(variable.ControlId);
                    var value = parts[p].Controls is { } controls ? controls[knob] : data.Controls[knob].InitialValue;
                    links.Add(new CompiledLink(p, -1, new NetLink(firstEnd, secondEnd, NetLinkKind.Resistor, variable.OhmsAt(value, data.Controls[knob].ValueCount)), e));
                }
                if (data.AnalogElements[e] is not OneWayElementData oneWay) continue;
                var (anode, cathode) = (netOfPin[oneWay.Anode - 1], netOfPin[oneWay.Cathode - 1]);
                if (anode != cathode)
                    links.Add(new CompiledLink(p, -1, new NetLink(anode, cathode, NetLinkKind.OneWay, oneWay.Ohms, oneWay.ThresholdVolts), e));
            }
        }
        Links = links;
    }

    /// <summary>
    /// The contacts a control makes, the resistors and the one-way elements between nets, in the order of parts: each with
    /// the index of its part in the circuit and, for a contact, of the control that makes it (−1 for the others); for
    /// the others, the number of its element in the part (<see cref="PartData.ElementCount"/>), −1 for a contact.
    /// </summary>
    public IReadOnlyList<CompiledLink> Links { get; }

    /// <summary>How many nets the circuit has.</summary>
    public int NetCount { get; }

    /// <summary>For each part, in the circuit's order, the net of each of its pins (index <c>n − 1</c> for pin <c>n</c>).</summary>
    public int[][] NetOfPin { get; }

    /// <summary>Where each net's pins start in <see cref="NetPinPart"/> and <see cref="NetPinIndex"/>; one more entry than nets.</summary>
    public int[] NetPinStart { get; }

    /// <summary>The part, by its index in the circuit, of each pin of each net.</summary>
    public int[] NetPinPart { get; }

    /// <summary>The index (number − 1) of each pin of each net.</summary>
    public int[] NetPinIndex { get; }

    /// <summary>Where each net's held hole groups start in <see cref="NetHeldPart"/>, <see cref="NetHeldHole"/> and <see cref="NetHeldLevel"/>; one more entry than nets.</summary>
    public int[] NetHeldStart { get; }

    /// <summary>The part, by its index in the circuit, of each held hole group of each net.</summary>
    public int[] NetHeldPart { get; }

    /// <summary>The name of the first hole of each held hole group of each net: how a report names the group.</summary>
    public string[] NetHeldHole { get; }

    /// <summary>The level each held hole group of each net drives: <see cref="NetValue.Strong1"/> for 5 V, <see cref="NetValue.Strong0"/> for ground.</summary>
    public NetValue[] NetHeldLevel { get; }

    /// <summary>For one part, by its index in the circuit, the piece of metal of each of its pins: the metal and the pins planted in it, wires apart.</summary>
    public int[] PiecesOfMetalOf(Circuit circuit, int part)
    {
        var nodes = _nodesOfPart[circuit.Parts[part].Id];
        return _pieceOfNode.AsSpan(nodes.PinBase, circuit.Parts[part].Data.Pins.Count).ToArray();
    }

    /// <summary>The net a hole or pin is on, or −1 if no pin is on it and no hole group a grade holds.</summary>
    /// <exception cref="ArgumentException">The part, the pin or the hole does not exist.</exception>
    public int NetOf(CircuitPoint point) => _netOfNode[NodeOf(point)];

    /// <summary>The net of a hole, if the part and the hole exist and it is on a net; otherwise <see langword="false"/>.</summary>
    public bool TryNetOfHole(int partId, string hole, out int net)
    {
        net = NoNet;
        if (!_nodesOfPart.TryGetValue(partId, out var nodes) || !nodes.Holes.TryGetValue(hole, out var index))
            return false;
        net = _netOfNode[nodes.HoleBase + index];
        return net != NoNet;
    }

    /// <summary>
    /// The shortest way by wires from the strip of one point to the strip of another, in thousandths of an inch: strips and
    /// rails cost nothing, a branch off the way adds nothing. 0 on one strip, and where no wire leads there (nets a made contact
    /// joins). Allocates: for a recompilation only.
    /// </summary>
    public int PathMils(CircuitPoint from, CircuitPoint to)
    {
        var (start, goal) = (_pieceOfNode[NodeOf(from)], _pieceOfNode[NodeOf(to)]);
        if (start == goal) return 0;

        if (_wiresFrom is null)
        {
            _wiresFrom = [];
            foreach (var wire in _wires)
            {
                for (var conductor = 0; conductor < wire.From.Count; conductor++)
                {
                    var (first, second) = (_pieceOfNode[NodeOf(wire.From[conductor])], _pieceOfNode[NodeOf(wire.To[conductor])]);
                    Lead(first, second, wire.LengthMils);
                    Lead(second, first, wire.LengthMils);
                }
            }
        }

        var best = new Dictionary<int, int> { [start] = 0 };
        var open = new PriorityQueue<int, int>();
        open.Enqueue(start, 0);
        while (open.TryDequeue(out var strip, out var mils))
        {
            if (strip == goal) return mils;
            if (mils > best[strip] || !_wiresFrom.TryGetValue(strip, out var leads)) continue;
            foreach (var (next, length) in leads)
            {
                var far = mils + length;
                if (best.TryGetValue(next, out var known) && known <= far) continue;
                best[next] = far;
                open.Enqueue(next, far);
            }
        }
        return 0;

        void Lead(int first, int second, int length)
        {
            if (!_wiresFrom.TryGetValue(first, out var list))
                _wiresFrom.Add(first, list = []);
            list.Add((second, length));
        }
    }

    private int NodeOf(CircuitPoint point)
    {
        if (!_nodesOfPart.TryGetValue(point.PartId, out var nodes))
            throw new ArgumentException($"There is no part {point.PartId}: {point}.", nameof(point));

        if (point.Hole is null)
        {
            if (point.Pin > nodes.Part.Data.Pins.Count)
                throw new ArgumentException($"'{nodes.Part.Data.Id}' has pins 1 to {nodes.Part.Data.Pins.Count}: {point}.", nameof(point));
            return nodes.PinBase + point.Pin - 1;
        }

        if (!nodes.Holes.TryGetValue(point.Hole, out var hole))
            throw new ArgumentException($"'{nodes.Part.Data.Id}' has no hole '{point.Hole}': {point}.", nameof(point));
        return nodes.HoleBase + hole;
    }

    /// <summary>A link between two nets and the part, by its index in the circuit, that puts it there.</summary>
    internal readonly record struct CompiledLink(int Part, int Control, NetLink Link, int Element = -1);

    private sealed record PartNodes(CircuitPart Part, int PinBase, int HoleBase, Dictionary<string, int> Holes);

    /// <summary>Disjoint sets of nodes, by union by size and path halving.</summary>
    private sealed class UnionFind
    {
        private readonly int[] _parent;
        private readonly int[] _size;

        public UnionFind(int count)
        {
            _parent = new int[count];
            _size = new int[count];
            for (var i = 0; i < count; i++)
            {
                _parent[i] = i;
                _size[i] = 1;
            }
        }

        public int Find(int node)
        {
            while (_parent[node] != node)
            {
                _parent[node] = _parent[_parent[node]];
                node = _parent[node];
            }
            return node;
        }

        public void Union(int a, int b)
        {
            a = Find(a);
            b = Find(b);
            if (a == b) return;
            if (_size[a] < _size[b]) (a, b) = (b, a);
            _parent[b] = a;
            _size[a] += _size[b];
        }
    }
}
