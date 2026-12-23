using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using RetroComputer.Game;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using TextAlignment = RetroComputer.Modding.TextAlignment;

namespace RetroComputer.View.Workbenches;

/// <summary>
/// <see cref="IPainter"/> directly over Avalonia's <see cref="DrawingContext"/>, inside a control's
/// <c>Render</c>: no draw list of its own, since the compositor keeps each control's drawing until it is
/// invalidated. Brushes and pens are immutable and cached for the whole application.
/// </summary>
internal sealed class DrawingContextPainter(DrawingContext context, Localizer localizer, FontFamily font) : IOrientedTextPainter
{
    private static readonly ConcurrentDictionary<PaintColor, ImmutableSolidColorBrush> Brushes = new();
    private static readonly ConcurrentDictionary<PaintStroke, ImmutablePen> Pens = new();

    /// <summary>The workbench has no pins: a part's own painter, in its coordinates, has.</summary>
    public IReadOnlyList<PaintPoint> Pins => [];

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => context.DrawLine(Pen(stroke), At(from), At(to));

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0) =>
        context.DrawRectangle(Brush(fill), Pen(stroke), new Rect(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height), cornerRadius, cornerRadius);

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
        context.DrawEllipse(Brush(fill), Pen(stroke), At(centre), radiusX, radiusY);

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null)
    {
        var geometry = new StreamGeometry();
        using (var figures = geometry.Open())
        {
            var open = false;
            foreach (var segment in path.Segments)
            {
                switch (segment)
                {
                    case MoveTo move:
                        if (open)
                            figures.EndFigure(false);
                        figures.BeginFigure(At(move.To), isFilled: fill is not null);
                        open = true;
                        break;
                    case LineTo line:
                        figures.LineTo(At(line.To));
                        break;
                    case ArcTo arc:
                        figures.ArcTo(At(arc.To), new Size(arc.RadiusX, arc.RadiusY), 0, arc.IsLargeArc,
                            arc.Clockwise ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
                        break;
                    case QuadraticTo curve:
                        figures.QuadraticBezierTo(At(curve.Control), At(curve.To));
                        break;
                    case CubicTo curve:
                        figures.CubicBezierTo(At(curve.Control1), At(curve.Control2), At(curve.To));
                        break;
                    case ClosePath:
                        figures.EndFigure(true);
                        open = false;
                        break;
                }
            }

            if (open)
                figures.EndFigure(false);
        }

        context.DrawGeometry(Brush(fill), Pen(stroke), geometry);
    }

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left)
    {
        var shown = text.IsKey ? localizer.Format(new Message(text.Text, [.. text.Arguments.Select(ToMessageArgument)])) : text.Text;
        var formatted = new FormattedText(shown, localizer.Culture, FlowDirection.LeftToRight, new Typeface(font), size, Brush(colour));
        var x = alignment switch
        {
            TextAlignment.Centre => at.X - formatted.Width / 2,
            TextAlignment.Right => at.X - formatted.Width,
            _ => at.X,
        };
        context.DrawText(formatted, new Point(x, at.Y - formatted.Height / 2));
    }

    /// <summary>A text turned with its part, around its anchor: upside down at a half turn, as a silkscreen is.</summary>
    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment, Orientation orientation)
    {
        var turn = Matrix.CreateTranslation(-at.X, -at.Y) * Matrix.CreateRotation(Math.PI / 180 * (int)orientation)
            * Matrix.CreateTranslation(at.X, at.Y);
        using (context.PushTransform(turn))
            Text(text, at, size, colour, alignment);
    }

    private static Point At(PaintPoint point) => new(point.X, point.Y);

    private static ImmutableSolidColorBrush? Brush(PaintColor? colour) =>
        colour is { } value ? Brushes.GetOrAdd(value, each => new ImmutableSolidColorBrush(Color.FromArgb(each.A, each.R, each.G, each.B))) : null;

    private static ImmutablePen? Pen(PaintStroke? stroke) =>
        stroke is { } value
            ? Pens.GetOrAdd(value, each => new ImmutablePen(
                Brush(each.Colour), each.Thickness, null,
                each.RoundCaps ? PenLineCap.Round : PenLineCap.Flat,
                each.RoundCaps ? PenLineJoin.Round : PenLineJoin.Miter))
            : null;

    private static ImmutablePen Pen(PaintStroke stroke) => Pen((PaintStroke?)stroke)!;

    private static MessageArgument ToMessageArgument(TextArgument argument) => argument.Kind switch
    {
        TextArgumentKind.Key => MessageArgument.Key(argument.Name, argument.Text),
        TextArgumentKind.Number => MessageArgument.Number(argument.Name, argument.Value, argument.Decimals),
        TextArgumentKind.Quantity => MessageArgument.Quantity(argument.Name, argument.Value, new Unit(argument.Text), argument.Decimals),
        _ => MessageArgument.Raw(argument.Name, argument.Text),
    };
}
