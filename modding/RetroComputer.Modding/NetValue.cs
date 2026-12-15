namespace RetroComputer.Modding;

/// <summary>
/// The value of a net, or what a pin drives onto it: a level times a strength.
/// </summary>
/// <remarks>
/// The default value is <see cref="Z"/>: a net no one drives floats. When several drivers share a net,
/// <see cref="NetDrivers"/> gives its value.
/// </remarks>
public enum NetValue : byte
{
    /// <summary>High impedance: not driven, or released.</summary>
    Z = 0,

    /// <summary>A weak 0, such as a pull-down resistor.</summary>
    Weak0,

    /// <summary>A weak 1, such as a pull-up resistor.</summary>
    Weak1,

    /// <summary>A strong 0, driven by an output.</summary>
    Strong0,

    /// <summary>A strong 1, driven by an output.</summary>
    Strong1,

    /// <summary>Unknown: drivers of the same strength disagree, or a part drives no defined level.</summary>
    X,
}

/// <summary>The level of a net value, whatever its strength.</summary>
public static class NetValueExtensions
{
    /// <summary>Whether the value is a 1, weak or strong.</summary>
    public static bool IsHigh(this NetValue value) => value is NetValue.Strong1 or NetValue.Weak1;

    /// <summary>Whether the value is a 0, weak or strong.</summary>
    public static bool IsLow(this NetValue value) => value is NetValue.Strong0 or NetValue.Weak0;
}

/// <summary>
/// The drivers of one net, added one at a time, and the value they give it: the strongest drivers win,
/// drivers of that strength that disagree give <see cref="NetValue.X"/>, a driver at
/// <see cref="NetValue.X"/> makes the net <see cref="NetValue.X"/>, and no driver leaves it at
/// <see cref="NetValue.Z"/>. The order of drivers does not matter.
/// </summary>
/// <remarks>
/// The rule cannot be applied two values at a time: two weak drivers that disagree give
/// <see cref="NetValue.X"/>, yet a strong driver added to them still wins. This struct keeps which levels
/// each strength saw.
/// </remarks>
public struct NetDrivers
{
    private const int Strong0Seen = 1, Strong1Seen = 2, Weak0Seen = 4, Weak1Seen = 8, XSeen = 16;

    private int _seen;

    /// <summary>Adds one driver of the net.</summary>
    public void Add(NetValue value)
    {
        _seen |= value switch
        {
            NetValue.Strong0 => Strong0Seen,
            NetValue.Strong1 => Strong1Seen,
            NetValue.Weak0 => Weak0Seen,
            NetValue.Weak1 => Weak1Seen,
            NetValue.X => XSeen,
            _ => 0,
        };
    }

    /// <summary>Adds every driver of another set, such as the drivers of a net a closed contact joins to this one.</summary>
    public void Add(NetDrivers others) => _seen |= others._seen;

    /// <summary>
    /// Adds what a driver gives through a resistor: its level, weak. A strong or weak level arrives weak, an
    /// <see cref="NetValue.X"/> as both weak levels at once, so that it gives <see cref="NetValue.X"/> unless a strong
    /// driver wins, and <see cref="NetValue.Z"/> adds nothing.
    /// </summary>
    public void AddWeakened(NetValue value)
    {
        _seen |= value switch
        {
            NetValue.Strong0 or NetValue.Weak0 => Weak0Seen,
            NetValue.Strong1 or NetValue.Weak1 => Weak1Seen,
            NetValue.X => Weak0Seen | Weak1Seen,
            _ => 0,
        };
    }

    /// <summary>
    /// Whether a strong driver or one at <see cref="NetValue.X"/> holds the net: what reaches it through a
    /// resistor then changes nothing.
    /// </summary>
    public readonly bool IsHeld => (_seen & (Strong0Seen | Strong1Seen | XSeen)) != 0;

    /// <summary>Whether a strong 0 and a strong 1 drive the net at once: a short circuit.</summary>
    public readonly bool IsShorted => (_seen & (Strong0Seen | Strong1Seen)) == (Strong0Seen | Strong1Seen);

    /// <summary>The value of the net with the drivers added so far.</summary>
    public readonly NetValue Value
    {
        get
        {
            if ((_seen & XSeen) != 0) return NetValue.X;
            return (_seen & (Strong0Seen | Strong1Seen)) switch
            {
                Strong0Seen => NetValue.Strong0,
                Strong1Seen => NetValue.Strong1,
                0 => (_seen & (Weak0Seen | Weak1Seen)) switch
                {
                    Weak0Seen => NetValue.Weak0,
                    Weak1Seen => NetValue.Weak1,
                    0 => NetValue.Z,
                    _ => NetValue.X,
                },
                _ => NetValue.X,
            };
        }
    }

    /// <summary>The value of a net with these drivers.</summary>
    public static NetValue Resolve(ReadOnlySpan<NetValue> drivers)
    {
        var net = new NetDrivers();
        foreach (var driver in drivers)
            net.Add(driver);
        return net.Value;
    }
}
