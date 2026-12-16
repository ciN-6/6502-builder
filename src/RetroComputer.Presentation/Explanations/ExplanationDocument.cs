using RetroComputer.Modding;

namespace RetroComputer.Presentation.Explanations;

/// <summary>
/// A tech's explanation, read from its Markdown into blocks and inlines (Docs/architecture.md, "A tech's
/// explanation"): references resolved against the parts loaded, figures read by their kind, named values
/// formatted by the <see cref="Localization.Localizer"/>. Immutable; rebuilt when it is shown, when the
/// language changes and when a named value changes, never per frame. The view only turns it into controls.
/// </summary>
/// <param name="Blocks">Its blocks, in order.</param>
public sealed record ExplanationDocument(IReadOnlyList<ExplanationBlock> Blocks);

/// <summary>A block of an explanation.</summary>
public abstract record ExplanationBlock;

/// <summary>A heading, <c># Title</c> (level 1) or <c>## Section</c> (level 2).</summary>
public sealed record Heading(int Level, IReadOnlyList<ExplanationInline> Inlines) : ExplanationBlock;

/// <summary>A paragraph.</summary>
public sealed record Paragraph(IReadOnlyList<ExplanationInline> Inlines) : ExplanationBlock;

/// <summary>A fenced block of code, shown as written, with a "copy" button.</summary>
/// <param name="Language">Its language: <c>asm</c>, or empty when the block names none.</param>
/// <param name="Code">Its lines, joined by <c>\n</c>, never with values put in.</param>
public sealed record CodeListing(string Language, string Code) : ExplanationBlock
{
    /// <summary>
    /// What each piece of an <c>asm</c> block is, for the view to colour as the Editor does, read by the first assembler the
    /// game knows; errors are left uncoloured, since a listing may show a line on its own. None for a block in no language.
    /// </summary>
    public IReadOnlyList<SourceSegment> Segments { get; init; } = [];

    public bool Equals(CodeListing? other) => other is not null && Language == other.Language && Code == other.Code;

    public override int GetHashCode() => HashCode.Combine(Language, Code);
}

/// <summary>A bulleted list, or a numbered one counting from <paramref name="Start"/>.</summary>
public sealed record ExplanationList(bool Numbered, int Start, IReadOnlyList<ListItem> Items) : ExplanationBlock;

/// <summary>An item of a list: its blocks, often a single paragraph.</summary>
public sealed record ListItem(IReadOnlyList<ExplanationBlock> Blocks);

/// <summary>A simple pipe table: rows of cells, the header row first.</summary>
/// <param name="Alignments">How each column is aligned.</param>
/// <param name="Rows">Its rows.</param>
public sealed record Table(IReadOnlyList<ColumnAlignment> Alignments, IReadOnlyList<TableRow> Rows) : ExplanationBlock;

/// <summary>A row of a table: a header row or a body row, each cell a line of inlines.</summary>
public sealed record TableRow(bool IsHeader, IReadOnlyList<IReadOnlyList<ExplanationInline>> Cells);

/// <summary>How a table's column is aligned.</summary>
public enum ColumnAlignment
{
    Left,
    Centre,
    Right,
}

/// <summary>A figure the game draws, from a fenced block whose info string names a figure kind (<c>```pinout core.w65c02s highlight=40</c>).</summary>
/// <param name="Kind">The figure kind's name: <c>pinout</c>.</param>
/// <param name="Arguments">The rest of the info string: <c>core.w65c02s highlight=40</c>.</param>
/// <param name="Drawing">The figure its kind read, which the view draws through its <see cref="IPainter"/>.</param>
public sealed record Figure(string Kind, string Arguments, IFigure Drawing) : ExplanationBlock;

/// <summary>A file's raw text, shown as is when neither it nor the English explanation could be read.</summary>
public sealed record RawText(string Text) : ExplanationBlock;

/// <summary>An inline of a block.</summary>
public abstract record ExplanationInline;

/// <summary>Plain text, values already put in.</summary>
public sealed record PlainText(string Text) : ExplanationInline;

/// <summary>Italic (<c>*text*</c>) or bold (<c>**text**</c>) inlines.</summary>
public sealed record Emphasis(bool Strong, IReadOnlyList<ExplanationInline> Inlines) : ExplanationInline;

/// <summary>Inline code, shown as written, never with values put in.</summary>
public sealed record InlineCode(string Code) : ExplanationInline;

/// <summary>
/// A reference to a part, <c>[W65C02S](part:core.w65c02s)</c>, or one of its pins,
/// <c>[RESB](pin:core.w65c02s/40)</c>: hovering it highlights the part or the pin on the workbench and in the
/// inventory.
/// </summary>
public sealed record Reference(ReferenceTarget Target, IReadOnlyList<ExplanationInline> Inlines) : ExplanationInline;

/// <summary>What a reference points at: a part, or one of its pins when <paramref name="Pin"/> is given.</summary>
/// <param name="PartId">The part's id: <c>core.w65c02s</c>.</param>
/// <param name="Pin">The pin's number, from 1, or <see langword="null"/> for the part itself.</param>
public sealed record ReferenceTarget(string PartId, int? Pin = null);

/// <summary>A hard line break inside a block (two spaces or a backslash at the end of a line).</summary>
public sealed record LineBreak : ExplanationInline;
