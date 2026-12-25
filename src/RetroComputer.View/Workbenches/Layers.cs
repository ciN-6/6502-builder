using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Look;

namespace RetroComputer.View.Workbenches;

/// <summary>
/// A layer of the workbench, drawn by code in the workbench's coordinates (thousandths of an inch). Zoom
/// and pan are a transform on the panel holding the layers: they never redraw a layer.
/// </summary>
public abstract class WorkbenchLayer : Control
{
    protected WorkbenchLayer()
    {
        IsHitTestVisible = false;
        ClipToBounds = false;
    }

    /// <summary>How many times it was drawn, for the tests to check it is drawn only when it should be.</summary>
    public int RenderCount { get; private set; }

    public sealed override void Render(DrawingContext context)
    {
        RenderCount++;
        using (context.PushTransform(Matrix.CreateScale(WorkbenchViewModel.PixelsPerMil, WorkbenchViewModel.PixelsPerMil)))
            Draw(context);
    }

    /// <summary>Draws the layer, in thousandths of an inch.</summary>
    protected abstract void Draw(DrawingContext context);

    protected static Localizer Localizer =>
        (Application.Current as App)?.Localizer ?? throw new InvalidOperationException("The workbench needs the running App and its Localizer.");
}

/// <summary>The table the breadboards lie on, drawn once and kept by the compositor.</summary>
public sealed class StaticBoardLayer : WorkbenchLayer
{
    private const double Extent = 200_000;
    private static readonly ImmutablePen GridPen = new(new ImmutableSolidColorBrush(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)), 6);

    protected override void Draw(DrawingContext context)
    {
        // A faint line every inch.
        for (var at = -Extent; at <= Extent; at += 1000)
        {
            context.DrawLine(GridPen, new Point(at, -Extent), new Point(at, Extent));
            context.DrawLine(GridPen, new Point(-Extent, at), new Point(Extent, at));
        }
    }
}

/// <summary>The build: parts and wires. Drawn again only when the topology's version changes.</summary>
public sealed class BuildLayer : WorkbenchLayer
{
    private long _version = -1;
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;
    private BuildPainter _painter = new(new ViewLog());

    public BuildLayer()
    {
        AttachedToVisualTree += (_, _) => Localizer.LanguageChanged += OnLanguageChanged;
        DetachedFromVisualTree += (_, _) => Localizer.LanguageChanged -= OnLanguageChanged;
    }

    /// <summary>The view's log, where a part's drawing that throws is written.</summary>
    public ViewLog Log
    {
        set => _painter = new BuildPainter(value);
    }

    /// <summary>
    /// The zoom of the workbench. The layer is drawn again only when a Pin label of a part appears or goes away.
    /// </summary>
    public double Zoom
    {
        get;
        set
        {
            var before = field;
            field = value;
            if (_layout.Parts.Any(part => PinLabels.Has(part.Part) && PinLabels.AreLegible(part.Part.Data, before) != PinLabels.AreLegible(part.Part.Data, value)))
                InvalidateVisual();
        }
    } = 1;

    /// <summary>A new snapshot: drawn again if its build is not the one drawn.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        if (snapshot.Topology.Version == _version)
            return;

        _version = snapshot.Topology.Version;
        _layout = WorkbenchLayout.Of(snapshot.Topology);
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext context)
    {
        // A part's drawing that threw may have drawn half: draw again, that part as its package alone.
        if (_painter.Draw(new DrawingContextPainter(context, Localizer, Fonts.Workbench), _layout, Zoom))
            Dispatcher.UIThread.Post(InvalidateVisual);
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => InvalidateVisual();
}

/// <summary>
/// The electrical state: what the parts' visual channels and readings show, such as an LED's glow or an LCD's screen. Drawn
/// again at each snapshot, and at each frame while a part with a reading is shown (its drawing fades and blinks with time).
/// </summary>
public sealed class ElectricalStateLayer : WorkbenchLayer
{
    private long _version = -1;
    private double _seconds;
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;
    private VisualsPainter _painter = new(new ViewLog());
    private readonly ShortCircuitFlashes _flashes = new();

    /// <summary>The view's log, where a part's drawing that throws is written.</summary>
    public ViewLog Log
    {
        set => _painter = new VisualsPainter(value);
    }

    /// <summary>
    /// The zoom of the workbench: a part's drawing leaves out what is too small to see, so the layer is drawn again when it
    /// changes while a part with a reading is shown.
    /// </summary>
    public double Zoom
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            if (_painter.IsAnimated)
                InvalidateVisual();
        }
    } = 1;

    /// <summary>Whether the layer is drawn again at each frame: a part with a reading is shown, or a part's smoke is under way.</summary>
    public bool IsAnimated => _painter.IsAnimated || _flashes.IsAnimated;

    /// <summary>How long a red flash lasts, in seconds of the view's clock; the game's value unless a test asks for another.</summary>
    public double FlashSeconds
    {
        get => _flashes.Duration;
        set => _flashes.Duration = value;
    }

    /// <summary>Whether a red flash of a short circuit is under way.</summary>
    public bool IsFlashing => _flashes.IsAnimated;

    /// <summary>The time of the view's clock, in seconds: what the real time of the frames adds up to.</summary>
    public double Seconds => _seconds;

    public void OnSnapshot(Snapshot snapshot)
    {
        if (snapshot.Topology.Version != _version)
        {
            _version = snapshot.Topology.Version;
            _layout = WorkbenchLayout.Of(snapshot.Topology);
        }
        _painter.Take(snapshot, _layout);
        _flashes.Take(snapshot, _layout, _seconds);
        InvalidateVisual();
    }

    /// <summary>A part burnt out just now: its smoke starts with the next frame.</summary>
    public void OnBurntOut(int placedId)
    {
        _painter.OnBurntOut(placedId);
        InvalidateVisual();
    }

    /// <summary>Moves the view's clock on by the real time since the previous frame, whatever the frame rate; draws again if a drawing changes with time.</summary>
    public void Advance(TimeSpan elapsed)
    {
        _seconds += elapsed.TotalSeconds;
        if (_painter.IsAnimated || _flashes.IsAnimated)
            InvalidateVisual();
    }

    protected override void Draw(DrawingContext context)
    {
        var painter = new DrawingContextPainter(context, Localizer, Fonts.Workbench);
        _painter.Draw(painter, _seconds, Zoom * WorkbenchViewModel.PixelsPerMil);
        _flashes.Draw(painter, _seconds);
    }
}

/// <summary>The placement preview, if any. Drawn again only when what it shows changes.</summary>
public sealed class PreviewLayer : WorkbenchLayer
{
    private PreviewPainter _painter = new(new ViewLog());

    /// <summary>The view's log, where a part's drawing that throws is written.</summary>
    public ViewLog Log
    {
        set => _painter = new PreviewPainter(value);
    }

    /// <summary>The preview shown, or <see langword="null"/> for none.</summary>
    public PlacementPreview? Preview
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            InvalidateVisual();
        }
    }

    /// <summary>
    /// The zoom of the workbench. The layer is drawn again only when a Pin label of what it shows appears or goes away.
    /// </summary>
    public double Zoom
    {
        get;
        set
        {
            var before = field;
            field = value;
            if (Preview is { } preview && Flips(preview, before, value))
                InvalidateVisual();
        }
    } = 1;

    private static bool Flips(PlacementPreview preview, double before, double after) =>
        (PinLabels.Has(preview.Data) && PinLabels.AreLegible(preview.Data, before) != PinLabels.AreLegible(preview.Data, after))
        || preview.CarriedParts.Any(carried => Flips(carried, before, after));

    protected override void Draw(DrawingContext context)
    {
        // A part's drawing that threw may have drawn half: draw again, the part as its package alone.
        if (Preview is { } preview && _painter.Draw(new DrawingContextPainter(context, Localizer, Fonts.Workbench), preview, Zoom))
            Dispatcher.UIThread.Post(InvalidateVisual);
    }
}

/// <summary>
/// What moves every frame: the hole under the pointer, the wire being drawn, the selection, what a
/// reference hovered in an explanation points at; later smoke and live faces. Drawn again at each frame.
/// </summary>
public sealed class EffectsLayer : WorkbenchLayer
{
    private static readonly PaintColor Highlight = new(0x1E, 0x78, 0xE0);
    private static readonly PaintColor Referenced = new(0xF0, 0xB0, 0x30);

    /// <summary>The parts and pins a reference hovered in an explanation points at.</summary>
    public WorkbenchHighlights Highlights { get; set; } = WorkbenchHighlights.None;

    /// <summary>The Net under the pointer while Alt is held: its wires, holes and pin names. Independent of <see cref="Highlights"/>.</summary>
    public WorkbenchNetTrace NetTrace { get; set; } = WorkbenchNetTrace.None;

    /// <summary>The zoom of the workbench, for the labels to keep one size on the screen.</summary>
    public double Zoom { get; set; } = 1;

    /// <summary>The Pin under the pointer, with its name, if any.</summary>
    public PinTag? HoveredPin { get; set; }

    /// <summary>The hole or pin under the pointer, if any.</summary>
    public PaintPoint? Hovered { get; set; }

    /// <summary>The wire being drawn, from the hole it started at to the pointer.</summary>
    public (PaintPoint From, PaintPoint To)? WireInProgress { get; set; }

    /// <summary>The probe's end dragged, drawn with its lead where it is now.</summary>
    public ProbeInHand? ProbeInHand { get; set; }

    /// <summary>The Bends of the wire selected, shown only on it.</summary>
    public IReadOnlyList<BendHandle> Bends { get; set; } = [];

    /// <summary>The rectangle around the part selected, or the path of the wire selected.</summary>
    public IReadOnlyList<PaintPoint>? Selection { get; set; }

    /// <summary>A new frame, <paramref name="elapsed"/> after the previous one.</summary>
    public void Advance(TimeSpan elapsed) => InvalidateVisual();

    protected override void Draw(DrawingContext context)
    {
        var painter = new DrawingContextPainter(context, Localizer, Fonts.Workbench);
        if (Selection is { Count: > 1 } selection)
        {
            var builder = new PaintPathBuilder(selection[0]);
            for (var i = 1; i < selection.Count; i++)
                builder.LineTo(selection[i]);
            painter.Path(builder.Build(), null, new PaintStroke(Highlight, 14, RoundCaps: true));
        }

        foreach (var bend in Bends)
        {
            // A Corner is a square handle, a soft Bend a round one.
            var white = new PaintColor(0xFF, 0xFF, 0xFF);
            var outline = new PaintStroke(Highlight, 10);
            if (bend.Corner)
                painter.Rectangle(new PaintRectangle(bend.At.X - 26, bend.At.Y - 26, 52, 52), white, outline);
            else
                painter.Ellipse(bend.At, 26, 26, white, outline);
        }

        if (WireInProgress is { } wire)
        {
            // Along the same curve as a wire of the build.
            painter.Path(WireCurve.Through([wire.From, wire.To]).ToPath(), null, new PaintStroke(Highlight.WithAlpha(0xC0), 24, RoundCaps: true));
            painter.Ellipse(wire.From, 30, 30, null, new PaintStroke(Highlight, 8));
        }

        if (ProbeInHand is { } probe)
        {
            ProbeLeadPainter.Lead(painter, probe.From, probe.At, probe.Probe, probe.IsTip);
            painter.Ellipse(probe.At, 44, 44, null, new PaintStroke(probe.IsBlocked ? new PaintColor(0xE0, 0x30, 0x30) : Highlight, 10));
        }

        if (Hovered is { } hovered)
            painter.Ellipse(hovered, 30, 30, null, new PaintStroke(Highlight, 8));

        DrawNetTrace(painter);

        foreach (var part in Highlights.Parts)
            painter.Rectangle(part.Inflate(30), Referenced.WithAlpha(0x30), new PaintStroke(Referenced, 14), cornerRadius: 20);
        foreach (var pin in Highlights.Pins)
        {
            painter.Ellipse(pin, 70, 70, Referenced.WithAlpha(0x50), new PaintStroke(Referenced, 14));
            painter.Ellipse(pin, 24, 24, Referenced);
        }

        foreach (var label in Highlights.Labels)
            PinLabels.DrawTag(painter, label, Zoom);
        if (HoveredPin is { } hoveredPin)
            PinLabels.DrawTag(painter, hoveredPin, Zoom);
    }

    private void DrawNetTrace(DrawingContextPainter painter)
    {
        foreach (var wire in NetTrace.Wires)
        {
            if (wire.Count < 2)
                continue;
            var builder = new PaintPathBuilder(wire[0]);
            for (var i = 1; i < wire.Count; i++)
                builder.LineTo(wire[i]);
            painter.Path(builder.Build(), null, new PaintStroke(Highlight.WithAlpha(0xB0), 30, RoundCaps: true));
        }

        foreach (var hole in NetTrace.Holes)
            painter.Ellipse(hole, 32, 32, Highlight.WithAlpha(0x60), new PaintStroke(Highlight, 8));

        foreach (var pin in NetTrace.Pins)
        {
            // The pin's ring, then its name on a plate, at a size that reads on a part drawn small.
            painter.Ellipse(pin.At, 44, 44, null, new PaintStroke(Highlight, 12));
            if (pin.Name.Length == 0)
                continue;
            var width = 40 + 46 * pin.Name.Length;
            var plate = new PaintRectangle(pin.At.X - width / 2.0, pin.At.Y - 190, width, 110);
            painter.Rectangle(plate, new PaintColor(0x10, 0x20, 0x40), new PaintStroke(Highlight, 8), cornerRadius: 20);
            painter.Text(PaintText.Raw(pin.Name), new PaintPoint(pin.At.X, pin.At.Y - 190 + 80), 80, new PaintColor(0xFF, 0xFF, 0xFF), RetroComputer.Modding.TextAlignment.Centre);
        }
    }
}
