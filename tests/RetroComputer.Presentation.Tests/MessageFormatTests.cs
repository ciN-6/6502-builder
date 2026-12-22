using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

/// <summary>Messages: a key and typed arguments, formatted by the <see cref="Localizer"/>.</summary>
public sealed class MessageFormatTests
{
    private static Localizer LocalizerWith(string english, string? french = null)
    {
        var localizer = new Localizer();
        localizer.AddTable("en", english);
        if (french is not null)
            localizer.AddTable("fr", french);
        return localizer;
    }

    [Fact]
    public void Named_arguments_take_a_raw_identifier_as_is_and_translate_a_key()
    {
        var localizer = LocalizerWith("""
            {
              "core.part.kind.wire": "wire",
              "core.event.removed": "Removed the {kind} on {pin}."
            }
            """);

        var text = localizer.Format(new Message("core.event.removed",
            MessageArgument.Raw("pin", "a13"),
            MessageArgument.Key("kind", "core.part.kind.wire")));

        Assert.Equal("Removed the wire on a13.", text);
    }

    [Theory]
    [InlineData("en", "Voltage: 1.00")]
    [InlineData("fr", "Tension : 1,00")]
    public void A_number_is_formatted_for_the_language(string language, string expected)
    {
        var localizer = LocalizerWith(
            """{ "core.test.voltage": "Voltage: {value}" }""",
            """{ "core.test.voltage": "Tension : {value}" }""");
        localizer.Language = language;

        var text = localizer.Format(new Message("core.test.voltage", MessageArgument.Number("value", 1, decimals: 2)));

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData(0, 0, "0 parts left")]
    [InlineData(1, 0, "1 part left")]
    [InlineData(2, 0, "2 parts left")]
    [InlineData(1, 1, "1.0 parts left")]
    public void Plural_in_English_is_one_for_exactly_1_and_other_otherwise(double count, int decimals, string expected)
    {
        var localizer = LocalizerWith("""
            { "core.test.left": "{count, plural, one {# part} other {# parts}} left" }
            """);

        var text = localizer.Format(new Message("core.test.left", MessageArgument.Number("count", count, decimals)));

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData(0, 0, "0 pièce restante")]
    [InlineData(1, 0, "1 pièce restante")]
    [InlineData(1.5, 1, "1,5 pièce restante")]
    [InlineData(2, 0, "2 pièces restantes")]
    public void Plural_in_French_is_one_below_2_and_other_from_2(double count, int decimals, string expected)
    {
        var localizer = LocalizerWith(
            """{ "core.test.left": "{count, plural, one {# part} other {# parts}} left" }""",
            """{ "core.test.left": "{count, plural, one {# pièce restante} other {# pièces restantes}}" }""");
        localizer.Language = "fr";

        var text = localizer.Format(new Message("core.test.left", MessageArgument.Number("count", count, decimals)));

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData(0, "No part on a13.")]
    [InlineData(3, "3 parts on a13.")]
    public void A_plural_branch_can_match_an_exact_value_and_hold_other_arguments(double count, string expected)
    {
        var localizer = LocalizerWith("""
            { "core.test.on": "{count, plural, =0 {No part} one {# part} other {# parts}} on {pin}." }
            """);

        var text = localizer.Format(new Message("core.test.on",
            MessageArgument.Number("count", count), MessageArgument.Raw("pin", "a13")));

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData("wire", "Removed a wire.")]
    [InlineData("chip", "Removed a chip.")]
    [InlineData("resistor", "Removed a part.")]
    public void Select_picks_the_branch_named_by_the_argument_else_other(string kind, string expected)
    {
        var localizer = LocalizerWith("""
            { "core.test.removed": "Removed {kind, select, wire {a wire} chip {a chip} other {a part}}." }
            """);

        var text = localizer.Format(new Message("core.test.removed", MessageArgument.Raw("kind", kind)));

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData("en", 1_000_000, "1.00 MHz")]
    [InlineData("fr", 1_000_000, "1,00 MHz")]
    [InlineData("en", 4, "4.00 Hz")]
    [InlineData("en", 1_843_200, "1.84 MHz")]
    [InlineData("fr", 32_768, "32,77 kHz")]
    [InlineData("en", 0.0047, "4.70 mV")]
    public void A_number_with_a_unit_takes_an_SI_prefix_and_the_language_s_decimal_separator(
        string language, double value, string expected)
    {
        var unit = expected.EndsWith('V') ? Unit.Volt : Unit.Hertz;
        var localizer = LocalizerWith("""{ "core.test.value": "{value}" }""");
        localizer.Language = language;

        var text = localizer.Format(new Message("core.test.value", MessageArgument.Quantity("value", value, unit)));

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void A_whole_number_can_be_written_in_hexadecimal_with_at_least_so_many_digits_whatever_the_language(string language)
    {
        var localizer = LocalizerWith("""{ "core.test.fetch": "Fetch at ${address, hex, 4} of ${opcode, hex, 2}, {wide, hex, 2}." }""");
        localizer.Language = language;

        var text = localizer.Format(new Message("core.test.fetch",
            MessageArgument.Number("address", 0x8002), MessageArgument.Number("opcode", 0xEA), MessageArgument.Number("wide", 0x1FF)));

        Assert.Equal("Fetch at $8002 of $EA, 1FF.", text);
    }

    [Fact]
    public void A_hexadecimal_placeholder_with_no_number_or_no_digit_count_is_written_as_is()
    {
        var localizer = LocalizerWith("""{ "core.test.hex": "{id, hex, 4} {count, hex, many}" }""");

        var text = localizer.Format(new Message("core.test.hex", MessageArgument.Raw("id", "a13"), MessageArgument.Number("count", 3)));

        Assert.Equal("{id, hex, 4} {count, hex, many}", text);
    }

    [Theory]
    [InlineData("en", 'H', "'H'")]
    [InlineData("fr", 'H', "'H'")]
    [InlineData("en", ' ', "(space)")]
    [InlineData("fr", ' ', "(espace)")]
    [InlineData("en", '\n', "$0A")]
    public void A_character_is_written_between_quotes_a_space_by_its_name_and_a_control_code_in_hexadecimal(string language, char code, string expected)
    {
        var localizer = LocalizerWith(
            """{ "core.test.saw": "Saw {code, char}.", "core.format.character.space": "space" }""",
            """{ "core.format.character.space": "espace" }""");
        localizer.Language = language;

        Assert.Equal($"Saw {expected}.", localizer.Format(new Message("core.test.saw", MessageArgument.Number("code", code))));
    }

    [Fact]
    public void A_character_placeholder_with_no_whole_number_from_0_to_255_is_written_as_is()
    {
        var localizer = LocalizerWith("""{ "core.test.saw": "{a, char} {b, char} {c, char}" }""");

        var text = localizer.Format(new Message("core.test.saw",
            MessageArgument.Raw("a", "x"), MessageArgument.Number("b", 300), MessageArgument.Number("c", 65.5)));

        Assert.Equal("{a, char} {b, char} {c, char}", text);
    }
}
