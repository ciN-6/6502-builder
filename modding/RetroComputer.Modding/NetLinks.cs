namespace RetroComputer.Modding;

/// <summary>What a part puts between two nets: a contact, which joins them while it is made, or a resistor.</summary>
public enum NetLinkKind
{
    /// <summary>A contact a control makes and breaks, such as a push-button's: while made, the two nets are one.</summary>
    Contact,

    /// <summary>A resistor: the two nets stay apart, and each brings its level, weak, to the other (<see cref="NetLinks"/>).</summary>
    Resistor,

    /// <summary>
    /// A one-way element (<see cref="OneWayElementData"/>), from its anode, the first net, to its cathode. It brings no
    /// level: both its nets are analog, and only <see cref="AnalogNets"/> looks at it.
    /// </summary>
    OneWay,
}

/// <summary>A contact, a resistor or a one-way element between two different nets.</summary>
/// <param name="FirstNet">One net, numbered from 0.</param>
/// <param name="SecondNet">The other.</param>
/// <param name="Kind">What joins them.</param>
/// <param name="Ohms">The resistance of a resistor, or the internal one of a one-way element; levels alone do without it, analog nets need it.</param>
/// <param name="ThresholdVolts">The threshold of a one-way element.</param>
public readonly record struct NetLink(int FirstNet, int SecondNet, NetLinkKind Kind, double Ohms = 0, double ThresholdVolts = 0);

/// <summary>
/// The contacts and resistors parts put between nets, and the rule that gives the value of a net they touch, so the
/// engine and the part test bench share it, as they share <see cref="NetDrivers"/>.
/// </summary>
/// <remarks>
/// <para>
/// Nets joined by contacts that are made act as one net: their drivers count together (<see cref="Joined"/>), and a
/// strong 0 and a strong 1 among them are a short circuit. Contacts start broken.
/// </para>
/// <para>
/// A resistor joins two nets without merging them. A net that no strong driver holds (nor one at
/// <see cref="NetValue.X"/>) takes, besides its own weak drivers, what reaches it through resistors, weakened: the
/// value of each net held at the far end of a resistor, and the weak drivers of each net that is not held, whose own
/// resistors lead on further. So a pull-up gives a weak 1, a strong driver on the far side of the pin wins, and two
/// resistors in series carry a weak level without making it strong. The value follows from the drivers alone, never
/// from the values nets had before: a resistor never feeds its own level back to itself, and nothing it does can
/// oscillate.
/// </para>
/// <para>
/// Building the links allocates; <see cref="SetClosed"/>, <see cref="Open"/>, <see cref="Neighbourhood"/>, <see cref="JoinedNets"/>,
/// <see cref="Joined"/> and <see cref="Resolve"/> do not. They are not thread-safe.
/// </para>
/// </remarks>
public sealed class NetLinks
{
    private const int NoComponent = -1;

    private readonly NetLink[] _links;
    private readonly bool[] _closed;
    private readonly bool[] _open;
    private readonly int[] _linkStart;
    private readonly int[] _linksOfNet;
    private readonly int[] _componentOf;
    private readonly int[] _componentStart;
    private readonly int[] _componentNets;
    private readonly int[] _seen;
    private readonly int[] _queue;
    private readonly int[] _group;
    private int _stamp;

    /// <param name="netCount">How many nets there are, numbered from 0.</param>
    /// <param name="links">The contacts and resistors between them.</param>
    /// <exception cref="ArgumentException">A link names a net that does not exist, or joins a net to itself.</exception>
    public NetLinks(int netCount, IReadOnlyList<NetLink> links)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(netCount);
        ArgumentNullException.ThrowIfNull(links);
        foreach (var link in links)
        {
            if ((uint)link.FirstNet >= (uint)netCount || (uint)link.SecondNet >= (uint)netCount)
                throw new ArgumentException($"A link joins the nets {link.FirstNet} and {link.SecondNet}; there are {netCount}.", nameof(links));
            if (link.FirstNet == link.SecondNet)
                throw new ArgumentException($"A link joins the net {link.FirstNet} to itself.", nameof(links));
        }

        NetCount = netCount;
        _links = [.. links];
        _closed = new bool[_links.Length];
        _open = new bool[_links.Length];

        // The links of each net, in the order they were given.
        _linkStart = new int[netCount + 1];
        foreach (var link in _links)
        {
            _linkStart[link.FirstNet + 1]++;
            _linkStart[link.SecondNet + 1]++;
        }
        for (var net = 0; net < netCount; net++)
            _linkStart[net + 1] += _linkStart[net];
        _linksOfNet = new int[2 * _links.Length];
        var next = (int[])_linkStart.Clone();
        for (var l = 0; l < _links.Length; l++)
        {
            _linksOfNet[next[_links[l].FirstNet]++] = l;
            _linksOfNet[next[_links[l].SecondNet]++] = l;
        }

        // The nets linked to each other, directly or not, whether contacts are made or broken.
        _componentOf = new int[netCount];
        Array.Fill(_componentOf, NoComponent);
        var nets = new List<int>();
        var starts = new List<int>();
        var stack = new Stack<int>();
        for (var net = 0; net < netCount; net++)
        {
            if (_componentOf[net] != NoComponent || _linkStart[net] == _linkStart[net + 1]) continue;

            var component = starts.Count;
            starts.Add(nets.Count);
            _componentOf[net] = component;
            stack.Push(net);
            while (stack.Count > 0)
            {
                var at = stack.Pop();
                nets.Add(at);
                for (var i = _linkStart[at]; i < _linkStart[at + 1]; i++)
                {
                    var other = OtherEnd(_linksOfNet[i], at);
                    if (_componentOf[other] != NoComponent) continue;
                    _componentOf[other] = component;
                    stack.Push(other);
                }
            }
        }
        starts.Add(nets.Count);
        _componentStart = [.. starts];
        _componentNets = [.. nets];

        _seen = new int[netCount];
        _queue = new int[netCount];
        _group = new int[netCount];
    }

    /// <summary>How many nets there are.</summary>
    public int NetCount { get; }

    /// <summary>The links, in the order they were given; a link's index is its place here.</summary>
    public IReadOnlyList<NetLink> Links => _links;

    /// <summary>Whether a contact is made; a resistor or a one-way element is in place until it burns out (<see cref="Open"/>).</summary>
    /// <exception cref="IndexOutOfRangeException">There is no such link.</exception>
    public bool IsClosed(int link) => _links[link].Kind == NetLinkKind.Contact ? _closed[link] : !_open[link];

    /// <summary>
    /// Opens a resistor or a one-way element that burnt out, for good: it joins nothing any more. The values of the nets of
    /// <see cref="Neighbourhood"/> may change.
    /// </summary>
    /// <exception cref="IndexOutOfRangeException">There is no such link.</exception>
    /// <exception cref="InvalidOperationException">The link is a contact.</exception>
    public void Open(int link)
    {
        if (_links[link].Kind == NetLinkKind.Contact)
            throw new InvalidOperationException($"The link {link} is a contact; it is made or broken, it does not burn out.");
        _open[link] = true;
    }

    /// <summary>Makes or breaks a contact. The values of the nets of <see cref="Neighbourhood"/> may change.</summary>
    /// <exception cref="IndexOutOfRangeException">There is no such link.</exception>
    /// <exception cref="InvalidOperationException">The link is not a contact.</exception>
    public void SetClosed(int link, bool closed)
    {
        if (_links[link].Kind != NetLinkKind.Contact)
            throw new InvalidOperationException($"The link {link} is not a contact; only a contact is made or broken.");
        _closed[link] = closed;
    }

    /// <summary>Changes the resistance of a resistor, as a knob sets it. The voltages of the nets of <see cref="Neighbourhood"/> may change.</summary>
    /// <exception cref="IndexOutOfRangeException">There is no such link.</exception>
    /// <exception cref="InvalidOperationException">The link is a contact.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The resistance is not more than 0, or not finite.</exception>
    public void SetOhms(int link, double ohms)
    {
        if (_links[link].Kind == NetLinkKind.Contact)
            throw new InvalidOperationException($"The link {link} is a contact; it has no resistance.");
        if (!(ohms > 0) || !double.IsFinite(ohms))
            throw new ArgumentOutOfRangeException(nameof(ohms), ohms, "A resistance is more than 0 ohms and finite.");
        _links[link] = _links[link] with { Ohms = ohms };
    }

    /// <summary>Whether a link touches the net; the value of a net none touches is its own drivers'.</summary>
    public bool IsLinked(int net) => _componentOf[net] != NoComponent;

    /// <summary>
    /// The nets whose value may follow from this net's drivers, itself included: every net linked to it, directly or
    /// through others, whether contacts are made or not. Empty for a net no link touches.
    /// </summary>
    public ReadOnlySpan<int> Neighbourhood(int net)
    {
        var component = _componentOf[net];
        return component == NoComponent
            ? []
            : _componentNets.AsSpan(_componentStart[component], _componentStart[component + 1] - _componentStart[component]);
    }

    /// <summary>
    /// The nets that made contacts join to this one into one, itself first. Valid until the next call to a member of
    /// this instance.
    /// </summary>
    public ReadOnlySpan<int> JoinedNets(int net)
    {
        NextStamp();
        return _group.AsSpan(0, Gather(net));
    }

    /// <summary>The drivers of the net and of every net made contacts join to it, which act as one net.</summary>
    /// <param name="net">The net.</param>
    /// <param name="own">The drivers on each net, by its number: its own pins' only.</param>
    public NetDrivers Joined(int net, ReadOnlySpan<NetDrivers> own)
    {
        NextStamp();
        return DriversOf(Gather(net), own);
    }

    /// <summary>The value of the net, from the drivers on each net and the links between them.</summary>
    /// <param name="net">The net.</param>
    /// <param name="own">The drivers on each net, by its number: its own pins' only.</param>
    public NetValue Resolve(int net, ReadOnlySpan<NetDrivers> own)
    {
        if (_componentOf[net] == NoComponent)
            return own[net].Value;

        NextStamp();
        var joined = Gather(net);
        var result = DriversOf(joined, own);
        if (result.IsHeld)
            return result.Value;

        // Through resistors, group of joined nets by group: a held group gives its value, weak, and goes no further;
        // any other gives its weak drivers and leads on.
        var tail = Enqueue(joined, 0);
        for (var head = 0; head < tail; head++)
        {
            var at = _queue[head];
            for (var i = _linkStart[at]; i < _linkStart[at + 1]; i++)
            {
                var link = _linksOfNet[i];
                if (_links[link].Kind != NetLinkKind.Resistor || _open[link]) continue;
                var other = OtherEnd(link, at);
                if (_seen[other] == _stamp) continue;

                var count = Gather(other);
                var drivers = DriversOf(count, own);
                if (drivers.IsHeld)
                {
                    result.AddWeakened(drivers.Value);
                }
                else
                {
                    result.Add(drivers);
                    tail = Enqueue(count, tail);
                }
            }
        }
        return result.Value;
    }

    /// <summary>The links that touch the net, by their index.</summary>
    internal ReadOnlySpan<int> LinksOf(int net) => _linksOfNet.AsSpan(_linkStart[net], _linkStart[net + 1] - _linkStart[net]);

    /// <summary>A link, read in place.</summary>
    internal ref readonly NetLink LinkAt(int link) => ref _links[link];

    /// <summary>The net at the other end of a link.</summary>
    internal int OtherEnd(int link, int net) => _links[link].FirstNet == net ? _links[link].SecondNet : _links[link].FirstNet;

    private void NextStamp()
    {
        if (_stamp == int.MaxValue)
        {
            Array.Clear(_seen);
            _stamp = 0;
        }
        _stamp++;
    }

    /// <summary>
    /// Gathers into <see cref="_group"/> the net, not yet seen under the current stamp, and those made contacts join
    /// to it, marking them seen.
    /// </summary>
    private int Gather(int net)
    {
        _seen[net] = _stamp;
        _group[0] = net;
        var count = 1;
        for (var g = 0; g < count; g++)
        {
            var at = _group[g];
            for (var i = _linkStart[at]; i < _linkStart[at + 1]; i++)
            {
                var link = _linksOfNet[i];
                if (_links[link].Kind != NetLinkKind.Contact || !_closed[link]) continue;
                var other = OtherEnd(link, at);
                if (_seen[other] == _stamp) continue;
                _seen[other] = _stamp;
                _group[count++] = other;
            }
        }
        return count;
    }

    private NetDrivers DriversOf(int count, ReadOnlySpan<NetDrivers> own)
    {
        var drivers = new NetDrivers();
        for (var g = 0; g < count; g++)
            drivers.Add(own[_group[g]]);
        return drivers;
    }

    private int Enqueue(int count, int tail)
    {
        for (var g = 0; g < count; g++)
            _queue[tail++] = _group[g];
        return tail;
    }
}
