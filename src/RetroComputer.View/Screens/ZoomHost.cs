using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;

namespace RetroComputer.View.Screens;

/// <summary>
/// What a panel shows, scaled like a magnifier by the panel's Zoom: text, icons, margins and drawings alike. It sits in
/// a <see cref="ScrollViewer"/>: content that no longer fits scrolls, and content that scrolls itself keeps the room
/// of the viewport (a scale of 2 gives it half the viewport to lay out in), so that zoom never changes the size of the
/// drawer or of its tab groups. Ctrl and the wheel, or Ctrl with <c>+</c>, <c>-</c> or <c>0</c> while the focus is in it,
/// zoom the panel; its data context is the panel's tab group.
/// </summary>
public sealed class ZoomHost : Decorator
{
    public static readonly StyledProperty<double> ScaleProperty = AvaloniaProperty.Register<ZoomHost, double>(nameof(Scale), 1);

    private ScrollContentPresenter? _presenter;

    public ZoomHost()
    {
        RenderTransformOrigin = RelativePoint.TopLeft;
        AddHandler(PointerWheelChangedEvent, OnWheel, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    /// <summary>The factor everything inside is scaled by.</summary>
    public double Scale
    {
        get => GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    private double Factor => Scale > 0 ? Scale : 1;

    static ZoomHost()
    {
        ScaleProperty.Changed.AddClassHandler<ZoomHost>((host, _) =>
        {
            host.RenderTransform = new ScaleTransform(host.Factor, host.Factor);
            host.InvalidateMeasure();
        });
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _presenter = this.FindAncestorOfType<ScrollContentPresenter>();
        _presenter?.GetObservable(BoundsProperty).Subscribe(new Observer(this));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _presenter = null;
    }

    private sealed class Observer(ZoomHost host) : IObserver<Rect>
    {
        public void OnCompleted() { }

        public void OnError(Exception error) { }

        public void OnNext(Rect value)
        {
            if (host._presenter is not null)
                host.InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // A scroll viewer offers all the room there is; the content lays out in the viewport instead, divided by the scale.
        var room = availableSize;
        if (_presenter is { Bounds: { Width: > 0, Height: > 0 } viewport })
        {
            room = new Size(
                double.IsInfinity(room.Width) ? viewport.Width : Math.Min(room.Width, viewport.Width),
                double.IsInfinity(room.Height) ? viewport.Height : Math.Min(room.Height, viewport.Height));
        }

        if (Child is not { } child)
            return default;

        child.Measure(new Size(room.Width / Factor, room.Height / Factor));
        return new Size(child.DesiredSize.Width * Factor, child.DesiredSize.Height * Factor);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child)
        {
            child.Arrange(new Rect(
                0,
                0,
                Math.Max(finalSize.Width / Factor, child.DesiredSize.Width),
                Math.Max(finalSize.Height / Factor, child.DesiredSize.Height)));
        }

        return finalSize;
    }

    private PanelViewModel? Panel => (DataContext as TabGroupViewModel)?.ActiveTab;

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || Panel is not { } panel || e.Delta.Y == 0)
            return;

        if (e.Delta.Y > 0)
            panel.ZoomIn();
        else
            panel.ZoomOut();
        e.Handled = true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Alt) || Panel is not { } panel)
            return;

        switch (e.Key)
        {
            case Key.OemPlus or Key.Add:
                panel.ZoomIn();
                break;
            case Key.OemMinus or Key.Subtract:
                panel.ZoomOut();
                break;
            case Key.D0 or Key.NumPad0:
                panel.ResetZoom();
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
