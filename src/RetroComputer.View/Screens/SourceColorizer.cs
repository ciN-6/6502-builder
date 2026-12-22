using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using RetroComputer.Modding;

namespace RetroComputer.View.Screens;

/// <summary>
/// Colours an assembly source in AvaloniaEdit from the assembler's typed segments, the Editor's and the Tech panel's code
/// blocks alike, and underlines the errors of the last assembly with a red wave.
/// </summary>
public sealed class SourceColorizer : DocumentColorizingTransformer
{
    private static readonly IReadOnlyDictionary<SegmentKind, IBrush> Brushes = new Dictionary<SegmentKind, IBrush>
    {
        [SegmentKind.Mnemonic] = (IBrush)Avalonia.Application.Current!.Resources["MnemonicBrush"]!,
        [SegmentKind.Operand] = (IBrush)Avalonia.Application.Current!.Resources["OperandBrush"]!,
        [SegmentKind.Label] = (IBrush)Avalonia.Application.Current!.Resources["LabelBrush"]!,
        [SegmentKind.Directive] = (IBrush)Avalonia.Application.Current!.Resources["DirectiveBrush"]!,
        [SegmentKind.Number] = (IBrush)Avalonia.Application.Current!.Resources["NumberBrush"]!,
        [SegmentKind.String] = (IBrush)Avalonia.Application.Current!.Resources["StringBrush"]!,
        [SegmentKind.Comment] = (IBrush)Avalonia.Application.Current!.Resources["CommentBrush"]!,
        [SegmentKind.Error] = (IBrush)Avalonia.Application.Current!.Resources["ErrorBrush"]!,
    };

    private static readonly TextDecorationCollection ErrorUnderline =
    [
        new TextDecoration
        {
            Location = TextDecorationLocation.Underline,
            Stroke = (IBrush)Avalonia.Application.Current!.Resources["ErrorBrush"]!,
            StrokeThickness = 1.5,
        },
    ];

    /// <summary>The segments to colour.</summary>
    public IReadOnlyList<SourceSegment> Segments { get; set; } = [];

    /// <summary>The spans to underline as errors: line and column from 1, and length.</summary>
    public IReadOnlyList<(int Line, int Column, int Length)> Errors { get; set; } = [];

    /// <summary>The brush a kind of segment is drawn with.</summary>
    public static IBrush BrushOf(SegmentKind kind) => Brushes[kind];

    protected override void ColorizeLine(DocumentLine line)
    {
        foreach (var segment in Segments)
        {
            if (segment.Line == line.LineNumber && Span(line, segment.Column, segment.Length) is { } span)
            {
                var brush = Brushes[segment.Kind];
                ChangeLinePart(span.Start, span.End, element => element.TextRunProperties.SetForegroundBrush(brush));
            }
        }
        foreach (var (lineNumber, column, length) in Errors)
        {
            if (lineNumber == line.LineNumber && Span(line, column, length) is { } span)
                ChangeLinePart(span.Start, span.End, element => element.TextRunProperties.SetTextDecorations(ErrorUnderline));
        }
    }

    /// <summary>The document offsets a span covers on a line, cut to the line; none when it lies past its end.</summary>
    private static (int Start, int End)? Span(DocumentLine line, int column, int length)
    {
        var start = line.Offset + Math.Max(0, column - 1);
        var end = Math.Min(start + Math.Max(1, length), line.EndOffset);
        return start < end ? (start, end) : null;
    }
}
