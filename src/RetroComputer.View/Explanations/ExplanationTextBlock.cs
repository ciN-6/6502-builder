using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using RetroComputer.Presentation.Explanations;

namespace RetroComputer.View.Explanations;

/// <summary>
/// A block of an explanation's text: selectable, wrapping, its inlines turned into runs. Avalonia has no
/// hyperlink inline, so a reference is a run drawn as a link whose place in the text is kept; the pointer
/// over the text is found with <see cref="TextLayout.HitTestPoint"/>, and the reference under it, if any,
/// is handed to <see cref="Hovered"/>.
/// </summary>
public sealed class ExplanationTextBlock : SelectableTextBlock
{
    private static readonly FontFamily Monospace = (FontFamily)Avalonia.Application.Current!.Resources["MonospaceFont"]!;
    private static readonly IBrush CodeBackground = (IBrush)Avalonia.Application.Current!.Resources["WellBrush"]!;
    private static readonly IBrush ReferenceBrush = (IBrush)Avalonia.Application.Current!.Resources["LinkBrush"]!;

    private readonly List<(int Start, int End, ReferenceTarget Target)> _references = [];
    private readonly StringBuilder _text = new();
    private readonly Action<ReferenceTarget>? _datasheet;
    private ReferenceTarget? _hovered;

    /// <param name="inlines">What it says.</param>
    /// <param name="hovered">Told of the reference under the pointer each time it changes, or of none.</param>
    /// <param name="datasheet">Told of the part whose Datasheet the context menu of a reference asked for; with none, a reference has no menu.</param>
    public ExplanationTextBlock(IReadOnlyList<ExplanationInline> inlines, Action<ReferenceTarget?> hovered, Action<ReferenceTarget>? datasheet = null)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        Hovered = hovered;
        _datasheet = datasheet;
        AddHandler(ContextRequestedEvent, OnContextRequested, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        TextWrapping = TextWrapping.Wrap;
        Inlines = [];
        foreach (var inline in inlines)
            Inlines.Add(Build(inline));
        PlainText = _text.ToString();
    }

    /// <summary>Told of the reference under the pointer each time it changes, or of none.</summary>
    public Action<ReferenceTarget?> Hovered { get; }

    /// <summary>The text as shown, with no markup: references and emphasis flattened.</summary>
    public string PlainText { get; }

    /// <summary>Where each reference is in <see cref="PlainText"/>, from its first character to just past its last.</summary>
    public IReadOnlyList<(int Start, int End, ReferenceTarget Target)> References => _references;

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    /// <summary>The reference at a point of the control, if any.</summary>
    public ReferenceTarget? ReferenceAt(Point point)
    {
        if (_references.Count == 0)
            return null;

        var hit = TextLayout.HitTestPoint(point - new Point(Padding.Left, Padding.Top));
        if (!hit.IsInside)
            return null;

        foreach (var (start, end, target) in _references)
        {
            if (hit.TextPosition >= start && hit.TextPosition < end)
                return target;
        }

        return null;
    }

    /// <summary>
    /// A context menu over a reference offers "Datasheet", which asks for the part it points at; elsewhere in the text the menu
    /// is the text's own.
    /// </summary>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (_datasheet is { } datasheet && e.TryGetPosition(this, out var at) && ReferenceAt(at) is { } target)
        {
            var item = new MenuItem { Header = Localizer?["core.ui.part.datasheet"] ?? "Datasheet", Classes = { "datasheet" } };
            item.Click += (_, _) => datasheet(target);
            ContextMenu = new ContextMenu { Items = { item } };
        }
        else
        {
            ContextMenu = null;
        }
    }

    private static Presentation.Localization.Localizer? Localizer => (Application.Current as App)?.Localizer;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Hover(ReferenceAt(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(null);
    }

    private void Hover(ReferenceTarget? target)
    {
        if (target == _hovered)
            return;
        _hovered = target;
        Cursor = target is null ? null : new Cursor(StandardCursorType.Hand);
        Hovered(target);
    }

    private Inline Build(ExplanationInline inline)
    {
        switch (inline)
        {
            case PlainText plain:
                return Append(plain.Text);
            case InlineCode code:
                var run = Append(code.Code);
                run.FontFamily = Monospace;
                run.Background = CodeBackground;
                return run;
            case Presentation.Explanations.LineBreak:
                return Append("\n");
            case Emphasis emphasis:
                Span span = emphasis.Strong ? new Bold() : new Italic();
                foreach (var child in emphasis.Inlines)
                    span.Inlines.Add(Build(child));
                return span;
            case Reference reference:
                var start = _text.Length;
                var link = new Span { Foreground = ReferenceBrush, TextDecorations = Avalonia.Media.TextDecorations.Underline };
                foreach (var child in reference.Inlines)
                    link.Inlines.Add(Build(child));
                _references.Add((start, _text.Length, reference.Target));
                return link;
            default:
                throw new ArgumentException($"An explanation has no inline {inline.GetType().Name}.", nameof(inline));
        }
    }

    private Run Append(string text)
    {
        _text.Append(text);
        return new Run(text);
    }
}
