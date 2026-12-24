using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// What the game generates for a part's Datasheet from its data, whatever its mod wrote: its name, its pinout (the figure the
/// explanations draw), its pins with their direction, its price and, for a part with grades, what sets them apart. Texts are
/// formatted for the player's language when it is made; the pins' names are never translated.
/// </summary>
/// <param name="PartId">The part's id: <c>core.w65c02s</c>.</param>
/// <param name="Name">Its name.</param>
/// <param name="Price">The price of its lowest grade, written for the language.</param>
/// <param name="Pinout">The pinout figure, as a document of one figure; <see langword="null"/> for a part that has none (not a DIP part, or no mod declares the kind).</param>
/// <param name="Pins">Its pins that have a leg, in the order of their numbers.</param>
/// <param name="Grades">Its grades, from the lowest; empty for a part with only the standard one.</param>
public sealed record DatasheetGenerated(
    string PartId, string Name, string Price, ExplanationDocument? Pinout, IReadOnlyList<DatasheetPin> Pins, IReadOnlyList<DatasheetGrade> Grades)
{
    /// <summary>The key of the text of a pin's direction.</summary>
    public static string DirectionKey(PinKind kind) => kind switch
    {
        PinKind.Input => "core.ui.datasheet.direction.input",
        PinKind.SchmittInput => "core.ui.datasheet.direction.schmitt-input",
        PinKind.PushPull => "core.ui.datasheet.direction.output",
        PinKind.TriState => "core.ui.datasheet.direction.tri-state",
        PinKind.OpenDrain => "core.ui.datasheet.direction.open-drain",
        PinKind.Bidirectional => "core.ui.datasheet.direction.bidirectional",
        PinKind.Power => "core.ui.datasheet.direction.power",
        PinKind.NotConnected => "core.ui.datasheet.direction.not-connected",
        PinKind.Analog => "core.ui.datasheet.direction.analog",
        PinKind.Ground => "core.ui.datasheet.direction.ground",
        _ => "core.ui.datasheet.direction.passive",
    };

    /// <summary>The key of a grade quantity's label: the mod of the part says what its quantities are called, <c>core.quantity.frequency</c>.</summary>
    public static string QuantityKey(PartData part, GradeQuantity quantity) => $"{part.ModId}.quantity.{quantity.Id}";

    /// <summary>Generates the datasheet of <paramref name="part"/>, in the context's language.</summary>
    public static DatasheetGenerated Of(PartData part, ExplanationContext context)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(context);
        var localizer = context.Localizer;
        var pins = part.Pins
            .Where(pin => part.HasLeg(pin.Number))
            .OrderBy(pin => pin.Number)
            .Select(pin => new DatasheetPin(pin.Number, pin.Name, pin.Kind, localizer[DirectionKey(pin.Kind)]))
            .ToList();
        var grades = part.Grades.Count > 1 || part.Grades.Any(grade => grade.Quantities.Count > 0 || grade.SelectorLimits.Count > 0)
            ? part.Grades.Select(grade => Grade(part, grade, localizer)).ToList()
            : [];
        return new DatasheetGenerated(
            part.Id, localizer[part.NameKey], localizer.FormatMoney(part.LowestGrade.Price), PinoutOf(part, context), pins, grades);
    }

    private static ExplanationDocument? PinoutOf(PartData part, ExplanationContext context)
    {
        if (!context.FigureKinds.TryGetValue(DatasheetViewModel.PinoutKind, out var kind))
            return null;
        try
        {
            return new ExplanationDocument([new Figure(kind.Name, part.Id, kind.Read(part.Id, context.FindPart))]);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static DatasheetGrade Grade(PartData part, GradeData grade, Localizer localizer)
    {
        var differences = new List<string>();
        foreach (var quantity in grade.Quantities)
        {
            var decimals = quantity.Value % 1 == 0 ? 0 : 2;
            differences.Add($"{Labelled(QuantityKey(part, quantity), quantity.Id, localizer)}: "
                + localizer.FormatQuantity(quantity.Value, new Unit(quantity.Unit), decimals));
        }
        foreach (var limit in grade.SelectorLimits)
        {
            var control = part.Controls.FirstOrDefault(each => each.Id == limit.ControlId);
            differences.Add(localizer.Format(new Message(
                "core.ui.datasheet.selector-limit",
                control is null ? MessageArgument.Raw("control", limit.ControlId) : MessageArgument.Key("control", control.NameKey),
                MessageArgument.Number("positions", limit.Positions, 0))));
        }
        return new DatasheetGrade(grade.Id, localizer[grade.NameKey], localizer.FormatMoney(grade.Price), differences);
    }

    private static string Labelled(string key, string fallback, Localizer localizer)
    {
        var text = localizer[key];
        return text == key ? fallback : text;
    }
}

/// <summary>A pin of the generated datasheet.</summary>
/// <param name="Number">Its number, from 1.</param>
/// <param name="Name">Its name, never translated.</param>
/// <param name="Kind">What it does electrically.</param>
/// <param name="Direction">What it does, in words, in the player's language: input, output, bidirectional, power…</param>
public sealed record DatasheetPin(int Number, string Name, PinKind Kind, string Direction);

/// <summary>A grade of the generated datasheet.</summary>
/// <param name="Id">The grade's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Price">Its price, written for the language.</param>
/// <param name="Differences">What sets it apart, a line each: its quantities, then the selectors it opens only in part.</param>
public sealed record DatasheetGrade(string Id, string Name, string Price, IReadOnlyList<string> Differences);
