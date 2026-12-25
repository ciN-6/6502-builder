using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// Decides, from the Topology alone, whether each pin of a figure stands as the tech's expected connections say: right,
/// wrong, or not decided yet. It compares Nets, never levels, so the power on or off changes nothing, and it is pure: the
/// caller runs it when the build's Topology changes.
/// </summary>
public static class ExpectedConnectionsEvaluator
{
    /// <summary>
    /// The state of each of <paramref name="pins"/> of the figure of <paramref name="partId"/>. A pin the tech declares
    /// nothing for, a part not placed, a pin joined to nothing, a connection started but incomplete: <see cref="PinState.Pending"/>.
    /// When several copies of the part are placed, the states are those of the copy with the most <see cref="PinState.Right"/>
    /// pins among <paramref name="pins"/>, the first in the Topology's order on a tie. Only installed parts count.
    /// </summary>
    /// <returns>One entry per distinct pin of <paramref name="pins"/>.</returns>
    public static IReadOnlyDictionary<int, PinState> Evaluate(
        ExpectedConnections expected, Topology topology, string partId, IReadOnlyCollection<int> pins)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(partId);
        ArgumentNullException.ThrowIfNull(pins);

        var world = new World(expected, topology);
        Dictionary<int, PinState>? best = null;
        var bestRight = -1;
        for (var index = 0; index < topology.Parts.Length; index++)
        {
            var part = topology.Parts[index];
            if (part.Standing != PartStanding.Installed || part.Part.PartId != partId)
                continue;
            var states = new Dictionary<int, PinState>(pins.Count);
            var right = 0;
            foreach (var pin in pins)
            {
                var state = world.StateOf(index, pin);
                states[pin] = state;
                if (state == PinState.Right)
                    right++;
            }
            if (right > bestRight)
            {
                best = states;
                bestRight = right;
            }
        }
        if (best is not null)
            return best;

        var pending = new Dictionary<int, PinState>(pins.Count);
        foreach (var pin in pins)
            pending[pin] = PinState.Pending;
        return pending;
    }

    private sealed class World
    {
        private readonly ExpectedConnections _expected;
        private readonly Topology _topology;
        private readonly Dictionary<int, List<(int Part, int Pin)>> _pinsByNet = [];
        private readonly HashSet<int> _plus = [];
        private readonly HashSet<int> _minus = [];

        public World(ExpectedConnections expected, Topology topology)
        {
            _expected = expected;
            _topology = topology;
            for (var index = 0; index < topology.Parts.Length; index++)
            {
                var part = topology.Parts[index];
                if (part.Standing != PartStanding.Installed)
                    continue;
                for (var pin = 1; pin <= part.NetOfPin.Length; pin++)
                {
                    var net = part.NetOfPin[pin - 1];
                    if (net < 0)
                        continue;
                    if (!_pinsByNet.TryGetValue(net, out var list))
                        _pinsByNet[net] = list = [];
                    list.Add((index, pin));
                    var reference = new PinRef(part.Part.PartId, pin);
                    if (reference == expected.Plus)
                        _plus.Add(net);
                    if (reference == expected.Minus)
                        _minus.Add(net);
                }
            }
        }

        public PinState StateOf(int partIndex, int pin)
        {
            var part = _topology.Parts[partIndex];
            var self = new PinRef(part.Part.PartId, pin);
            if (!_expected.TryGetPin(self, out var declared) || pin < 1 || pin > part.NetOfPin.Length)
                return PinState.Pending;
            var net = part.NetOfPin[pin - 1];
            if (net < 0)
                return PinState.Pending;

            if (IsWrong(partIndex, self, declared, net))
                return PinState.Wrong;
            foreach (var link in declared.All)
            {
                if (!Holds(link, net, partIndex, pin))
                    return PinState.Pending;
            }
            return PinState.Right;
        }

        private bool IsWrong(int partIndex, PinRef self, ExpectedPin declared, int net)
        {
            var onPlus = _plus.Contains(net);
            var onMinus = _minus.Contains(net);
            var directPlus = NamesDirectly(declared, ConnectionTargetKind.Plus);
            var directMinus = NamesDirectly(declared, ConnectionTargetKind.Minus);
            if ((onPlus && onMinus) || (onPlus && !directPlus) || (onMinus && !directMinus))
                return true;

            var foreign = false;
            var foreignExpected = false;
            foreach (var (otherPart, otherPin) in _pinsByNet[net])
            {
                var other = new PinRef(_topology.Parts[otherPart].Part.PartId, otherPin);
                if (otherPart == partIndex)
                {
                    if (other == self || IsTarget(declared, other))
                        continue;
                    // Two pins that may each go to either rail, the legs of a capacitor, belong on one each: together they do nothing.
                    if (directPlus && directMinus && _expected.TryGetPin(other, out var twin) && twin.Key == declared.Key)
                        return true;
                    if (!_expected.TryGetPin(other, out var otherDeclared))
                        return true;
                    // Two pins of a chip that both accept a rail meet on it: CE tied low shares the minus rail with GND and OE.
                    var shareRail = (onPlus && directPlus && NamesDirectly(otherDeclared, ConnectionTargetKind.Plus))
                        || (onMinus && directMinus && NamesDirectly(otherDeclared, ConnectionTargetKind.Minus));
                    if (otherDeclared.Key != declared.Key && !shareRail)
                        return true;
                    continue;
                }
                foreign = true;
                if (IsTarget(declared, other) || GoesThrough(declared, other.PartId))
                    foreignExpected = true;
            }
            if (!foreign)
                return false;
            return !(foreignExpected || (onPlus && directPlus) || (onMinus && directMinus));
        }

        private static bool NamesDirectly(ExpectedPin declared, ConnectionTargetKind kind)
        {
            foreach (var link in declared.All)
            {
                if (link.Through is not null)
                    continue;
                foreach (var target in link.To)
                {
                    if (target.Kind == kind)
                        return true;
                }
            }
            return false;
        }

        private static bool IsTarget(ExpectedPin declared, PinRef pin)
        {
            foreach (var link in declared.All)
            {
                foreach (var target in link.To)
                {
                    if (target.Kind == ConnectionTargetKind.Pin && target.Pin == pin)
                        return true;
                }
            }
            return false;
        }

        private static bool GoesThrough(ExpectedPin declared, string partId)
        {
            foreach (var link in declared.All)
            {
                if (link.Through == partId)
                    return true;
            }
            return false;
        }

        private bool Holds(ExpectedLink link, int net, int selfPart, int selfPin)
        {
            if (link.Through is null)
                return AnyTargetOn(link, net, selfPart, selfPin);

            for (var index = 0; index < _topology.Parts.Length; index++)
            {
                var through = _topology.Parts[index];
                if (through.Standing != PartStanding.Installed || through.Part.PartId != link.Through)
                    continue;
                for (var a = 0; a < through.NetOfPin.Length; a++)
                {
                    if (through.NetOfPin[a] != net)
                        continue;
                    for (var b = 0; b < through.NetOfPin.Length; b++)
                    {
                        var far = through.NetOfPin[b];
                        if (b != a && far >= 0 && far != net && AnyTargetOn(link, far, -1, 0))
                            return true;
                    }
                }
            }
            return false;
        }

        private bool AnyTargetOn(ExpectedLink link, int net, int selfPart, int selfPin)
        {
            foreach (var target in link.To)
            {
                switch (target.Kind)
                {
                    case ConnectionTargetKind.Plus when _plus.Contains(net):
                    case ConnectionTargetKind.Minus when _minus.Contains(net):
                        return true;
                    case ConnectionTargetKind.Pin when _pinsByNet.TryGetValue(net, out var list):
                        foreach (var (part, pin) in list)
                        {
                            if ((part == selfPart && pin == selfPin) || pin != target.Pin.Pin)
                                continue;
                            if (_topology.Parts[part].Part.PartId == target.Pin.PartId)
                                return true;
                        }
                        break;
                }
            }
            return false;
        }
    }
}
