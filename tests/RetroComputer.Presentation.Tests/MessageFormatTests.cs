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
}
