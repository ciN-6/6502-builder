using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit;

namespace RetroComputer.View.Look;

/// <summary>Reaching the application's role brushes from code, and redrawing what holds its colours itself.</summary>
public static class Roles
{
    /// <summary>The brushes of the running application.</summary>
    public static PaletteBrushes Brushes => ((App)Application.Current!).Brushes;

    /// <summary>The brush of a role: one shared brush, changed in place, so it may be kept.</summary>
    public static IBrush Of(PaletteRole role) => Brushes[role];

    /// <summary>
    /// Draws <paramref name="control"/> again each time the Palette changes while it is on screen: a control that draws
    /// with brushes itself, in <c>Render</c>, is not told when their colour changes in place.
    /// </summary>
    public static void RedrawOnChange(Control control)
    {
        void Redraw(object? sender, EventArgs e) => control.InvalidateVisual();
        control.AttachedToVisualTree += (_, _) => Brushes.Changed += Redraw;
        control.DetachedFromVisualTree += (_, _) => Brushes.Changed -= Redraw;
    }

    /// <summary>
    /// Draws a code editor again each time the Palette changes while it is on screen: it keeps the colours of the text it
    /// already laid out until it is asked to.
    /// </summary>
    public static void RedrawOnChange(TextEditor editor)
    {
        void Redraw(object? sender, EventArgs e) => editor.TextArea.TextView.Redraw();
        editor.AttachedToVisualTree += (_, _) => Brushes.Changed += Redraw;
        editor.DetachedFromVisualTree += (_, _) => Brushes.Changed -= Redraw;
    }
}
