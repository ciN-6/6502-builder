using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RetroComputer.Modding;
using RetroComputer.View.Look;
using RetroComputer.View.Workbenches;

namespace RetroComputer.View.Explanations;

/// <summary>
/// A figure of an explanation, drawn by code through <see cref="IPainter"/> at <see cref="PixelsPerMil"/>,
/// smaller when the panel is narrower than the figure.
/// </summary>
public sealed class FigureControl : Control
{
    /// <summary>Pixels to a thousandth of an inch: a 40-pin DIP's pinout is about 300 pixels wide.</summary>
    public const double PixelsPerMil = 0.2;

    public FigureControl(IFigure figure)
    {
        ArgumentNullException.ThrowIfNull(figure);
        Figure = figure;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
    }

    /// <summary>What it draws.</summary>
    public IFigure Figure { get; }

    /// <summary>
    /// How the pins the figure tracks stand, drawn with; none, or a pin missing, is <see cref="PinState.Pending"/>. Setting it
    /// draws the figure again, and only that: the figure is not drawn again per frame.
    /// </summary>
    public IReadOnlyDictionary<int, PinState> PinStates
    {
        get => _pinStates;
        set
        {
            _pinStates = value ?? NoPinStates;
            InvalidateVisual();
        }
    }

    private static readonly IReadOnlyDictionary<int, PinState> NoPinStates = new Dictionary<int, PinState>();
    private IReadOnlyDictionary<int, PinState> _pinStates = NoPinStates;

    /// <summary>Pixels to a thousandth of an inch as last laid out.</summary>
    public double Scale { get; private set; } = PixelsPerMil;

    protected override Size MeasureOverride(Size availableSize)
    {
        var bounds = Figure.Bounds;
        Scale = bounds.Width > 0 && bounds.Width * PixelsPerMil > availableSize.Width
            ? availableSize.Width / bounds.Width
            : PixelsPerMil;
        return new Size(bounds.Width * Scale, bounds.Height * Scale);
    }

    public override void Render(DrawingContext context)
    {
        var bounds = Figure.Bounds;
        var localizer = (Application.Current as App)?.Localizer
            ?? throw new InvalidOperationException("A figure needs the running App and its Localizer.");
        using (context.PushTransform(Matrix.CreateTranslation(-bounds.X, -bounds.Y) * Matrix.CreateScale(Scale, Scale)))
            Figure.Draw(new DrawingContextPainter(context, localizer, Fonts.Reading), PinStates);
    }
}
