using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using IFigure = RetroComputer.Modding.IFigure;
using PinState = RetroComputer.Modding.PinState;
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

    /// <summary>Whether the level-2 headings fold the blocks under them into Sections; off, the document is shown flat.</summary>
    public static readonly StyledProperty<bool> AreSectionsFoldableProperty =
        AvaloniaProperty.Register<ExplanationView, bool>(nameof(AreSectionsFoldable));

    /// <summary>The ranks, among the level-2 headings, of the Sections shown open when they are foldable.</summary>
    public static readonly StyledProperty<IReadOnlyCollection<int>> OpenSectionsProperty =
        AvaloniaProperty.Register<ExplanationView, IReadOnlyCollection<int>>(nameof(OpenSections), []);

    /// <summary>How the pins each figure tracks stand, by figure; a figure with no entry draws every pin as pending.</summary>
    public static readonly StyledProperty<IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>>?> PinStatesProperty =
        AvaloniaProperty.Register<ExplanationView, IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>>?>(nameof(PinStates));

    private static readonly FontFamily Monospace = (FontFamily)Avalonia.Application.Current!.Resources["MonospaceFont"]!;
    private static readonly IBrush CodeBackground = (IBrush)Avalonia.Application.Current!.Resources["WellBrush"]!;
    private static readonly IBrush RuleBrush = (IBrush)Avalonia.Application.Current!.Resources["EdgeBrush"]!;

    private readonly StackPanel _blocks = new() { Spacing = 10 };
    private readonly List<SectionParts> _sections = [];
    private readonly List<FigureControl> _figures = [];

    /// <summary>The body and the mark of a Section's header, kept to show it open or closed without building again.</summary>
    private sealed record SectionParts(StackPanel Body, Prototype.Icon Mark)
    {
        public void Set(bool open)
        {
            Body.IsVisible = open;
            Mark.On = open;
        }
    }

    public ExplanationView() => Content = _blocks;

    /// <summary>The document shown; none shows nothing.</summary>
    public ExplanationDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>Whether the level-2 headings fold the blocks under them into Sections; off by default.</summary>
    public bool AreSectionsFoldable
    {
        get => GetValue(AreSectionsFoldableProperty);
        set => SetValue(AreSectionsFoldableProperty, value);
    }

    /// <summary>The ranks of the open Sections, when they are foldable.</summary>
    public IReadOnlyCollection<int> OpenSections
    {
        get => GetValue(OpenSectionsProperty);
        set => SetValue(OpenSectionsProperty, value);
    }

    /// <summary>The player toggled a Section with its header: its rank and whether it is now open.</summary>
    public event EventHandler<SectionToggledEventArgs>? SectionToggled;

    /// <summary>
    /// The state of the pins of each figure, by figure: the figures are drawn again when it changes, and only then. Left
    /// <see langword="null"/> (a Datasheet, hints), the figures draw as they always did.
    /// </summary>
    public IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>>? PinStates
    {
        get => GetValue(PinStatesProperty);
        set => SetValue(PinStatesProperty, value);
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
        if (change.Property == DocumentProperty || change.Property == AreSectionsFoldableProperty)
            Build();
        else if (change.Property == OpenSectionsProperty)
            ApplyOpenSections();
        else if (change.Property == PinStatesProperty)
        {
            foreach (var figure in _figures)
                figure.PinStates = StatesOf(figure.Figure);
        }
    }

    /// <summary>Shows the open Sections open and the others closed, in place: the controls built stay, with their scroll, selection and editors.</summary>
    private void ApplyOpenSections()
    {
        for (var rank = 0; rank < _sections.Count; rank++)
            _sections[rank].Set(OpenSections.Contains(rank));
    }

    private void Build()
    {
        _blocks.Children.Clear();
        _sections.Clear();
        _figures.Clear();
        var rank = -1;
        StackPanel? body = null;
        foreach (var block in Document?.Blocks ?? [])
        {
            if (AreSectionsFoldable && block is Heading { Level: 2 } heading)
            {
                rank++;
                body = new StackPanel { Spacing = 10, Classes = { "section-body" }, IsVisible = OpenSections.Contains(rank) };
                // PROTOTYPE (#323): header and body in the variant's section.
                _blocks.Children.Add(new Avalonia.Controls.Primitives.HeaderedContentControl
                    { Header = SectionHeader(heading, rank, body), Content = body, Classes = { "section" } });
            }
            else
                (body?.Children ?? _blocks.Children).Add(Block(block));
        }
    }

    /// <summary>The header of a Section: a button, so that the click, Enter and Space toggle it, with a mark and the heading.</summary>
    private Button SectionHeader(Heading heading, int rank, StackPanel body)
    {
        var mark = new Prototype.Icon { Kind = "section", On = body.IsVisible, VerticalAlignment = VerticalAlignment.Center, Foreground = (IBrush)Avalonia.Application.Current!.Resources["AccentBrush"]! };
        _sections.Add(new SectionParts(body, mark));
        var title = Text(heading.Inlines, "heading2");
        title.IsHitTestVisible = false;
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(mark);
        content.Children.Add(title);
        var toggle = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Classes = { "section-toggle" },
        };
        toggle.Click += (_, _) =>
        {
            var open = !body.IsVisible;
            _sections[rank].Set(open);
            SectionToggled?.Invoke(this, new SectionToggledEventArgs(rank, open));
        };
        return toggle;
    }

    private static void Pixel(TextBlock text)
    {
        text.FontFamily = (FontFamily)Avalonia.Application.Current!.Resources["PixelFont"]!;
        text.FontSize = 16;
        text.Foreground = (IBrush)Avalonia.Application.Current!.Resources["AccentBrush"]!;
        TextOptions.SetTextRenderingMode(text, TextRenderingMode.Alias);
    }

    private Control Block(ExplanationBlock block) => block switch
    {
        Heading heading => Text(heading.Inlines, heading.Level == 1 ? "heading1" : "heading2"),
        Paragraph paragraph => Text(paragraph.Inlines, "paragraph"),
        CodeListing code => Code(code),
        ExplanationList list => List(list),
        Table table => Table(table),
        Figure figure => FigureOf(figure),
        RawText raw => new SelectableTextBlock { Text = raw.Text, TextWrapping = TextWrapping.Wrap, FontFamily = Monospace, Classes = { "raw" } },
        _ => throw new ArgumentException($"An explanation has no block {block.GetType().Name}.", nameof(block)),
    };

    private FigureControl FigureOf(Figure figure)
    {
        var control = new FigureControl(figure.Drawing) { Classes = { "figure" }, PinStates = StatesOf(figure.Drawing) };
        _figures.Add(control);
        return control;
    }

    private IReadOnlyDictionary<int, PinState> StatesOf(IFigure figure) =>
        PinStates is { } states && states.TryGetValue(figure, out var found) ? found : new Dictionary<int, PinState>();

    private ExplanationTextBlock Text(IReadOnlyList<ExplanationInline> inlines, string kind)
    {
        var text = new ExplanationTextBlock(inlines, OnHovered, target => DatasheetRequested?.Invoke(this, target)) { Classes = { kind } };
        switch (kind)
        {
            case "heading1":
                Pixel(text);
                break;
            case "heading2":
                Pixel(text);
                text.ClearValue(TextBlock.ForegroundProperty);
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
            FontSize = 14,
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
            CornerRadius = new CornerRadius(0),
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
    private Border Table(Table table)
    {
        var columns = table.Alignments.Count;
        foreach (var row in table.Rows)
            columns = Math.Max(columns, row.Cells.Count);

        var grid = new Grid { Classes = { "table", "table-grid" } };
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
                var cell = new Border { Child = text, Classes = { row.IsHeader ? "th" : "td" } };
                // PROTOTYPE (#323): every other row, the header not counted, for variant 3.
                cell.Classes.Set("alt", !row.IsHeader && index % 2 == 0);
                Grid.SetRow(cell, index);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }
        }

        return new Border { Child = grid, Classes = { "table-frame" } };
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

/// <summary>A Section of an explanation was opened or closed by the player.</summary>
public sealed class SectionToggledEventArgs(int rank, bool open) : EventArgs
{
    /// <summary>The rank of the Section among the level-2 headings, 0-based.</summary>
    public int Rank { get; } = rank;

    /// <summary>Whether the Section is open now.</summary>
    public bool Open { get; } = open;
}
