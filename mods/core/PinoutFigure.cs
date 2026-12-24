using System.Globalization;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The <c>pinout</c> figure kind: <c>```pinout &lt;part-id&gt; highlight=&lt;pins&gt;</c> draws a DIP part, or a part with two
/// leads (pin 1 on the left, pin 2 on the right), from its data, pin 1 at the top left, down the left side then up the right side as on the chip, each pin with its
/// number and its name, never translated. <c>highlight=</c>, optional, lists pin numbers separated by
/// commas (<c>highlight=40</c>, <c>highlight=2,4,6</c>) drawn in <see cref="PinoutFigure.Highlight"/>.
/// </summary>
public sealed class PinoutFigureKind : IFigureKind
{
    private const string HighlightOption = "highlight=";

    public string Name => "pinout";

    public IFigure Read(string arguments, Func<string, PartData?> findPart)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(findPart);

        var words = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
            throw new ArgumentException("A pinout names the part it draws: pinout <part-id> highlight=<pins>.", nameof(arguments));

        var part = findPart(words[0]) ?? throw new ArgumentException($"A pinout draws a known part: there is no part {words[0]}.", nameof(arguments));
        if (part.Package is not (DipPackage or TwoLeadPackage))
            throw new ArgumentException($"A pinout draws a DIP part or a part with two leads: {part.Id} is neither.", nameof(arguments));

        var highlighted = new HashSet<int>();
        foreach (var word in words.AsSpan(1))
        {
            if (!word.StartsWith(HighlightOption, StringComparison.Ordinal))
                throw new ArgumentException($"A pinout takes the part and highlight=<pins>, not '{word}'.", nameof(arguments));

            foreach (var pin in word[HighlightOption.Length..].Split(','))
            {
                if (!int.TryParse(pin, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1 || number > part.Pins.Count || !part.HasLeg(number))
                    throw new ArgumentException($"{part.Id} has no pin '{pin}' to highlight: its pins are numbered 1 to {part.Pins.Count}.", nameof(arguments));
                highlighted.Add(number);
            }
        }

        return new PinoutFigure(part, highlighted);
    }
}

/// <summary>A DIP or two-lead part's pinout, drawn from its data, in thousandths of an inch from its top left corner.</summary>
public sealed class PinoutFigure : IFigure
{
    /// <summary>The colour of highlighted pins and their names.</summary>
    public static readonly PaintColor Highlight = new(0xF0, 0xB0, 0x30);

    /// <summary>The colour of a highlighted pin whose expected connections are all there.</summary>
    public static readonly PaintColor RightColour = new(0x4C, 0xD9, 0x64);

    /// <summary>The colour of a highlighted pin joined to what the tech does not expect.</summary>
    public static readonly PaintColor WrongColour = new(0xFF, 0x4B, 0x4B);

    private static readonly IReadOnlyDictionary<int, PinState> EmptyStates = new Dictionary<int, PinState>();

    private static PaintColor ColourOf(PinState state) => state switch
    {
        PinState.Right => RightColour,
        PinState.Wrong => WrongColour,
        _ => Highlight,
    };

    private static readonly PaintColor Body = new(0x26, 0x26, 0x26);
    private static readonly PaintColor Edge = new(0x60, 0x60, 0x60);
    private static readonly PaintColor Lead = new(0xB8, 0xB8, 0xB8);
    private static readonly PaintColor Name = new(0xDC, 0xDC, 0xDC);
    private static readonly PaintColor Number = new(0x9A, 0x9A, 0x9A);

    private const double Pitch = Package.PinPitchMils;
    private const double NameRoom = 360;
    private const double LeadLength = 120;
    private const double BodyWidth = 560;
    private const double TextSize = 56;
    private const double BodyLeft = NameRoom + LeadLength;
    private const double BodyRight = BodyLeft + BodyWidth;
    private const double Width = BodyRight + LeadLength + NameRoom;

    private readonly PartData _part;
    private readonly IReadOnlySet<int> _highlighted;

    internal PinoutFigure(PartData part, IReadOnlySet<int> highlighted)
    {
        _part = part;
        _highlighted = highlighted;
    }

    private int RowCount => _part.Pins.Count / 2;

    public PaintRectangle Bounds => new(0, 0, Width, (RowCount + 1) * Pitch);

    public string? TrackedPartId => _part.Id;

    public IReadOnlyCollection<int> TrackedPins => _highlighted;

    public void Draw(IPainter painter) => Draw(painter, EmptyStates);

    /// <summary>Draws it, each highlighted pin in the colour of its state: <see cref="Highlight"/> pending, <see cref="RightColour"/> right, <see cref="WrongColour"/> wrong.</summary>
    public void Draw(IPainter painter, IReadOnlyDictionary<int, PinState> pinStates)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(pinStates);

        var body = new PaintRectangle(BodyLeft, 0, BodyWidth, Bounds.Height);
        painter.Rectangle(body, Body, new PaintStroke(Edge, 8), cornerRadius: 16);
        var notch = new PaintPathBuilder(new PaintPoint(body.Centre.X - 60, 0))
            .ArcTo(new PaintPoint(body.Centre.X + 60, 0), 60, clockwise: false)
            .Build();
        // The notch marks the pin 1 end of a chip; a part with two leads has no such end.
        if (_part.Package is DipPackage)
            painter.Path(notch, null, new PaintStroke(Edge, 8));

        foreach (var pin in _part.Pins)
        {
            // A leg the package lacks is not drawn; the others keep their places.
            if (!_part.HasLeg(pin.Number))
                continue;
            var left = pin.Number <= RowCount;
            var row = left ? pin.Number - 1 : _part.Pins.Count - pin.Number;
            var y = (row + 1) * Pitch;
            var lit = _highlighted.Contains(pin.Number);
            var litColour = pinStates.TryGetValue(pin.Number, out var state) ? ColourOf(state) : Highlight;
            var colour = lit ? litColour : Lead;

            var (outer, inner) = left ? (BodyLeft - LeadLength, BodyLeft) : (BodyRight + LeadLength, BodyRight);
            painter.Line(new PaintPoint(outer, y), new PaintPoint(inner, y), new PaintStroke(colour, lit ? 24 : 14));

            var number = PaintText.Raw(pin.Number.ToString(CultureInfo.InvariantCulture));
            painter.Text(number, new PaintPoint(left ? inner + 24 : inner - 24, y), TextSize, lit ? litColour : Number, left ? TextAlignment.Left : TextAlignment.Right);
            painter.Text(PaintText.Raw(pin.Name), new PaintPoint(left ? outer - 24 : outer + 24, y), TextSize, lit ? litColour : Name, left ? TextAlignment.Right : TextAlignment.Left);
        }
    }
}
