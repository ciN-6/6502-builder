using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>
/// The Editor's rows in hex, drawn by code: a header, then each row on screen with its chip address, its CPU address and its
/// bytes, the byte under the cursor marked. Only the rows the view model makes, those on screen, are drawn; its height says
/// how many fit. Keys type and move the cursor, a click puts it on a byte, the wheel scrolls.
/// </summary>
public sealed class HexView : Control
{
    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<HexView, EditorViewModel?>(nameof(Editor));

    public static readonly StyledProperty<string> ChipHeaderProperty =
        AvaloniaProperty.Register<HexView, string>(nameof(ChipHeader), "Chip");

    public static readonly StyledProperty<string> CpuHeaderProperty =
        AvaloniaProperty.Register<HexView, string>(nameof(CpuHeader), "CPU");

    private const double FontSize = 14, Padding = 4;

    /// <summary>Where each part of a row starts, in characters: chip address, CPU address, first byte.</summary>
    private const int CpuColumn = 6, BytesColumn = 13;

    private static readonly IBrush Text = (IBrush)Application.Current!.Resources["TextBrush"]!;
    private static readonly IBrush Address = (IBrush)Application.Current!.Resources["AddressBrush"]!;
    private static readonly IBrush CpuAddress = (IBrush)Application.Current!.Resources["CpuAddressBrush"]!;
    private static readonly IBrush CursorFill = (IBrush)Application.Current!.Resources["LineBrush"]!;
    private static readonly IBrush CursorBlurred = (IBrush)Application.Current!.Resources["EdgeBrush"]!;
    private static readonly IBrush Pending = (IBrush)Application.Current!.Resources["WarningBrush"]!;

    private readonly Typeface _typeface;
    private double _charWidth, _rowHeight;
    private EditorViewModel? _editor;

    static HexView()
    {
        FocusableProperty.OverrideDefaultValue<HexView>(true);
        AffectsRender<HexView>(EditorProperty, ChipHeaderProperty, CpuHeaderProperty);
    }

    public HexView()
    {
        var family = Application.Current?.TryFindResource("MonospaceFont", out var font) == true && font is FontFamily mono
            ? mono
            : FontFamily.Default;
        _typeface = new Typeface(family);
        var sample = Formatted("0", Text);
        _charWidth = sample.WidthIncludingTrailingWhitespace;
        _rowHeight = Math.Ceiling(sample.Height + 2);
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Ibeam);
    }

    /// <summary>The Editor it shows.</summary>
    public EditorViewModel? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>The header of the chip addresses' column, translated.</summary>
    public string ChipHeader
    {
        get => GetValue(ChipHeaderProperty);
        set => SetValue(ChipHeaderProperty, value);
    }

    /// <summary>The header of the CPU addresses' column, translated.</summary>
    public string CpuHeader
    {
        get => GetValue(CpuHeaderProperty);
        set => SetValue(CpuHeaderProperty, value);
    }

    /// <summary>The height of a row, in device-independent pixels.</summary>
    public double RowHeight => _rowHeight;

    /// <summary>Where the centre of the byte at <paramref name="offset"/> is drawn, if it is on screen.</summary>
    public Point? CentreOf(int offset)
    {
        if (_editor is null) return null;
        var row = offset / EditorViewModel.BytesPerRow - _editor.TopRow;
        if (row < 0 || row >= _editor.VisibleRows.Count) return null;
        var column = BytesColumn + offset % EditorViewModel.BytesPerRow * 3;
        return new Point(Padding + (column + 1) * _charWidth, Padding + (row + 1.5) * _rowHeight);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty)
        {
            if (_editor is not null)
                _editor.PropertyChanged -= OnEditorChanged;
            _editor = Editor;
            if (_editor is not null)
            {
                _editor.PropertyChanged += OnEditorChanged;
                FitRows(Bounds.Height);
            }
        }
        else if (change.Property == IsFocusedProperty)
        {
            InvalidateVisual();
        }
        else if (change.Property == BoundsProperty)
        {
            FitRows(Bounds.Height);
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new((BytesColumn + EditorViewModel.BytesPerRow * 3) * _charWidth + 2 * Padding, double.IsInfinity(availableSize.Height) ? 400 : availableSize.Height);

    private void FitRows(double height)
    {
        if (_editor is null || height <= 0) return;
        // A row for the header, the rest for the image.
        _editor.VisibleRowCount = Math.Max(1, (int)((height - 2 * Padding) / _rowHeight) - 1);
    }

    private void OnEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.VisibleRows))
            InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_editor is null) return;

        // PROTOTYPE (#323): the table's dressing, by variant.
        var form = Prototype.Look.Form;
        IBrush Role(string name) => (IBrush)Application.Current!.Resources[name]!;
        var width = Bounds.Width;
        var rows = _editor.VisibleRows.Count;
        if (form == 0)
            context.FillRectangle(Role("EdgeBrush"), new Rect(0, Padding + _rowHeight - 2, width, 2));
        else if (form == 1)
        {
            var bottom = Padding + (rows + 1) * _rowHeight;
            for (var line = 1; line <= rows; line++)
                context.FillRectangle(Role("EdgeBrush"), new Rect(0, Padding + line * _rowHeight - 1, width, 1));
            foreach (var column in new[] { CpuColumn, BytesColumn })
                context.FillRectangle(Role("EdgeBrush"), new Rect(Math.Floor(Padding + (column - 0.5) * _charWidth), 0, 1, bottom));
            context.FillRectangle(Role("EdgeBrush"), new Rect(0, bottom - 1, width, 1));
        }
        else
        {
            context.FillRectangle(Role("EdgeBrush"), new Rect(0, Padding, width, _rowHeight));
            for (var line = 1; line < rows; line += 2)
                context.FillRectangle(Role("PanelBrush"), new Rect(0, Padding + (line + 1) * _rowHeight, width, _rowHeight));
        }
        var head = form == 2 ? Text : Role("MutedBrush");

        var y = Padding;
        context.DrawText(Formatted(ChipHeader, head), new Point(Padding, y));
        context.DrawText(Formatted(CpuHeader, head), new Point(Padding + CpuColumn * _charWidth, y));
        var header = string.Join(' ', Enumerable.Range(0, EditorViewModel.BytesPerRow).Select(column => $"+{column}"));
        context.DrawText(Formatted(header, head), new Point(Padding + BytesColumn * _charWidth, y));
        y += _rowHeight;

        foreach (var row in _editor.VisibleRows)
        {
            if (row.CursorColumn >= 0)
            {
                var x = Padding + (BytesColumn + row.CursorColumn * 3) * _charWidth;
                var cell = new Rect(x - 2, y, 2 * _charWidth + 4, _rowHeight);
                context.FillRectangle(IsFocused ? CursorFill : CursorBlurred, cell, 2);
            }
            context.DrawText(Formatted(row.ChipAddress, Address), new Point(Padding, y));
            context.DrawText(Formatted(row.CpuAddress, CpuAddress), new Point(Padding + CpuColumn * _charWidth, y));
            for (var column = 0; column < row.Cells.Count; column++)
            {
                var cell = row.Cells[column];
                var brush = cell.EndsWith('_') ? Pending : Text;
                context.DrawText(Formatted(cell, brush), new Point(Padding + (BytesColumn + column * 3) * _charWidth, y));
            }
            y += _rowHeight;
        }
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (_editor is null || string.IsNullOrEmpty(e.Text)) return;
        foreach (var character in e.Text)
            _editor.Type(character);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_editor is null) return;
        var command = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
        var page = _editor.VisibleRowCount * EditorViewModel.BytesPerRow;
        var row = _editor.Cursor - _editor.Cursor % EditorViewModel.BytesPerRow;
        switch (e.Key)
        {
            case Key.Z when command && e.KeyModifiers.HasFlag(KeyModifiers.Shift):
            case Key.Y when command:
                _editor.RedoCommand.Execute(null);
                break;
            case Key.Z when command:
                _editor.UndoCommand.Execute(null);
                break;
            case Key.Left or Key.Back: _editor.MoveCursor(-1); break;
            case Key.Right: _editor.MoveCursor(1); break;
            case Key.Up: _editor.MoveCursor(-EditorViewModel.BytesPerRow); break;
            case Key.Down: _editor.MoveCursor(EditorViewModel.BytesPerRow); break;
            case Key.PageUp: _editor.MoveCursor(-page); break;
            case Key.PageDown: _editor.MoveCursor(page); break;
            case Key.Home: _editor.MoveCursorTo(command ? 0 : row); break;
            case Key.End: _editor.MoveCursorTo(command ? int.MaxValue : row + EditorViewModel.BytesPerRow - 1); break;
            default: return;
        }
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (_editor is null) return;
        var at = e.GetPosition(this);
        var row = (int)((at.Y - Padding) / _rowHeight) - 1;
        var column = (int)Math.Floor(((at.X - Padding) / _charWidth - BytesColumn + 0.5) / 3);
        if (row < 0 || row >= _editor.VisibleRows.Count || column < 0 || column >= EditorViewModel.BytesPerRow) return;
        _editor.MoveCursorTo((_editor.TopRow + row) * EditorViewModel.BytesPerRow + column);
        e.Handled = true;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        _editor?.ScrollBy((int)Math.Round(-e.Delta.Y * 3));
        e.Handled = true;
    }

    private FormattedText Formatted(string text, IBrush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _typeface, FontSize, brush);
}
