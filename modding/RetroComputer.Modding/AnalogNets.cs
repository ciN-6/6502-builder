namespace RetroComputer.Modding;

/// <summary>
/// What the outputs on one net bring to it in volts, added one pin at a time beside its <see cref="NetDrivers"/>: each a
/// voltage behind the output's internal resistance (<see cref="PinData.OutputOhms"/>).
/// </summary>
public struct NetSources
{
    private int _perfect;
    private double _perfectVolts;

    /// <summary>
    /// Adds one output: 5 V for a 1, 0 V for a 0 and, for <see cref="NetValue.X"/>, halfway, behind its internal
    /// resistance for a strong level or an <see cref="NetValue.X"/>, behind <see cref="AnalogNets.WeakDriverOhms"/> for a
    /// weak one. <see cref="NetValue.Z"/> adds nothing.
    /// </summary>
    /// <param name="value">What the pin drives.</param>
    /// <param name="ohms">Its internal resistance; 0 for a perfect source, such as a supply's, which nothing moves.</param>
    public void Add(NetValue value, double ohms)
    {
        if (value == NetValue.Z) return;
        var volts = AnalogNets.NominalVolts(value);
        if (value is NetValue.Weak0 or NetValue.Weak1)
            ohms = AnalogNets.WeakDriverOhms;
        if (ohms > 0)
        {
            Siemens += 1 / ohms;
            Amperes += volts / ohms;
        }
        else
        {
            _perfect++;
            _perfectVolts += volts;
        }
    }

    /// <summary>Adds the outputs of another net, which a made contact joins to this one.</summary>
    public void Add(in NetSources others)
    {
        Siemens += others.Siemens;
        Amperes += others.Amperes;
        _perfect += others._perfect;
        _perfectVolts += others._perfectVolts;
    }

    /// <summary>The conductance of all of them but the perfect ones.</summary>
    internal double Siemens { readonly get; private set; }

    /// <summary>What they push into the net held at 0 V, but for the perfect ones.</summary>
    internal double Amperes { readonly get; private set; }

    /// <summary>Whether a perfect source holds the net, whatever is wired to it.</summary>
    internal readonly bool IsPerfect => _perfect > 0;

    /// <summary>The voltage perfect sources hold: halfway for two that disagree, a short circuit.</summary>
    internal readonly double PerfectVolts => _perfectVolts / _perfect;
}

/// <summary>A <see cref="SourceElementData"/> on a net: the net it touches, its conductance and its equivalent voltage.</summary>
/// <param name="Net">The net, numbered from 0.</param>
/// <param name="Siemens">Its conductance.</param>
/// <param name="Volts">Its equivalent voltage.</param>
public readonly record struct AnalogSource(int Net, double Siemens, double Volts);

/// <summary>
/// The analog nets, and the calculation of their voltages, so the engine and the part test bench share it, as they share
/// <see cref="NetLinks"/>.
/// </summary>
/// <remarks>
/// <para>
/// A net is analog when an analog element or a <see cref="PinKind.Analog"/> pin touches it, or when resistors or made
/// contacts lead from it to such a net; an element that burnt out still makes its nets analog, though it joins them no more, so
/// that their values do not depend on when it burnt. The others keep the rule of <see cref="NetLinks"/>, untouched.
/// </para>
/// <para>
/// There is no general solver (ADR-0002): each net is worked out alone, from what each resistor or one-way element
/// brings it, seen as a voltage behind a resistance: that of the net at its far end without this very link (those side
/// by side between the same two nets count as one). Doing so again from net to net settles after a few passes, whatever
/// the ratio of the resistances, and is exact where links make no loop. A one-way element blocks at first; once the
/// voltages are settled, the first one that holds back a voltage above its threshold, or that carries a current
/// backwards, is switched over and the passes go on. In all at most <see cref="MaxPasses"/> passes run, after which the
/// voltages stay as the last pass left them. Every calculation starts afresh, so the result follows from the sources
/// alone, never from the voltages before.
/// </para>
/// <para>
/// Building it allocates; nothing else does. It is not thread-safe.
/// </para>
/// </remarks>
public sealed class AnalogNets
{
    /// <summary>The voltage of a 1, and of the supply.</summary>
    public const double SupplyVolts = 5;

    /// <summary>A digital input reads 0 below this voltage.</summary>
    public const double LowVolts = 1.5;

    /// <summary>A digital input reads 1 above this voltage; down to <see cref="LowVolts"/> it reads <see cref="NetValue.X"/>.</summary>
    public const double HighVolts = 3.5;

    /// <summary>The resistance behind which a pin drives a weak level.</summary>
    public const double WeakDriverOhms = 10_000;

    /// <summary>How many passes one calculation runs at most.</summary>
    public const int MaxPasses = 1000;

    /// <summary>A voltage that moved by no more than this has not changed: no chip is told.</summary>
    public const double VoltsTolerance = 1e-7;

    /// <summary>What every net leaks to ground, so that one nothing drives still has a voltage: 0 V.</summary>
    private const double LeakSiemens = 1e-12;

    /// <summary>A net held by less than this, a gigaohm, floats.</summary>
    private const double FloatingSiemens = 1e-9;

    /// <summary>How little a pass must move the voltages, and in proportion the conductances, for them to be settled.</summary>
    private const double Settled = 1e-10;

    /// <summary>How far past its threshold, in volts, a one-way element must be for it to be switched over.</summary>
    private const double SwitchVolts = 1e-7;

    private readonly NetLinks _links;
    private readonly AnalogSource[] _sources;
    private readonly int[] _sourceStart;
    private readonly int[] _sourcesOfNet;
    private readonly bool[] _touched;
    private readonly bool[] _isAnalog;
    private readonly int[] _queue;
    private readonly double[] _volts;
    private readonly bool[] _floats;

    // The calculation under way: nodes, each made of the nets that made contacts join.
    private readonly int[] _nodeOfNet;
    private readonly int[] _nets;
    private readonly int[] _netStart;
    private readonly bool[] _expanded;
    private readonly bool[] _perfect;
    private readonly double[] _siemens;
    private readonly double[] _amperes;
    private readonly double[] _nodeVolts;

    // The resistors and one-way elements between nodes, whether each blocks, and the branch each is part of.
    private readonly int[] _solvedLinks;
    private readonly bool[] _blocks;
    private readonly int[] _branchOfLink;

    // The branches: all the links between the same two nodes.
    private readonly int[] _firstNode;
    private readonly int[] _secondNode;
    private readonly double[] _branchSiemens;
    private readonly double[] _branchVolts;
    private readonly int[] _branchStart;
    private readonly int[] _branchesOfNode;

    // What each branch brings to its first node (at 2 × branch) and to its second (just after).
    private readonly double[] _broughtSiemens;
    private readonly double[] _broughtVolts;

    private int _nodeCount;
    private int _netCount;
    private int _linkCount;
    private int _branchCount;

    /// <param name="links">The contacts, resistors and one-way elements between the nets.</param>
    /// <param name="sources">The source elements on the nets; the index of each is its place here.</param>
    /// <param name="analogPins">The nets <see cref="PinKind.Analog"/> pins are on.</param>
    /// <exception cref="ArgumentException">A source or a pin is on a net that does not exist, or a resistor or a one-way element has no resistance.</exception>
    public AnalogNets(NetLinks links, IReadOnlyList<AnalogSource> sources, IReadOnlyList<int> analogPins)
    {
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(analogPins);
        var count = links.NetCount;
        foreach (var net in sources.Select(source => source.Net).Concat(analogPins))
        {
            if ((uint)net >= (uint)count)
                throw new ArgumentException($"The net {net} is not one of the {count}.", nameof(sources));
        }
        foreach (var link in links.Links)
        {
            if (link.Kind != NetLinkKind.Contact && !(link.Ohms > 0))
                throw new ArgumentException($"The link between the nets {link.FirstNet} and {link.SecondNet} has no resistance.", nameof(links));
        }

        _links = links;
        _sources = [.. sources];
        _sourceStart = new int[count + 1];
        foreach (var source in _sources)
            _sourceStart[source.Net + 1]++;
        for (var net = 0; net < count; net++)
            _sourceStart[net + 1] += _sourceStart[net];
        _sourcesOfNet = new int[_sources.Length];
        var next = (int[])_sourceStart.Clone();
        for (var s = 0; s < _sources.Length; s++)
            _sourcesOfNet[next[_sources[s].Net]++] = s;

        _touched = new bool[count];
        foreach (var source in _sources)
            _touched[source.Net] = true;
        foreach (var net in analogPins)
            _touched[net] = true;
        foreach (var link in links.Links)
        {
            if (link.Kind != NetLinkKind.OneWay) continue;
            _touched[link.FirstNet] = true;
            _touched[link.SecondNet] = true;
        }

        _isAnalog = new bool[count];
        _queue = new int[count];
        _volts = new double[count];
        _floats = new bool[count];
        _nodeOfNet = new int[count];
        Array.Fill(_nodeOfNet, -1);
        _nets = new int[count];
        _netStart = new int[count + 1];
        _expanded = new bool[count];
        _perfect = new bool[count];
        _siemens = new double[count];
        _amperes = new double[count];
        _nodeVolts = new double[count];
        var linkCount = links.Links.Count;
        _solvedLinks = new int[linkCount];
        _blocks = new bool[linkCount];
        _branchOfLink = new int[linkCount];
        _firstNode = new int[linkCount];
        _secondNode = new int[linkCount];
        _branchSiemens = new double[linkCount];
        _branchVolts = new double[linkCount];
        _branchStart = new int[count + 1];
        _branchesOfNode = new int[2 * linkCount];
        _broughtSiemens = new double[2 * linkCount];
        _broughtVolts = new double[2 * linkCount];
        FindAnalogNets();
    }

    /// <summary>How many passes the last calculation ran: <see cref="MaxPasses"/> when it was stopped before settling.</summary>
    public int PassCount { get; private set; }

    /// <summary>The voltage of a level on a net that is not analog: 5 V for a 1, 0 V for a 0 or nothing, halfway for <see cref="NetValue.X"/>.</summary>
    public static double NominalVolts(NetValue value) => value switch
    {
        NetValue.Strong1 or NetValue.Weak1 => SupplyVolts,
        NetValue.X => SupplyVolts / 2,
        _ => 0,
    };

    /// <summary>What a digital input makes of a voltage no strong output holds: weak, or <see cref="NetValue.X"/> between the two levels.</summary>
    public static NetValue LevelOf(double volts) =>
        volts < LowVolts ? NetValue.Weak0 : volts > HighVolts ? NetValue.Weak1 : NetValue.X;

    /// <summary>Whether the net is analog, with the contacts made as they were at the last <see cref="FindAnalogNets"/>.</summary>
    public bool IsAnalog(int net) => _isAnalog[net];

    /// <summary>
    /// Finds which nets are analog; to call again once contacts of the links were made or broken, or an element burnt out, the voltages of their
    /// <see cref="NetLinks.Neighbourhood"/> being then to work out again.
    /// </summary>
    public void FindAnalogNets()
    {
        var tail = 0;
        for (var net = 0; net < _touched.Length; net++)
        {
            _isAnalog[net] = _touched[net];
            if (_touched[net])
                _queue[tail++] = net;
        }
        for (var head = 0; head < tail; head++)
        {
            foreach (var link in _links.LinksOf(_queue[head]))
            {
                if (!_links.IsClosed(link)) continue;
                var other = _links.OtherEnd(link, _queue[head]);
                if (_isAnalog[other]) continue;
                _isAnalog[other] = true;
                _queue[tail++] = other;
            }
        }
    }

    /// <summary>Changes a source element. The voltages that follow from its net are to work out again.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The conductance is negative, or one of them is not finite.</exception>
    public void SetSource(int source, double siemens, double volts)
    {
        SourceElementData.Check(siemens, volts);
        _sources[source] = _sources[source] with { Siemens = siemens, Volts = volts };
    }

    /// <summary>
    /// Works out the voltage of an analog net whose sources changed, and of every net that follows from it: those linked
    /// to it, up to the nets a perfect source holds.
    /// </summary>
    /// <param name="net">The net; it must be analog.</param>
    /// <param name="outputs">What the outputs on each net bring, by its number.</param>
    /// <returns>The nets worked out, itself included. Valid until the next call.</returns>
    public ReadOnlySpan<int> Solve(int net, ReadOnlySpan<NetSources> outputs)
    {
        Gather(net, outputs);
        Settle();

        // The nets a perfect source holds at the edge did not change: they are left out.
        var solved = 0;
        for (var node = 0; node < _nodeCount; node++)
        {
            var floats = !_perfect[node] && _siemens[node] + Brought(node, -1, out _) < FloatingSiemens;
            for (var n = _netStart[node]; n < _netStart[node + 1]; n++)
            {
                var each = _nets[n];
                _nodeOfNet[each] = -1;
                if (!_expanded[node]) continue;
                _volts[each] = floats ? 0 : _nodeVolts[node];
                _floats[each] = floats;
                _queue[solved++] = each;
            }
        }
        return _queue.AsSpan(0, solved);
    }

    /// <summary>The voltage of an analog net, as last worked out; 0 for one that floats.</summary>
    public double Volts(int net) => _volts[net];

    /// <summary>
    /// The value of an analog net: the drivers' when a strong one holds it, a clean 0 or 1 however loaded, otherwise what
    /// a digital input makes of its voltage, or <see cref="NetValue.Z"/> when nothing sets it.
    /// </summary>
    /// <param name="net">The net.</param>
    /// <param name="drivers">Its drivers, with those of the nets made contacts join to it.</param>
    public NetValue Value(int net, NetDrivers drivers) =>
        drivers.IsHeld ? drivers.Value : _floats[net] ? NetValue.Z : LevelOf(_volts[net]);

    /// <summary>
    /// Gathers the nodes the calculation runs over: the net's, and those links lead to, going no further than a node a
    /// perfect source holds, unless it is the one that changed. Then gathers the branches between them.
    /// </summary>
    private void Gather(int net, ReadOnlySpan<NetSources> outputs)
    {
        _nodeCount = 0;
        _netCount = 0;
        _linkCount = 0;
        AddNode(net, outputs);
        for (var node = 0; node < _nodeCount; node++)
        {
            _expanded[node] = node == 0 || !_perfect[node];
            if (!_expanded[node]) continue;
            for (var n = _netStart[node]; n < _netStart[node + 1]; n++)
            {
                foreach (var link in _links.LinksOf(_nets[n]))
                {
                    if (_links.LinkAt(link).Kind == NetLinkKind.Contact || !_links.IsClosed(link)) continue;
                    var other = _links.OtherEnd(link, _nets[n]);
                    if (_nodeOfNet[other] < 0)
                        AddNode(other, outputs);

                    // Each link once: from its end gathered first, the only one gone through when the other is perfect.
                    var otherNode = _nodeOfNet[other];
                    if (otherNode == node || (otherNode < node && _expanded[otherNode]) || (_perfect[node] && _perfect[otherNode])) continue;
                    _solvedLinks[_linkCount++] = link;
                    _blocks[link] = _links.LinkAt(link).Kind == NetLinkKind.OneWay;
                }
            }
        }
        GatherBranches();
    }

    private void AddNode(int net, ReadOnlySpan<NetSources> outputs)
    {
        var node = _nodeCount++;
        _netStart[node] = _netCount;
        _nets[_netCount++] = net;
        _nodeOfNet[net] = node;
        var sources = new NetSources();
        double siemens = LeakSiemens, amperes = 0;
        for (var n = _netStart[node]; n < _netCount; n++)
        {
            var at = _nets[n];
            sources.Add(outputs[at]);
            for (var s = _sourceStart[at]; s < _sourceStart[at + 1]; s++)
            {
                ref readonly var source = ref _sources[_sourcesOfNet[s]];
                siemens += source.Siemens;
                amperes += source.Siemens * source.Volts;
            }
            foreach (var link in _links.LinksOf(at))
            {
                if (_links.LinkAt(link).Kind != NetLinkKind.Contact || !_links.IsClosed(link)) continue;
                var other = _links.OtherEnd(link, at);
                if (_nodeOfNet[other] >= 0) continue;
                _nodeOfNet[other] = node;
                _nets[_netCount++] = other;
            }
        }
        _netStart[node + 1] = _netCount;
        _perfect[node] = sources.IsPerfect;
        _siemens[node] = siemens + sources.Siemens;
        _amperes[node] = amperes + sources.Amperes;
        _nodeVolts[node] = sources.IsPerfect ? sources.PerfectVolts : 0;
    }

    /// <summary>
    /// Gathers the links side by side between the same two nodes into one branch each, so that they make no loop, and
    /// lists the branches of each node.
    /// </summary>
    private void GatherBranches()
    {
        _branchCount = 0;
        Array.Clear(_branchStart, 0, _nodeCount + 1);
        for (var l = 0; l < _linkCount; l++)
        {
            ref readonly var data = ref _links.LinkAt(_solvedLinks[l]);
            var (first, second) = (_nodeOfNet[data.FirstNet], _nodeOfNet[data.SecondNet]);
            var branch = 0;
            while (branch < _branchCount
                && !(_firstNode[branch] == first && _secondNode[branch] == second)
                && !(_firstNode[branch] == second && _secondNode[branch] == first))
                branch++;
            _branchOfLink[l] = branch;
            if (branch < _branchCount) continue;

            _branchCount++;
            (_firstNode[branch], _secondNode[branch]) = (first, second);
            _branchStart[first + 1]++;
            _branchStart[second + 1]++;
            for (var side = 2 * branch; side < 2 * branch + 2; side++)
                _broughtSiemens[side] = _broughtVolts[side] = 0;
        }

        for (var node = 0; node < _nodeCount; node++)
        {
            _branchStart[node + 1] += _branchStart[node];
            _queue[node] = _branchStart[node];
        }
        for (var branch = 0; branch < _branchCount; branch++)
        {
            _branchesOfNode[_queue[_firstNode[branch]]++] = branch;
            _branchesOfNode[_queue[_secondNode[branch]]++] = branch;
        }
        WorkOutBranches();
    }

    /// <summary>
    /// Works out what each branch is with its links as they conduct: a conductance, and the voltage lost from its first node
    /// to its second before any current goes through.
    /// </summary>
    private void WorkOutBranches()
    {
        Array.Clear(_branchSiemens, 0, _branchCount);
        Array.Clear(_branchVolts, 0, _branchCount);
        for (var l = 0; l < _linkCount; l++)
        {
            if (_blocks[_solvedLinks[l]]) continue;
            ref readonly var data = ref _links.LinkAt(_solvedLinks[l]);
            var branch = _branchOfLink[l];
            var lost = _nodeOfNet[data.FirstNet] == _firstNode[branch] ? data.ThresholdVolts : -data.ThresholdVolts;
            var siemens = _branchSiemens[branch] + 1 / data.Ohms;
            _branchVolts[branch] += (lost - _branchVolts[branch]) / (data.Ohms * siemens);
            _branchSiemens[branch] = siemens;
        }
    }

    private void Settle()
    {
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            PassCount = pass + 1;

            // One way then the other, so that a chain settles in two passes whichever end drives it.
            var moved = false;
            if (pass % 2 == 0)
            {
                for (var node = 0; node < _nodeCount; node++)
                    moved |= Bring(node);
            }
            else
            {
                for (var node = _nodeCount - 1; node >= 0; node--)
                    moved |= Bring(node);
            }
            if (moved) continue;
            if (!SwitchOneOver()) break;
            WorkOutBranches();
        }
        WorkOutVolts();
    }

    /// <summary>Works out what the node brings to those its branches lead to; returns whether any of it moved.</summary>
    private bool Bring(int node)
    {
        var moved = false;
        for (var b = _branchStart[node]; b < _branchStart[node + 1]; b++)
        {
            var branch = _branchesOfNode[b];
            var fromFirst = _firstNode[branch] == node;
            if (_perfect[fromFirst ? _secondNode[branch] : _firstNode[branch]]) continue;

            double siemens = 0, volts = 0;
            if (_branchSiemens[branch] > 0)
            {
                if (_perfect[node])
                {
                    siemens = _branchSiemens[branch];
                    volts = _nodeVolts[node];
                }
                else
                {
                    var total = _siemens[node] + Brought(node, branch, out var amperes);
                    volts = (_amperes[node] + amperes) / total;
                    siemens = total / (1 + total / _branchSiemens[branch]);
                }
                volts += fromFirst ? -_branchVolts[branch] : _branchVolts[branch];

                // It floats too, and brings nothing: nets in a loop would pass their leaks round for ever.
                if (siemens < FloatingSiemens)
                    siemens = volts = 0;
            }

            var to = 2 * branch + (fromFirst ? 1 : 0);
            moved |= Math.Abs(volts - _broughtVolts[to]) > Settled || Math.Abs(siemens - _broughtSiemens[to]) > Settled * siemens;
            _broughtVolts[to] = volts;
            _broughtSiemens[to] = siemens;
        }
        return moved;
    }

    /// <summary>
    /// What every branch but one brings to the node: their conductance, and what they push into it held at 0 V. Summed
    /// without that one, not subtracted: its share may dwarf the others'.
    /// </summary>
    private double Brought(int node, int but, out double amperes)
    {
        double siemens = 0;
        amperes = 0;
        for (var b = _branchStart[node]; b < _branchStart[node + 1]; b++)
        {
            var branch = _branchesOfNode[b];
            if (branch == but) continue;
            var at = 2 * branch + (_firstNode[branch] == node ? 0 : 1);
            siemens += _broughtSiemens[at];
            amperes += _broughtSiemens[at] * _broughtVolts[at];
        }
        return siemens;
    }

    private void WorkOutVolts()
    {
        for (var node = 0; node < _nodeCount; node++)
        {
            if (_perfect[node]) continue;
            var siemens = _siemens[node] + Brought(node, -1, out var amperes);
            _nodeVolts[node] = (_amperes[node] + amperes) / siemens;
        }
    }

    /// <summary>
    /// Switches over the first one-way element that holds back a voltage above its threshold or conducts backwards;
    /// returns whether there was one. The first in a fixed order, one at a time: this always comes to an end.
    /// </summary>
    private bool SwitchOneOver()
    {
        for (var l = 0; l < _linkCount; l++)
        {
            var link = _solvedLinks[l];
            ref readonly var data = ref _links.LinkAt(link);
            if (data.Kind != NetLinkKind.OneWay) continue;
            var above = VoltsWithout(l) - data.ThresholdVolts;
            if (_blocks[link] ? above <= SwitchVolts : above >= -SwitchVolts) continue;
            _blocks[link] = !_blocks[link];
            return true;
        }
        return false;
    }

    /// <summary>
    /// The voltage there would be from one end of a link to the other were it not there: whether it conducts follows from
    /// its sign past the threshold, however little current is at stake.
    /// </summary>
    private double VoltsWithout(int solvedLink)
    {
        var branch = _branchOfLink[solvedLink];
        var (first, second) = (_firstNode[branch], _secondNode[branch]);
        var ohms = Without(first, branch, out var firstVolts) + Without(second, branch, out var secondVolts);

        // The links side by side with it, seen from the first node to the second.
        double siemens = 0, amperes = 0;
        for (var l = 0; l < _linkCount; l++)
        {
            if (l == solvedLink || _branchOfLink[l] != branch || _blocks[_solvedLinks[l]]) continue;
            ref readonly var other = ref _links.LinkAt(_solvedLinks[l]);
            siemens += 1 / other.Ohms;
            amperes += (_nodeOfNet[other.FirstNet] == first ? other.ThresholdVolts : -other.ThresholdVolts) / other.Ohms;
        }
        var volts = (firstVolts - secondVolts + ohms * amperes) / (1 + ohms * siemens);
        return _nodeOfNet[_links.LinkAt(_solvedLinks[solvedLink]).FirstNet] == first ? volts : -volts;
    }

    /// <summary>The node without one of its branches: the resistance it is behind, and its voltage.</summary>
    private double Without(int node, int branch, out double volts)
    {
        volts = _nodeVolts[node];
        if (_perfect[node]) return 0;
        var siemens = _siemens[node] + Brought(node, branch, out var amperes);
        volts = (_amperes[node] + amperes) / siemens;
        return 1 / siemens;
    }
}
