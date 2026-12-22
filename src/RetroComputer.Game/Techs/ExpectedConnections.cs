using System.Globalization;

namespace RetroComputer.Game;

/// <summary>A pin of a part: <c>core.w65c02s/8</c> is pin 8 of <c>core.w65c02s</c>.</summary>
/// <param name="PartId">The part's id.</param>
/// <param name="Pin">The pin's number, from 1.</param>
public readonly record struct PinRef(string PartId, int Pin)
{
    /// <summary>Reads <c>part-id/pin-number</c>.</summary>
    /// <exception cref="ArgumentException">The text is not of that form.</exception>
    public static PinRef Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var slash = text.LastIndexOf('/');
        if (slash <= 0 || !int.TryParse(text.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var pin) || pin < 1)
            throw new ArgumentException($"'{text}' is not a pin: a part id, a slash and the pin's number, such as 'core.w65c02s/8'.", nameof(text));
        return new PinRef(text[..slash], pin);
    }

    /// <inheritdoc/>
    public override string ToString() => $"{PartId}/{Pin.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>What an expected connection may end at.</summary>
public enum ConnectionTargetKind
{
    /// <summary>The Net of the plus rail.</summary>
    Plus,

    /// <summary>The Net of the minus rail.</summary>
    Minus,

    /// <summary>The Net of a pin of a part.</summary>
    Pin,
}

/// <summary>One end an expected connection may reach: a rail or a pin of a part.</summary>
public readonly record struct ConnectionTarget(ConnectionTargetKind Kind, PinRef Pin = default)
{
    /// <summary>The plus rail, written <c>"+"</c>.</summary>
    public static ConnectionTarget Plus { get; } = new(ConnectionTargetKind.Plus);

    /// <summary>The minus rail, written <c>"-"</c>.</summary>
    public static ConnectionTarget Minus { get; } = new(ConnectionTargetKind.Minus);

    /// <summary>A pin of a part.</summary>
    public static ConnectionTarget Of(PinRef pin) => new(ConnectionTargetKind.Pin, pin);

    /// <summary>Reads <c>"+"</c>, <c>"-"</c> or <c>part-id/pin-number</c>.</summary>
    /// <exception cref="ArgumentException">The text is none of them.</exception>
    public static ConnectionTarget Parse(string text) => text switch
    {
        "+" => Plus,
        "-" => Minus,
        _ => Of(PinRef.Parse(text)),
    };

    /// <inheritdoc/>
    public override string ToString() => Kind switch
    {
        ConnectionTargetKind.Plus => "+",
        ConnectionTargetKind.Minus => "-",
        _ => Pin.ToString(),
    };
}

/// <summary>
/// One link of an expected connection: the pin is joined to any one of <see cref="To"/>, directly or, if
/// <see cref="Through"/> is given, through a copy of that part (a resistor, a push-button), pressed or not.
/// </summary>
public sealed class ExpectedLink
{
    /// <param name="to">The alternatives, any one accepted; at least one.</param>
    /// <param name="through">The id of the part the link goes through; <see langword="null"/> for a direct link.</param>
    /// <exception cref="ArgumentException">There is no alternative.</exception>
    public ExpectedLink(IReadOnlyList<ConnectionTarget> to, string? through = null)
    {
        ArgumentNullException.ThrowIfNull(to);
        if (to.Count == 0)
            throw new ArgumentException("A link of an expected connection has at least one alternative (to).", nameof(to));
        if (through is not null && string.IsNullOrWhiteSpace(through))
            throw new ArgumentException("The part a link goes through is a part id.", nameof(through));
        To = [.. to];
        Through = through;
    }

    /// <summary>The alternatives, any one accepted.</summary>
    public IReadOnlyList<ConnectionTarget> To { get; }

    /// <summary>The id of the part the link goes through, if any.</summary>
    public string? Through { get; }

    internal string Key => (Through ?? "") + ">" + string.Join('|', To.Select(target => target.ToString()).Order(StringComparer.Ordinal));
}

/// <summary>What a tech declares a pin should be joined to: every link must hold.</summary>
public sealed class ExpectedPin
{
    /// <param name="pin">The pin.</param>
    /// <param name="all">Its links, all required; at least one.</param>
    /// <exception cref="ArgumentException">There is no link.</exception>
    public ExpectedPin(PinRef pin, IReadOnlyList<ExpectedLink> all)
    {
        ArgumentNullException.ThrowIfNull(all);
        if (all.Count == 0)
            throw new ArgumentException($"The pin '{pin}' of an expected connection has at least one link (all).", nameof(all));
        Pin = pin;
        All = [.. all];
        Key = string.Join(';', All.Select(link => link.Key).Order(StringComparer.Ordinal));
    }

    /// <summary>The pin it is declared for.</summary>
    public PinRef Pin { get; }

    /// <summary>Its links, all required.</summary>
    public IReadOnlyList<ExpectedLink> All { get; }

    /// <summary>The same for two declarations that expect the same: pins that touch and expect the same are fine.</summary>
    internal string Key { get; }
}

/// <summary>
/// The expected connections of a tech, read from the <c>expectedConnections</c> member of its file: the two rails, and
/// what some pins of some parts should be joined to. A pin with no entry is untracked.
/// </summary>
public sealed class ExpectedConnections
{
    private readonly Dictionary<PinRef, ExpectedPin> _byPin;

    /// <param name="plus">The pin whose Net is the plus rail: <c>core.power-module/1</c>.</param>
    /// <param name="minus">The pin whose Net is the minus rail.</param>
    /// <param name="pins">The declared pins; at least one, each once.</param>
    /// <exception cref="ArgumentException">There is no pin, or a pin is declared twice.</exception>
    public ExpectedConnections(PinRef plus, PinRef minus, IReadOnlyList<ExpectedPin> pins)
    {
        ArgumentNullException.ThrowIfNull(pins);
        if (pins.Count == 0)
            throw new ArgumentException("Expected connections declare at least one pin (pins).", nameof(pins));
        _byPin = new Dictionary<PinRef, ExpectedPin>(pins.Count);
        foreach (var pin in pins)
        {
            if (!_byPin.TryAdd(pin.Pin, pin))
                throw new ArgumentException($"The pin '{pin.Pin}' has two entries in the expected connections.", nameof(pins));
        }
        Plus = plus;
        Minus = minus;
        Pins = [.. pins];
    }

    /// <summary>The pin whose Net is the plus rail.</summary>
    public PinRef Plus { get; }

    /// <summary>The pin whose Net is the minus rail.</summary>
    public PinRef Minus { get; }

    /// <summary>The declared pins, in file order.</summary>
    public IReadOnlyList<ExpectedPin> Pins { get; }

    /// <summary>What a pin should be joined to; <see langword="false"/> if the tech declares nothing for it.</summary>
    public bool TryGetPin(PinRef pin, out ExpectedPin expected) => _byPin.TryGetValue(pin, out expected!);
}
