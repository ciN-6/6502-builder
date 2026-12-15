using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Explanations;
using static RetroComputer.Presentation.Tests.ExplanationFixture;

namespace RetroComputer.Presentation.Tests;

/// <summary>A tech's Markdown read into an explanation document, without Avalonia: each element allowed, each refused.</summary>
public sealed class ExplanationReaderTests
{
    // ---- Allowed. ----

    [Fact]
    public void Paragraphs_and_headings_on_two_levels_are_read_in_order()
    {
        var blocks = Blocks("# The bare processor\n\nA computer starts\nwith its processor.\n\n## Give it power\n\nPlug it in.");

        Assert.Collection(blocks,
            block => Assert.Equal((1, "The bare processor"), (Assert.IsType<Heading>(block).Level, Text(((Heading)block).Inlines))),
            block => Assert.Equal("A computer starts with its processor.", Text(Assert.IsType<Paragraph>(block).Inlines)),
            block => Assert.Equal((2, "Give it power"), (Assert.IsType<Heading>(block).Level, Text(((Heading)block).Inlines))),
            block => Assert.Equal("Plug it in.", Text(Assert.IsType<Paragraph>(block).Inlines)));
    }

    [Fact]
    public void Bold_italic_and_inline_code_are_read_as_such()
    {
        var inlines = Inlines("The **+** rails, *PHI2*, `A0` and a line  \nbreak.");

        Assert.Collection(inlines,
            inline => Assert.Equal("The ", Assert.IsType<PlainText>(inline).Text),
            inline =>
            {
                var bold = Assert.IsType<Emphasis>(inline);
                Assert.True(bold.Strong);
                Assert.Equal("+", Text(bold.Inlines));
            },
            inline => Assert.Equal(" rails, ", Assert.IsType<PlainText>(inline).Text),
            inline =>
            {
                var italic = Assert.IsType<Emphasis>(inline);
                Assert.False(italic.Strong);
                Assert.Equal("PHI2", Text(italic.Inlines));
            },
            inline => Assert.Equal(", ", Assert.IsType<PlainText>(inline).Text),
            inline => Assert.Equal("A0", Assert.IsType<InlineCode>(inline).Code),
            inline => Assert.Equal(" and a line", Assert.IsType<PlainText>(inline).Text),
            inline => Assert.IsType<LineBreak>(inline),
            inline => Assert.Equal("break.", Assert.IsType<PlainText>(inline).Text));
    }

    [Theory]
    [InlineData("```\nLDA #$01\n```", "")]
    [InlineData("```asm\nLDA #$01\n```", "asm")]
    public void A_fenced_code_block_with_no_language_or_asm_is_kept_as_written(string markdown, string language)
    {
        var code = Assert.IsType<CodeListing>(Assert.Single(Blocks(markdown)));

        Assert.Equal((language, "LDA #$01"), (code.Language, code.Code));
    }

    [Fact]
    public void Bulleted_and_numbered_lists_are_read_with_their_items()
    {
        var blocks = Blocks("- Wire VDD.\n- Wire VSS.\n\n3. Seat it.\n4. Power it.");

        var bullets = Assert.IsType<ExplanationList>(blocks[0]);
        Assert.False(bullets.Numbered);
        Assert.Equal(["Wire VDD.", "Wire VSS."], bullets.Items.Select(item => Text(Assert.IsType<Paragraph>(Assert.Single(item.Blocks)).Inlines)));
        var numbered = Assert.IsType<ExplanationList>(blocks[1]);
        Assert.True(numbered.Numbered);
        Assert.Equal(3, numbered.Start);
        Assert.Equal(2, numbered.Items.Count);
    }

    [Fact]
    public void A_simple_pipe_table_is_read_as_rows_of_cells_the_header_first()
    {
        var table = Assert.IsType<Table>(Assert.Single(Blocks("""
            | Pin | Name | What it does |
            |---:|:---:|---|
            | 2 | [RDY](pin:core.w65c02s/2) | Holds the **processor** |
            """)));

        Assert.Equal([ColumnAlignment.Right, ColumnAlignment.Centre, ColumnAlignment.Left], table.Alignments);
        Assert.Collection(table.Rows,
            header =>
            {
                Assert.True(header.IsHeader);
                Assert.Equal(["Pin", "Name", "What it does"], header.Cells.Select(Text));
            },
            row =>
            {
                Assert.False(row.IsHeader);
                Assert.Equal(["2", "RDY", "Holds the processor"], row.Cells.Select(Text));
                Assert.Equal(new ReferenceTarget("core.w65c02s", 2), Assert.IsType<Reference>(Assert.Single(row.Cells[1])).Target);
            });
    }

    // ---- References. ----

    [Fact]
    public void A_reference_to_a_part_or_to_a_pin_is_resolved_with_its_text()
    {
        var inlines = Inlines("A [W65C02S](part:core.w65c02s) and its [*RESB*](pin:core.w65c02s/40).");

        var part = Assert.IsType<Reference>(inlines[1]);
        Assert.Equal(new ReferenceTarget("core.w65c02s"), part.Target);
        Assert.Equal("W65C02S", Text(part.Inlines));
        var pin = Assert.IsType<Reference>(inlines[3]);
        Assert.Equal(new ReferenceTarget("core.w65c02s", 40), pin.Target);
        Assert.IsType<Emphasis>(Assert.Single(pin.Inlines));
    }

    // ---- Figures. ----

    [Fact]
    public void A_pinout_block_is_a_figure_drawn_from_the_part_s_data_with_its_pins_highlighted()
    {
        var figure = Assert.IsType<Figure>(Assert.Single(Blocks("```pinout core.w65c02s highlight=40\n```")));

        Assert.Equal(("pinout", "core.w65c02s highlight=40"), (figure.Kind, figure.Arguments));
        var painter = new RecordingPainter();
        figure.Drawing.Draw(painter);
        var highlighted = painter.Calls.OfType<TextCall>().Where(call => call.Colour == PinoutFigure.Highlight).Select(call => call.Text.Text);
        Assert.Contains("RESB", highlighted);
        Assert.DoesNotContain("VDD", highlighted);
    }

    // ---- Values. ----

    [Fact]
    public void A_value_is_formatted_by_the_localizer_in_the_explanation_s_language()
    {
        Assert.Equal(
            "It costs $ 8.00: a W65C02S microprocessor, marked W65C02S6TPG-14, clocked at 500 Hz.",
            Text(Inlines("It costs {core.w65c02s.price}: a {core.w65c02s.name}, marked {test.marking}, clocked at {test.clock}.")));

        var localizer = Localizer();
        localizer.Language = "fr";
        Assert.Equal("Il coûte 8,00 $ : un microprocesseur W65C02S.", Text(Inlines("Il coûte {core.w65c02s.price} : un {core.w65c02s.name}.", "fr", localizer)));
    }

    [Theory]
    [InlineData("{test.one, plural, one {# wire} other {# wires}}", "en", "1 wire")]
    [InlineData("{test.wires, plural, one {# wire} other {# wires}}", "en", "60 wires")]
    [InlineData("{test.wires, plural, =60 {a full bag} other {# wires}}", "en", "a full bag")]
    [InlineData("{test.one, plural, one {# fil} other {# fils}}", "fr", "1 fil")]
    [InlineData("{test.marking, select, W65C02S6TPG-14 {the usual one} other {another}}", "en", "the usual one")]
    public void A_value_takes_the_plural_and_select_syntax_of_the_language_files(string markdown, string language, string expected)
    {
        var localizer = Localizer();
        localizer.Language = language;

        Assert.Equal(expected, Text(Inlines(markdown, language, localizer)));
    }

    [Fact]
    public void A_value_inside_emphasis_or_a_reference_is_formatted_too()
    {
        Assert.Equal("Only $ 8.00 for a W65C02S microprocessor.", Text(Inlines("Only **{core.w65c02s.price}** for a [{core.w65c02s.name}](part:core.w65c02s).")));
    }

    [Fact]
    public void An_escaped_brace_is_a_brace_and_nothing_is_replaced_in_code()
    {
        var blocks = Blocks("Write \\{test.wires} or `{test.wires}`.\n\n```asm\n.byte {test.wires}\n```");

        Assert.Equal("Write {test.wires} or `{test.wires}`.", Text(Assert.IsType<Paragraph>(blocks[0]).Inlines));
        Assert.Equal(".byte {test.wires}", Assert.IsType<CodeListing>(blocks[1]).Code);
    }

    // ---- Refused, with line and column. ----

    [Theory]
    [InlineData("Text\n\n<div>raw</div>", 3, 1, "HTML")]
    [InlineData("A line<br>break.", 1, 7, "HTML")]
    [InlineData("See ![chip](chip.png) here.", 1, 5, "image")]
    [InlineData("See [the datasheet](https://example.com) here.", 1, 5, "web link")]
    [InlineData("See <https://example.com> here.", 1, 5, "web link")]
    [InlineData("Title\n=====", 2, 1, "underlined heading")]
    [InlineData("Title\n-----", 2, 1, "underlined heading")]
    [InlineData("### Too deep", 1, 1, "two levels")]
    [InlineData("Text\n\n    LDA #$01", 3, 1, "indented code")]
    [InlineData("> A quote", 1, 1, "quote")]
    [InlineData("Text\n\n***", 3, 1, "rule")]
    [InlineData("```pinot core.w65c02s\n```", 1, 1, "'pinot' is neither a code language (asm) nor a figure kind (pinout)")]
    [InlineData("```pinout core.nothing\n```", 1, 1, "there is no part core.nothing")]
    [InlineData("A [chip](part:core.nothing).", 1, 3, "there is no part core.nothing")]
    [InlineData("A [pin](pin:core.w65c02s/41).", 1, 3, "core.w65c02s has no pin '41'")]
    [InlineData("A [pin](pin:core.nothing/1).", 1, 3, "there is no part core.nothing")]
    [InlineData("A [pin](pin:core.w65c02s).", 1, 3, "names no pin")]
    [InlineData("Line one\nis {test.nothing}.", 2, 4, "there is no value test.nothing")]
    [InlineData("An { open brace.", 1, 4, "never closed")]
    [InlineData("A {test.wires, plural} value.", 1, 3, "cannot be read")]
    public void A_refused_element_is_an_error_at_its_line_and_column(string markdown, int line, int column, string reason)
    {
        var reading = Read(markdown);

        Assert.Null(reading.Document);
        var error = Assert.Single(reading.Errors);
        Assert.Equal((FileName, line, column), (error.File, error.Line, error.Column));
        Assert.Contains(reason, error.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_error_of_a_file_is_listed_not_only_the_first()
    {
        var reading = Read("# Title\n\nSome <b>bold</b> text.\n\nA [chip](part:core.nothing).");

        Assert.Equal([(3, 6), (3, 13), (5, 3)], reading.Errors.Select(error => (error.Line, error.Column)));
    }

    // ---- A hint's text. ----

    [Fact]
    public void A_hint_s_text_is_one_paragraph_with_inline_code_references_and_values()
    {
        var reading = ExplanationReader.ReadInline(
            "Tie it through a [W65C02S](part:core.w65c02s) of {core.w65c02s.price}, hold [RESB](pin:core.w65c02s/40) at `$EA`.",
            "core.tech.test.hint.1", "en", Context());

        Assert.Empty(reading.Errors);
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(reading.Document!.Blocks));
        Assert.Equal("Tie it through a W65C02S of $ 8.00, hold RESB at `$EA`.", Text(paragraph.Inlines));
        Assert.Equal(
            [new ReferenceTarget("core.w65c02s"), new ReferenceTarget("core.w65c02s", 40)],
            paragraph.Inlines.OfType<Reference>().Select(reference => reference.Target));
    }

    [Theory]
    [InlineData("# A title", 1, 1)]
    [InlineData("One.\n\nTwo.", 3, 1)]
    [InlineData("- a list", 1, 1)]
    [InlineData("```\nLDA\n```", 1, 1)]
    [InlineData("Hold [RESB](pin:core.w65c02s/41).", 1, 6)]
    [InlineData("See [the datasheet](https://wdc65xx.com).", 1, 5)]
    public void A_hint_s_text_refuses_blocks_a_second_paragraph_and_bad_references_at_their_line_and_column(string text, int line, int column)
    {
        var reading = ExplanationReader.ReadInline(text, "core.tech.test.hint.1", "en", Context());

        var error = Assert.Single(reading.Errors);
        Assert.Equal(("core.tech.test.hint.1", line, column), (error.File, error.Line, error.Column));
        Assert.Null(reading.Document);
    }
}
