using System.Globalization;
using System.Text;
using Markdig;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using Md = Markdig.Syntax;
using MdInlines = Markdig.Syntax.Inlines;
using MdTables = Markdig.Extensions.Tables;

namespace RetroComputer.Presentation.Explanations;

/// <summary>
/// Reads a tech's Markdown into an <see cref="ExplanationDocument"/> (Docs/architecture.md, "A tech's
/// explanation"). Markdig parses CommonMark with pipe tables; this reader keeps the allowed subset and
/// refuses the rest with file, line and column: raw HTML, images, web links, setext headings, headings
/// below level 2, indented code, quotes and rules, a code block whose info string is neither a code
/// language nor a figure kind, an unknown part, pin or value.
/// </summary>
/// <remarks>
/// HTML, images and setext headings stay in Markdig's pipeline so that they can be found and refused
/// where they are written, rather than silently read as text.
/// </remarks>
public sealed class ExplanationReader
{
    /// <summary>The code language a fenced block may name, besides none: the assembly the Editor highlights.</summary>
    public const string Assembly = "asm";

    private const string PartScheme = "part:";
    private const string PinScheme = "pin:";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UsePreciseSourceLocation()
        .Build();

    private readonly string _file;
    private readonly string _language;
    private readonly ExplanationContext _context;
    private readonly List<ExplanationError> _errors = [];

    private ExplanationReader(string file, string language, ExplanationContext context)
    {
        _file = file;
        _language = language;
        _context = context;
    }

    /// <summary>Reads <paramref name="markdown"/>, the text of <paramref name="file"/>, written in <paramref name="language"/>.</summary>
    /// <returns>The document, or every error found when the file cannot be read.</returns>
    public static ExplanationReading Read(string markdown, string file, string language, ExplanationContext context)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(context);

        var reader = new ExplanationReader(file, language, context);
        var blocks = reader.Blocks(Markdown.Parse(markdown, Pipeline));
        return reader._errors.Count == 0
            ? new ExplanationReading(new ExplanationDocument(blocks), [])
            : new ExplanationReading(null, [.. reader._errors]);
    }

    /// <summary>
    /// Reads the text of a hint's written pointer, <paramref name="text"/>, the text of the key <paramref name="key"/> in
    /// <paramref name="language"/>: one paragraph in the inline subset (emphasis, inline code, references) with the
    /// named values. Anything else, a second paragraph included, is refused at its line and column.
    /// </summary>
    /// <returns>A document of one paragraph (none for an empty text), or every error found; errors name the key as their file.</returns>
    public static ExplanationReading ReadInline(string text, string key, string language, ExplanationContext context)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(context);

        var reader = new ExplanationReader(key, language, context);
        var blocks = new List<ExplanationBlock>();
        foreach (var block in Markdown.Parse(text, Pipeline))
        {
            if (block is Md.LinkReferenceDefinitionGroup or Md.BlankLineBlock)
                continue;
            if (block is Md.ParagraphBlock paragraph && blocks.Count == 0)
                blocks.Add(new Paragraph(reader.Inlines(paragraph.Inline)));
            else
                reader.Error(block, "a hint is one paragraph of text: emphasis, inline code and references.");
        }

        return reader._errors.Count == 0
            ? new ExplanationReading(new ExplanationDocument(blocks), [])
            : new ExplanationReading(null, [.. reader._errors]);
    }

    // ---- Blocks. ----

    private List<ExplanationBlock> Blocks(Md.ContainerBlock container)
    {
        var blocks = new List<ExplanationBlock>();
        foreach (var block in container)
        {
            if (Block(block) is { } read)
                blocks.Add(read);
        }
        return blocks;
    }

    private ExplanationBlock? Block(Md.Block block)
    {
        switch (block)
        {
            case Md.HeadingBlock { IsSetext: true }:
                return Refused<ExplanationBlock>(block, "an underlined heading is refused: write # Title or ## Section.");
            case Md.HeadingBlock heading when heading.Level > 2:
                return Refused<ExplanationBlock>(block, "headings have two levels, # and ##.");
            case Md.HeadingBlock heading:
                return new Heading(heading.Level, Inlines(heading.Inline));
            case Md.ParagraphBlock paragraph:
                return new Paragraph(Inlines(paragraph.Inline));
            case Md.FencedCodeBlock fenced:
                return Fenced(fenced);
            case Md.CodeBlock:
                return Refused<ExplanationBlock>(block, "indented code is refused: write it in a fenced block (```).");
            case Md.ListBlock list:
                return List(list);
            case MdTables.Table table:
                return Table(table);
            case Md.HtmlBlock:
                return Refused<ExplanationBlock>(block, "raw HTML is refused.");
            case Md.LinkReferenceDefinitionGroup or Md.BlankLineBlock:
                return null;
            default:
                return Refused<ExplanationBlock>(block, $"{Describe(block)} is refused: an explanation holds paragraphs, headings, lists, simple tables, fenced code and figures.");
        }
    }

    private ExplanationBlock? Fenced(Md.FencedCodeBlock fenced)
    {
        var info = fenced.Info ?? "";
        if (info.Length == 0)
            return new CodeListing(info, fenced.Lines.ToString());
        if (info == Assembly)
        {
            var code = fenced.Lines.ToString();
            return new CodeListing(info, code)
            {
                Segments = _context.Assembler?.Assemble(code).Segments.Where(segment => segment.Kind != SegmentKind.Error).ToList() ?? [],
            };
        }

        if (!_context.FigureKinds.TryGetValue(info, out var kind))
        {
            var kinds = string.Join(", ", _context.FigureKinds.Keys.Order(StringComparer.Ordinal));
            return Refused<ExplanationBlock>(fenced, $"'{info}' is neither a code language ({Assembly}) nor a figure kind ({kinds}).");
        }

        var arguments = (fenced.Arguments ?? "").Trim();
        try
        {
            return new Figure(info, arguments, kind.Read(arguments, _context.FindPart));
        }
        catch (ArgumentException exception)
        {
            return Refused<ExplanationBlock>(fenced, $"the {info} figure cannot be read: {exception.Message}");
        }
    }

    private ExplanationList List(Md.ListBlock list)
    {
        var start = 1;
        if (list.IsOrdered && int.TryParse(list.OrderedStart, NumberStyles.None, CultureInfo.InvariantCulture, out var ordered))
            start = ordered;

        var items = new List<ListItem>();
        foreach (var item in list)
            items.Add(new ListItem(Blocks((Md.ContainerBlock)item)));
        return new ExplanationList(list.IsOrdered, start, items);
    }

    private Table Table(MdTables.Table table)
    {
        var alignments = table.ColumnDefinitions
            .Select(column => column.Alignment switch
            {
                MdTables.TableColumnAlign.Center => ColumnAlignment.Centre,
                MdTables.TableColumnAlign.Right => ColumnAlignment.Right,
                _ => ColumnAlignment.Left,
            })
            .ToList();

        var rows = new List<TableRow>();
        foreach (var row in table.OfType<MdTables.TableRow>())
        {
            var cells = new List<IReadOnlyList<ExplanationInline>>();
            foreach (var cell in row.OfType<MdTables.TableCell>())
            {
                var inlines = new List<ExplanationInline>();
                foreach (var block in cell)
                {
                    if (block is Md.ParagraphBlock paragraph)
                        inlines.AddRange(Inlines(paragraph.Inline));
                    else
                        Error(block, "a table's cell holds one line of text.");
                }
                cells.Add(inlines);
            }
            rows.Add(new TableRow(row.IsHeader, cells));
        }

        return new Table(alignments, rows);
    }

    // ---- Inlines. ----

    private List<ExplanationInline> Inlines(MdInlines.ContainerInline? container)
    {
        var inlines = new List<ExplanationInline>();
        var text = new List<TextChar>();
        for (var inline = container?.FirstChild; inline is not null; inline = inline.NextSibling)
        {
            switch (inline)
            {
                case MdInlines.LiteralInline literal:
                    var content = literal.Content.ToString();
                    for (var i = 0; i < content.Length; i++)
                        text.Add(new TextChar(content[i], literal.Line, literal.Column + i, Escaped: i == 0 && literal.IsFirstCharacterEscaped));
                    continue;
                case MdInlines.HtmlEntityInline entity:
                    foreach (var c in entity.Transcoded.ToString())
                        text.Add(new TextChar(c, entity.Line, entity.Column, Escaped: true));
                    continue;
                case MdInlines.LineBreakInline { IsHard: false } soft:
                    text.Add(new TextChar(' ', soft.Line, soft.Column, Escaped: false));
                    continue;
            }

            Text(text, inlines);
            switch (inline)
            {
                case MdInlines.LineBreakInline:
                    inlines.Add(new LineBreak());
                    break;
                case MdInlines.EmphasisInline { DelimiterCount: 1 or 2 } emphasis:
                    inlines.Add(new Emphasis(emphasis.DelimiterCount == 2, Inlines(emphasis)));
                    break;
                case MdInlines.CodeInline code:
                    inlines.Add(new InlineCode(code.Content));
                    break;
                case MdInlines.LinkInline { IsImage: true }:
                    Error(inline, "images are refused: draw a figure instead.");
                    break;
                case MdInlines.LinkInline link when !link.IsAutoLink:
                    if (Reference(link) is { } reference)
                        inlines.Add(reference);
                    break;
                case MdInlines.LinkInline or MdInlines.AutolinkInline:
                    Error(inline, WebLink);
                    break;
                case MdInlines.HtmlInline:
                    Error(inline, "raw HTML is refused.");
                    break;
                default:
                    Error(inline, $"{Describe(inline)} is refused: text holds emphasis, inline code and references.");
                    break;
            }
        }

        Text(text, inlines);
        return inlines;
    }

    private const string WebLink = "web links are refused: a link points at part:<part-id> or pin:<part-id>/<pin-number>.";

    private Reference? Reference(MdInlines.LinkInline link)
    {
        var url = link.Url ?? "";
        if (url.StartsWith(PartScheme, StringComparison.Ordinal))
        {
            var id = url[PartScheme.Length..];
            if (_context.FindPart(id) is null)
                return Refused<Reference>(link, $"there is no part {id}.");
            return new Reference(new ReferenceTarget(id), Inlines(link));
        }

        if (url.StartsWith(PinScheme, StringComparison.Ordinal))
        {
            var target = url[PinScheme.Length..];
            var slash = target.LastIndexOf('/');
            if (slash < 0)
                return Refused<Reference>(link, $"'{url}' names no pin: write pin:<part-id>/<pin-number>.");

            var id = target[..slash];
            if (_context.FindPart(id) is not { } part)
                return Refused<Reference>(link, $"there is no part {id}.");
            if (!int.TryParse(target.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var pin) || pin < 1 || pin > part.Pins.Count)
                return Refused<Reference>(link, $"{id} has no pin '{target[(slash + 1)..]}': its pins are numbered 1 to {part.Pins.Count}.");
            return new Reference(new ReferenceTarget(id, pin), Inlines(link));
        }

        return Refused<Reference>(link, WebLink);
    }

    // ---- Text and named values. ----

    /// <summary>
    /// Adds the text gathered so far, if any, as one <see cref="PlainText"/>, each <c>{value}</c> in it
    /// formatted; an escaped brace (<c>\{</c>) is a brace.
    /// </summary>
    private void Text(List<TextChar> text, List<ExplanationInline> inlines)
    {
        if (text.Count == 0)
            return;

        var output = new StringBuilder();
        for (var i = 0; i < text.Count; i++)
        {
            if (text[i].Char != '{' || text[i].Escaped)
            {
                output.Append(text[i].Char);
                continue;
            }

            if (Close(text, i) is not { } close)
            {
                Error(text[i].Line, text[i].Column, "this brace opens a value that is never closed: write \\{ for a brace.");
                break;
            }

            var placeholder = string.Concat(text.Skip(i).Take(close - i + 1).Select(c => c.Char));
            if (Value(placeholder, text[i]) is { } value)
                output.Append(value);
            i = close;
        }

        inlines.Add(new PlainText(output.ToString()));
        text.Clear();
    }

    /// <summary>The position of the unescaped brace that closes the one at <paramref name="open"/>.</summary>
    private static int? Close(List<TextChar> text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Count; i++)
        {
            if (text[i].Escaped)
                continue;
            if (text[i].Char == '{')
                depth++;
            else if (text[i].Char == '}' && --depth == 0)
                return i;
        }
        return null;
    }

    /// <summary>A placeholder, <c>{name}</c> or <c>{name, plural, …}</c>, formatted with the named value.</summary>
    private string? Value(string placeholder, TextChar at)
    {
        var inside = placeholder[1..^1];
        var comma = inside.IndexOf(',', StringComparison.Ordinal);
        var name = (comma < 0 ? inside : inside[..comma]).Trim();
        if (!_context.Values.TryGet(name, out var value))
            return Refused<string>(at.Line, at.Column, $"there is no value {name}.");

        var formatted = _context.Localizer.FormatPattern(placeholder, _language, new Message(name, Argument(value)));
        return formatted == placeholder
            ? Refused<string>(at.Line, at.Column, $"the value {placeholder} cannot be read: write {{name}}, {{name, plural, …}} or {{name, select, …}}.")
            : formatted;
    }

    private static MessageArgument Argument(NamedValue value) => value.Kind switch
    {
        NamedValueKind.Number => MessageArgument.Number(value.Name, value.Value, value.Decimals),
        NamedValueKind.Quantity => MessageArgument.Quantity(value.Name, value.Value, new Unit(value.Text), value.Decimals),
        NamedValueKind.Money => MessageArgument.Money(value.Name, value.Amount),
        NamedValueKind.Key => MessageArgument.Key(value.Name, value.Text),
        _ => MessageArgument.Raw(value.Name, value.Text),
    };

    // ---- Errors. ----

    /// <summary>Keeps an error where <paramref name="where"/> was written; <see langword="null"/>, for what could not be read.</summary>
    private T? Refused<T>(Md.MarkdownObject where, string reason) where T : class => Refused<T>(where.Line, where.Column, reason);

    private T? Refused<T>(int line, int column, string reason) where T : class
    {
        Error(line, column, reason);
        return null;
    }

    private void Error(Md.MarkdownObject where, string reason) => Error(where.Line, where.Column, reason);

    /// <summary>Keeps an error at a zero-based line and column of Markdig's.</summary>
    private void Error(int line, int column, string reason) =>
        _errors.Add(new ExplanationError(_file, line + 1, column + 1, reason));

    private static string Describe(Md.MarkdownObject what) => what switch
    {
        Md.QuoteBlock => "a quote",
        Md.ThematicBreakBlock => "a horizontal rule",
        _ => what.GetType().Name,
    };

    /// <summary>A character of text, where it was written, and whether a backslash escaped it.</summary>
    private readonly record struct TextChar(char Char, int Line, int Column, bool Escaped);
}

/// <summary>What reading an explanation gave: its document, or why it cannot be read.</summary>
/// <param name="Document">The document, or <see langword="null"/> when the file has errors.</param>
/// <param name="Errors">Every error, in the order they were found; empty for a document.</param>
public sealed record ExplanationReading(ExplanationDocument? Document, IReadOnlyList<ExplanationError> Errors);
