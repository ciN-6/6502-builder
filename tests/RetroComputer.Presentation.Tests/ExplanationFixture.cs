using RetroComputer.Game;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Tests;

/// <summary>What the explanation tests read against: the core processor and breadboard, core's figure kinds, a few named values.</summary>
internal static class ExplanationFixture
{
    public const string FileName = "core/lang/en/techs/core.test.md";

    public static Localizer Localizer()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """{ "core.ui.money": "$ {amount}", "core.part.w65c02s": "W65C02S microprocessor" }""");
        localizer.AddTable("fr", """{ "core.ui.money": "{amount} $", "core.part.w65c02s": "microprocesseur W65C02S" }""");
        return localizer;
    }

    public static NamedValues Values()
    {
        var values = new NamedValues();
        values.Set(NamedValue.Money("core.w65c02s.price", new Money(800)));
        values.Set(NamedValue.Key("core.w65c02s.name", "core.part.w65c02s"));
        values.Set(NamedValue.Number("test.wires", 60));
        values.Set(NamedValue.Number("test.one", 1));
        values.Set(NamedValue.Quantity("test.clock", 500, "Hz", decimals: 0));
        values.Set(NamedValue.Raw("test.marking", "W65C02S6TPG-14"));
        return values;
    }

    public static PartRegistry Parts()
    {
        var parts = new PartRegistry();
        parts.Register(W65C02S.Data);
        parts.Register(Breadboard.Data);
        return parts;
    }

    public static ExplanationContext Context(Localizer? localizer = null, NamedValues? values = null) =>
        new(Parts(), new CoreMod().FigureKinds.ToDictionary(kind => kind.Name), values ?? Values(), localizer ?? Localizer());

    public static ExplanationReading Read(string markdown, string language = "en", Localizer? localizer = null) =>
        ExplanationReader.Read(markdown, FileName, language, Context(localizer));

    /// <summary>The document of <paramref name="markdown"/>, which must have no error.</summary>
    public static IReadOnlyList<ExplanationBlock> Blocks(string markdown, string language = "en", Localizer? localizer = null)
    {
        var reading = Read(markdown, language, localizer);
        Assert.Empty(reading.Errors);
        return reading.Document!.Blocks;
    }

    /// <summary>The inlines of the single paragraph of <paramref name="markdown"/>.</summary>
    public static IReadOnlyList<ExplanationInline> Inlines(string markdown, string language = "en", Localizer? localizer = null) =>
        Assert.IsType<Paragraph>(Assert.Single(Blocks(markdown, language, localizer))).Inlines;

    /// <summary>The text of a paragraph's inlines, values put in, references and emphasis flattened.</summary>
    public static string Text(IReadOnlyList<ExplanationInline> inlines) => string.Concat(inlines.Select(inline => inline switch
    {
        PlainText text => text.Text,
        InlineCode code => "`" + code.Code + "`",
        Emphasis emphasis => Text(emphasis.Inlines),
        Reference reference => Text(reference.Inlines),
        LineBreak => "\n",
        _ => "?",
    }));
}
