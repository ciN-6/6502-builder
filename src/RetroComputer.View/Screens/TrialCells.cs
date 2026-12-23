using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RetroComputer.View.Look;

namespace RetroComputer.View.Screens;

/// <summary>
/// A trial, drawn as a row of cells, one per work unit, full up to its progress; as one continuous bar when the trial is
/// too long for its cells to fit in the width there is. Its colours come from the application's styles.
/// </summary>
public sealed class TrialCells : Control
{
    public static readonly StyledProperty<int> LengthProperty = AvaloniaProperty.Register<TrialCells, int>(nameof(Length));

    public static readonly StyledProperty<int> ProgressProperty = AvaloniaProperty.Register<TrialCells, int>(nameof(Progress));

    public static readonly StyledProperty<IBrush?> FullProperty = AvaloniaProperty.Register<TrialCells, IBrush?>(nameof(Full));

    public static readonly StyledProperty<IBrush?> EmptyProperty = AvaloniaProperty.Register<TrialCells, IBrush?>(nameof(Empty));

    private const double RowHeight = 12, Gap = 2, NarrowestCell = 4, WidestCell = 16;

    public TrialCells() => Roles.RedrawOnChange(this);

    static TrialCells()
    {
        AffectsRender<TrialCells>(LengthProperty, ProgressProperty, FullProperty, EmptyProperty);
    }

    /// <summary>How many work units make a complete trial.</summary>
    public int Length
    {
        get => GetValue(LengthProperty);
        set => SetValue(LengthProperty, value);
    }

    /// <summary>The trial's work units so far.</summary>
    public int Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    /// <summary>The colour of a full cell.</summary>
    public IBrush? Full
    {
        get => GetValue(FullProperty);
        set => SetValue(FullProperty, value);
    }

    /// <summary>The colour of an empty cell.</summary>
    public IBrush? Empty
    {
        get => GetValue(EmptyProperty);
        set => SetValue(EmptyProperty, value);
    }

    /// <summary>Whether the cells do not fit, so that one bar stands for them.</summary>
    public bool IsContinuous => CellWidth < NarrowestCell;

    private double CellWidth => Length > 0 ? Math.Min(WidestCell, (Bounds.Width + Gap) / Length - Gap) : WidestCell;

    /// <summary>Where a cell is, the first at the left; only while the cells fit.</summary>
    public Rect Cell(int index) => new(index * (CellWidth + Gap), 0, CellWidth, Bounds.Height);

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Length <= 0)
            return;

        if (IsContinuous)
        {
            var bar = new Rect(Bounds.Size);
            context.FillRectangle(Empty ?? Brushes.Transparent, bar, 2);
            var done = Math.Clamp((double)Progress / Length, 0, 1);
            if (done > 0)
                context.FillRectangle(Full ?? Brushes.Transparent, bar.WithWidth(bar.Width * done), 2);
            return;
        }

        for (var index = 0; index < Length; index++)
            context.FillRectangle((index < Progress ? Full : Empty) ?? Brushes.Transparent, Cell(index), 2);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var all = Math.Max(0, Length * (WidestCell + Gap) - Gap);
        return new Size(Math.Min(all, availableSize.Width), RowHeight);
    }
}
