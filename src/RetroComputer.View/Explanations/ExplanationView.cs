using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using Table = RetroComputer.Presentation.Explanations.Table;

namespace RetroComputer.View.Explanations;

/// <summary>
/// An explanation document turned into controls by the view's own renderer, not a Markdown control, which
/// would read the raw text again past the references, values and figures (Docs/architecture.md, "The
/// view"): an <see cref="ExplanationTextBlock"/> per block of text, a read-only AvaloniaEdit with a "copy"
/// button per code block, an <c>asm</c> block coloured as the Editor colours its source, a <see cref="Grid"/> per list and per table, a <see cref="FigureControl"/> per
/// figure. Built again whenever <see cref="Document"/> changes, as it does on a change of language.
/// </summary>
public sealed class ExplanationView : UserControl
{
    public static readonly StyledProperty<ExplanationDocument?> DocumentProperty =
        AvaloniaProperty.Register<ExplanationView, ExplanationDocument?>(nameof(Document));

    private static readonly FontFamily Monospace = new("Cascadia Mono, Consolas, DejaVu Sans Mono, Menlo, monospace");
    private static readonly IBrush CodeBackground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1B));
    private static readonly IBrush RuleBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x3B, 0x40));

    private readonly StackPanel _blocks = new() { Spacing = 10 };

    public ExplanationView() => Content = _blocks;

    /// <summary>The document shown; none shows nothing.</summary>
    public ExplanationDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>The controls of the document's blocks, in order.</summary>
    public Controls Blocks => _blocks.Children;

    /// <summary>The reference under the pointer, told each time it changes, or none.</summary>
    public event EventHandler<ReferenceTarget?>? ReferenceHovered;

    /// <summary>The context menu of a reference asked for the Datasheet of its part, with the reference.</summary>
    public event EventHandler<ReferenceTarget>? DatasheetRequested;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DocumentProperty)
            Build();
    }

    private void Build()
    {
        _blocks.Children.Clear();
        foreach (var block in Document?.Blocks ?? [])
            _blocks.Children.Add(Block(block));
    }

    private Control Block(ExplanationBlock block) => block switch
    {
        Heading heading => Text(heading.Inlines, heading.Level == 1 ? "heading1" : "heading2"),
        Paragraph paragraph => Text(paragraph.Inlines, "paragraph"),
        CodeListing code => Code(code),
        ExplanationList list => List(list),
        Table table => Table(table),
        Figure figure => new FigureControl(figure.Drawing) { Classes = { "figure" } },
        RawText raw => new SelectableTextBlock { Text = raw.Text, TextWrapping = TextWrapping.Wrap, FontFamily = Monospace, Classes = { "raw" } },
        _ => throw new ArgumentException($"An explanation has no block {block.GetType().Name}.", nameof(block)),
    };

    private ExplanationTextBlock Text(IReadOnlyList<ExplanationInline> inlines, string kind)
    {
        var text = new ExplanationTextBlock(inlines, OnHovered, target => DatasheetRequested?.Invoke(this, target)) { Classes = { kind } };
        switch (kind)
        {
            case "heading1":
                text.FontSize = 20;
                text.FontWeight = FontWeight.SemiBold;
                break;
            case "heading2":
                text.FontSize = 16;
                text.FontWeight = FontWeight.SemiBold;
                text.Margin = new Thickness(0, 6, 0, 0);
                break;
        }

        return text;
    }

    /// <summary>A code block: the code, read-only and selectable, and a button that copies it.</summary>
    private Border Code(CodeListing code)
    {
        var editor = new TextEditor
        {
            Text = code.Code,
            IsReadOnly = true,
            FontFamily = Monospace,
            FontSize = 13,
            ShowLineNumbers = false,
            WordWrap = false,
            Background = Brushes.Transparent,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
        if (code.Segments.Count > 0)
            editor.TextArea.TextView.LineTransformers.Add(new Screens.SourceColorizer { Segments = code.Segments });
        var copy = new Button
        {
            Content = Localizer["core.ui.tech.copy"],
            FontSize = 11,
            Padding = new Thickness(8, 2),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Classes = { "copy" },
        };
        copy.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
                await clipboard.SetTextAsync(code.Code);
        };

        var panel = new Grid();
        panel.Children.Add(editor);
        panel.Children.Add(copy);
        return new Border
        {
            Background = CodeBackground,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 8),
            Child = panel,
            Classes = { "code" },
        };
    }

    /// <summary>A list: a column of markers, a bullet or a number, beside a column of items, each its own blocks.</summary>
    private Grid List(ExplanationList list)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Classes = { "list" } };
        for (var index = 0; index < list.Items.Count; index++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var marker = new TextBlock
            {
                Text = list.Numbered ? $"{list.Start + index}." : "•",
                Margin = new Thickness(4, 0, 8, 4),
                Classes = { "marker" },
            };
            var item = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 4) };
            foreach (var block in list.Items[index].Blocks)
                item.Children.Add(Block(block));

            Grid.SetRow(marker, index);
            Grid.SetRow(item, index);
            Grid.SetColumn(item, 1);
            grid.Children.Add(marker);
            grid.Children.Add(item);
        }

        return grid;
    }

    /// <summary>A table: a cell of text per cell, the header row bold, a rule under each row.</summary>
    private Grid Table(Table table)
    {
        var columns = table.Alignments.Count;
        foreach (var row in table.Rows)
            columns = Math.Max(columns, row.Cells.Count);

        var grid = new Grid { Classes = { "table" } };
        for (var column = 0; column < columns; column++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(column == columns - 1 ? GridLength.Star : GridLength.Auto));

        for (var index = 0; index < table.Rows.Count; index++)
        {
            var row = table.Rows[index];
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var column = 0; column < row.Cells.Count; column++)
            {
                var text = Text(row.Cells[column], row.IsHeader ? "header-cell" : "cell");
                text.TextAlignment = column < table.Alignments.Count ? Alignment(table.Alignments[column]) : TextAlignment.Left;
                if (row.IsHeader)
                    text.FontWeight = FontWeight.SemiBold;

                var cell = new Border
                {
                    Padding = new Thickness(6, 4, 10, 4),
                    BorderBrush = RuleBrush,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = text,
                };
                Grid.SetRow(cell, index);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }
        }

        return grid;
    }

    private static TextAlignment Alignment(ColumnAlignment alignment) => alignment switch
    {
        ColumnAlignment.Centre => TextAlignment.Center,
        ColumnAlignment.Right => TextAlignment.Right,
        _ => TextAlignment.Left,
    };

    private void OnHovered(ReferenceTarget? target) => ReferenceHovered?.Invoke(this, target);

    private static Localizer Localizer =>
        (Application.Current as App)?.Localizer ?? throw new InvalidOperationException("An explanation needs the running App and its Localizer.");
}
