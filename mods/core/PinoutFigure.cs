using System.Globalization;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The <c>pinout</c> figure kind: <c>```pinout &lt;part-id&gt; highlight=&lt;pins&gt;</c> draws a DIP part from its
/// data, pin 1 at the top left, down the left side then up the right side as on the chip, each pin with its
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
        if (part.Package is not DipPackage)
            throw new ArgumentException($"A pinout draws a DIP part: {part.Id} is not one.", nameof(arguments));

        var highlighted = new HashSet<int>();
        foreach (var word in words.AsSpan(1))
        {
            if (!word.StartsWith(HighlightOption, StringComparison.Ordinal))
                throw new ArgumentException($"A pinout takes the part and highlight=<pins>, not '{word}'.", nameof(arguments));

            foreach (var pin in word[HighlightOption.Length..].Split(','))
            {
                if (!int.TryParse(pin, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1 || number > part.Pins.Count)
                    throw new ArgumentException($"{part.Id} has no pin '{pin}' to highlight: its pins are numbered 1 to {part.Pins.Count}.", nameof(arguments));
                highlighted.Add(number);
            }
        }

        return new PinoutFigure(part, highlighted);
    }
}

/// <summary>A DIP part's pinout, drawn from its data, in thousandths of an inch from its top left corner.</summary>
public sealed class PinoutFigure : IFigure
{
    /// <summary>The colour of highlighted pins and their names.</summary>
    public static readonly PaintColor Highlight = new(0xF0, 0xB0, 0x30);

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

    public void Draw(IPainter painter)
    {
        ArgumentNullException.ThrowIfNull(painter);

        var body = new PaintRectangle(BodyLeft, 0, BodyWidth, Bounds.Height);
        painter.Rectangle(body, Body, new PaintStroke(Edge, 8), cornerRadius: 16);
        var notch = new PaintPathBuilder(new PaintPoint(body.Centre.X - 60, 0))
            .ArcTo(new PaintPoint(body.Centre.X + 60, 0), 60, clockwise: false)
            .Build();
        painter.Path(notch, null, new PaintStroke(Edge, 8));

        foreach (var pin in _part.Pins)
        {
            var left = pin.Number <= RowCount;
            var row = left ? pin.Number - 1 : _part.Pins.Count - pin.Number;
            var y = (row + 1) * Pitch;
            var lit = _highlighted.Contains(pin.Number);
            var colour = lit ? Highlight : Lead;

            var (outer, inner) = left ? (BodyLeft - LeadLength, BodyLeft) : (BodyRight + LeadLength, BodyRight);
            painter.Line(new PaintPoint(outer, y), new PaintPoint(inner, y), new PaintStroke(colour, lit ? 24 : 14));

            var number = PaintText.Raw(pin.Number.ToString(CultureInfo.InvariantCulture));
            painter.Text(number, new PaintPoint(left ? inner + 24 : inner - 24, y), TextSize, lit ? Highlight : Number, left ? TextAlignment.Left : TextAlignment.Right);
            painter.Text(PaintText.Raw(pin.Name), new PaintPoint(left ? outer - 24 : outer + 24, y), TextSize, lit ? Highlight : Name, left ? TextAlignment.Right : TextAlignment.Left);
        }
    }
}
