namespace RetroComputer.Modding;

/// <summary>
/// The data of a part: what it is called, its pins, its package, its grades and price, the controls the
/// player sets, what it shows and, for an instrument, the layout of its reading. The class that simulates
/// it is an <see cref="IChip"/>, given apart.
/// </summary>
/// <remarks>
/// Pin names and silkscreen markings are never translated; the part's name is a key, <see cref="NameKey"/>.
/// The data is checked when it is built: an invalid part never exists.
/// </remarks>
public sealed class PartData
{
    /// <param name="id">The id, prefixed with the mod's id and a dot: <c>core.w65c02s</c>.</param>
    /// <param name="nameKey">The key of the part's translated name.</param>
    /// <param name="pins">The pins, numbered from 1 in order.</param>
    /// <param name="package">The package, with as many pins as the part.</param>
    /// <param name="price">The price of the part's implicit standard grade; a declared grade has its own.</param>
    /// <param name="grades">
    /// The grades, ids unique within the part. A part that declares none has a single implicit one,
    /// <see cref="StandardGradeId"/>, at its price.
    /// </param>
    /// <param name="controls">The controls the player sets, ids unique within the part; none by default.</param>
    /// <param name="visualChannels">What the part shows, ids unique within the part; none by default.</param>
    /// <param name="reading">The layout of an instrument's reading; none by default.</param>
    /// <param name="holes">The holes other parts plug into, names unique within the part; none by default.</param>
    /// <param name="holeGroups">The holes joined by metal, each hole in one group at most; none by default.</param>
    /// <param name="opcodes">For a processor, its opcode table, which the assembler shares; none by default.</param>
    /// <param name="assembler">For a processor, the assembler of its programs; none by default.</param>
    /// <param name="drawing">What the part draws over its package; none by default, and the package alone is drawn.</param>
    /// <param name="contacts">Its pins joined by metal inside it, always or while a control is on; none by default.</param>
    /// <param name="resistors">The resistors between its pins; none by default.</param>
    /// <param name="content">
    /// For a chip with non-volatile memory, such as an EEPROM, how much it holds and what an erased one holds; none by
    /// default.
    /// </param>
    /// <param name="socket">For a programmer, the socket that holds a programmable chip apart from the circuit; none by default.</param>
    /// <param name="analogElements">Its analog elements, which make the nets of their pins analog; none by default.</param>
    /// <param name="supply">What it is when it is a supply, such as a power module; none by default (<see cref="SupplyData"/>).</param>
    /// <param name="isEquipment">
    /// Whether it is equipment, such as an instrument: bought once at a grade and kept, placed at the grade the career
    /// owns. A part used up in a build, the default, is paid for at its grade each time.
    /// </param>
    /// <param name="probes">
    /// For an instrument, its probes, ids unique within the part, each with two passive pins of its own, its tip and its
    /// ground; none by default.
    /// </param>
    /// <param name="decoupling">What makes it a decoupling capacitor, on two passive pins; none by default.</param>
    /// <exception cref="ArgumentException">The data breaks one of the rules above.</exception>
    public PartData(
        string id,
        string nameKey,
        IReadOnlyList<PinData> pins,
        Package package,
        Money price,
        IReadOnlyList<GradeData>? grades = null,
        IReadOnlyList<ControlData>? controls = null,
        IReadOnlyList<VisualChannelData>? visualChannels = null,
        ReadingLayout? reading = null,
        IReadOnlyList<HoleData>? holes = null,
        IReadOnlyList<HoleGroupData>? holeGroups = null,
        OpcodeTable? opcodes = null,
        IPartDrawing? drawing = null,
        bool isEquipment = false,
        IAssembler? assembler = null,
        IReadOnlyList<ContactData>? contacts = null,
        IReadOnlyList<ResistorData>? resistors = null,
        ContentData? content = null,
        SocketData? socket = null,
        IReadOnlyList<AnalogElementData>? analogElements = null,
        SupplyData? supply = null,
        IReadOnlyList<ProbeData>? probes = null,
        DecouplingData? decoupling = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        ArgumentNullException.ThrowIfNull(pins);
        ArgumentNullException.ThrowIfNull(package);

        var dot = id.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot == id.Length - 1 || id.Any(char.IsWhiteSpace))
            throw new ArgumentException($"A part id is the mod's id, a dot and a name, with no space: '{id}'.", nameof(id));

        for (var i = 0; i < pins.Count; i++)
        {
            if (pins[i].Number != i + 1)
                throw new ArgumentException($"Pins of '{id}' are numbered from 1 in order: pin {pins[i].Number} is at position {i + 1}.", nameof(pins));
        }

        if (package.PinCount != pins.Count)
            throw new ArgumentException($"The package of '{id}' has {package.PinCount} pins, the part {pins.Count}.", nameof(package));

        foreach (var pin in pins)
        {
            if (!(pin.EdgeNanoseconds >= 0) || !double.IsFinite(pin.EdgeNanoseconds))
                throw new ArgumentException($"The edges of the pin {pin.Number} of '{id}' last {pin.EdgeNanoseconds} ns: 0 or more, and finite.", nameof(pins));
            if (pin.Edge is { } edge && !(edge.LowVolts >= 0 && edge.HighVolts > edge.LowVolts && double.IsFinite(edge.HighVolts)))
                throw new ArgumentException($"The pin {pin.Number} of '{id}' reads 0 up to {edge.LowVolts} V and 1 from {edge.HighVolts} V: 0 or more, the second above the first.", nameof(pins));
            if (package is DipPackage dip && !dip.HasLeg(pin.Number) && pin.Kind != PinKind.NotConnected)
                throw new ArgumentException($"The pin {pin.Number} of '{id}' has no leg, so it is not connected.", nameof(pins));
        }

        HasImplicitGrade = grades is not { Count: > 0 };
        grades = HasImplicitGrade ? [new GradeData(StandardGradeId, StandardGradeNameKey, price)] : grades!;
        controls ??= [];
        visualChannels ??= [];
        RequireUniqueIds(id, grades.Select(grade => grade.Id), "grade", nameof(grades));
        RequireUniqueIds(id, controls.Select(control => control.Id), "control", nameof(controls));
        RequireUniqueIds(id, visualChannels.Select(channel => channel.Id), "visual channel", nameof(visualChannels));
        RequireGradesWithinControls(id, grades, controls);
        RequireGradesFromLowest(id, grades);

        contacts ??= [];
        resistors ??= [];
        RequireLinksOfKnownPins(id, pins.Count, contacts, resistors, controls);
        analogElements ??= [];
        RequireAnalogDataWithinPins(id, pins, analogElements, controls);

        probes ??= [];
        RequireProbesOfTheirOwnPassivePins(id, pins, probes);

        if (decoupling is { } capacitor && !(capacitor.FirstPin != capacitor.SecondPin && IsPassive(pins, capacitor.FirstPin)
            && IsPassive(pins, capacitor.SecondPin) && capacitor.ReachMils > 0))
            throw new ArgumentException($"The capacitor '{id}' takes two passive pins of its own and reaches farther than 0.", nameof(decoupling));

        holes ??= [];
        holeGroups ??= [];
        RequireUniqueIds(id, holes.Select(hole => hole.Name), "hole", nameof(holes));
        RequireHoleGroupsOfKnownHoles(id, holes, holeGroups);
        foreach (var grade in grades)
        {
            if (grade.Holes is null && grade.HoleGroups is null) continue;
            var gradeHoles = grade.Holes ?? holes;
            RequireUniqueIds(id, gradeHoles.Select(hole => hole.Name), $"hole of the grade '{grade.Id}'", "grades");
            RequireHoleGroupsOfKnownHoles(id, gradeHoles, grade.HoleGroups ?? holeGroups, $" at the grade '{grade.Id}'");
        }

        Id = id;
        NameKey = nameKey;
        Pins = [.. pins];
        Package = package;
        Price = price;
        Grades = [.. grades];
        Controls = [.. controls];
        VisualChannels = [.. visualChannels];
        Reading = reading;
        Holes = [.. holes];
        HoleGroups = [.. holeGroups];
        Opcodes = opcodes;
        Drawing = drawing;
        IsEquipment = isEquipment;
        Assembler = assembler;
        Contacts = [.. contacts];
        Resistors = [.. resistors];
        Content = content;
        Socket = socket;
        Supply = supply;
        Probes = [.. probes];
        Decoupling = decoupling;
        AnalogElements = [.. analogElements];
    }

    /// <summary>
    /// Its probes, such as an oscilloscope's: leads whose two ends the player plants in holes, each a pin of the part. A part
    /// with probes is moved without them, and no wire goes onto their pins.
    /// </summary>
    public IReadOnlyList<ProbeData> Probes { get; }

    /// <summary>What makes it a decoupling capacitor, which protects the chips near it from their ground bounce; <see langword="null"/> for a part that is none.</summary>
    public DecouplingData? Decoupling { get; }

    /// <summary>Whether a pin, by its number from 1, is an end of one of its probes.</summary>
    public bool IsProbePin(int pin)
    {
        foreach (var probe in Probes)
        {
            if (probe.TipPin == pin || probe.GroundPin == pin) return true;
        }
        return false;
    }

    /// <summary>The id of the single grade a part that declares none has.</summary>
    public const string StandardGradeId = "standard";

    /// <summary>The key of the translated name of the implicit standard grade.</summary>
    public const string StandardGradeNameKey = "core.grade.standard";

    /// <summary>The id, prefixed with the mod's id: <c>core.w65c02s</c>.</summary>
    public string Id { get; }

    /// <summary>The id of the mod the part comes from: what comes before the first dot of <see cref="Id"/>.</summary>
    public string ModId => Id[..Id.IndexOf('.', StringComparison.Ordinal)];

    /// <summary>The key of the part's translated name.</summary>
    public string NameKey { get; }

    /// <summary>The pins; pin <c>n</c> is at index <c>n − 1</c>.</summary>
    public IReadOnlyList<PinData> Pins { get; }

    /// <summary>The package.</summary>
    public Package Package { get; }

    /// <summary>Whether a pin, by its number from 1, has a leg: every pin, but those a DIP lacks (<see cref="DipPackage.Legs"/>).</summary>
    public bool HasLeg(int pin) => Package is not DipPackage dip || dip.HasLeg(pin);

    /// <summary>The price of the part's first grade.</summary>
    public Money Price { get; }

    /// <summary>The grades, each with its price; at least one, the lowest first: none dearer than the one after it.</summary>
    public IReadOnlyList<GradeData> Grades { get; }

    /// <summary>The lowest grade: the first.</summary>
    public GradeData LowestGrade => Grades[0];

    /// <summary>Whether the part declares no grade, so that its only grade is the implicit standard one.</summary>
    public bool HasImplicitGrade { get; }

    /// <summary>The controls the player sets.</summary>
    public IReadOnlyList<ControlData> Controls { get; }

    /// <summary>What the part shows, such as an LED's brightness.</summary>
    public IReadOnlyList<VisualChannelData> VisualChannels { get; }

    /// <summary>The layout of an instrument's reading, or <see langword="null"/> for a part that has none.</summary>
    public ReadingLayout? Reading { get; }

    /// <summary>The holes other parts plug into, such as a breadboard's; empty for most parts.</summary>
    public IReadOnlyList<HoleData> Holes { get; }

    /// <summary>The holes joined by metal, such as a breadboard's strips and rails.</summary>
    public IReadOnlyList<HoleGroupData> HoleGroups { get; }

    /// <summary>
    /// For a processor, its opcode table, which the assembler shares; <see langword="null"/> for a part
    /// that runs no program.
    /// </summary>
    public OpcodeTable? Opcodes { get; }

    /// <summary>
    /// For a processor, the assembler of its programs, which the editor runs on the assembly the player
    /// writes for it; <see langword="null"/> for a part that runs no program.
    /// </summary>
    public IAssembler? Assembler { get; }

    /// <summary>
    /// What the part draws over its package, run by the view; <see langword="null"/> for a part whose
    /// package, declared above, is all there is to draw.
    /// </summary>
    public IPartDrawing? Drawing { get; }

    /// <summary>
    /// Whether it is equipment, such as an instrument: bought once at a grade and kept, placed at the grade the
    /// career owns. Otherwise it is used up in a build and paid for at its grade each time.
    /// </summary>
    public bool IsEquipment { get; }

    /// <summary>
    /// Its pins joined by metal inside it, such as a push-button's paired legs and, while it is pressed, its contact:
    /// pins a contact joins are on one net.
    /// </summary>
    public IReadOnlyList<ContactData> Contacts { get; }

    /// <summary>The resistors between its pins, each joining two nets without merging them.</summary>
    public IReadOnlyList<ResistorData> Resistors { get; }

    /// <summary>
    /// Its analog elements, such as an LED's: a voltage behind a conductance on a pin (<see cref="SourceElementData"/>)
    /// a one-way element between two (<see cref="OneWayElementData"/>) or a resistance a knob sets
    /// (<see cref="VariableResistorData"/>). The nets of their pins are analog.
    /// </summary>
    public IReadOnlyList<AnalogElementData> AnalogElements { get; }

    /// <summary>
    /// How many elements it has that may burn out: its analog elements, then its resistors. An element's number, from 0, is
    /// its index in <see cref="AnalogElements"/>, or, for a resistor, their count plus its index in <see cref="Resistors"/>.
    /// </summary>
    public int ElementCount => AnalogElements.Count + Resistors.Count;

    /// <summary>The most current an element stands, in amperes, by its number (<see cref="ElementCount"/>); <see langword="null"/> for one that never burns out.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such element.</exception>
    public double? MaxAmperes(int element)
    {
        if ((uint)element >= (uint)ElementCount)
            throw new ArgumentOutOfRangeException(nameof(element), element, $"'{Id}' has {ElementCount} elements.");
        return element < AnalogElements.Count ? AnalogElements[element].MaxAmperes : Resistors[element - AnalogElements.Count].MaxAmperes;
    }

    /// <summary>
    /// For a chip with non-volatile memory, how much it holds and what an erased one holds; <see langword="null"/> for
    /// a part with none. Its bytes are part of the build: they go with the chip, survive power-off and are saved, and
    /// its chip reads them through <see cref="IChipContext.Content"/>.
    /// </summary>
    public ContentData? Content { get; }

    /// <summary>
    /// For a programmer, the socket that holds one programmable chip apart from the circuit; <see langword="null"/> for a
    /// part with none.
    /// </summary>
    public SocketData? Socket { get; }

    /// <summary>
    /// What the part is when it is a supply (<see cref="SupplyData"/>): one that holds nets at a level, shorts when another
    /// supply holds one at the other, and burns out. <see langword="null"/>, the default, for a part that is none; a grade may
    /// be one when the part is not (<see cref="GradeData.Supply"/>, <see cref="SupplyAt"/>).
    /// </summary>
    public SupplyData? Supply { get; }

    /// <summary>The grade with this id, or <see langword="null"/>.</summary>
    public GradeData? Grade(string? id)
    {
        foreach (var grade in Grades)
        {
            if (grade.Id == id) return grade;
        }
        return null;
    }

    /// <summary>
    /// Whether this is the part's implicit standard grade, the only one of a part that declares none: it is the part
    /// itself, with nothing to tell it apart by. A declared grade called <see cref="StandardGradeId"/> that bears the part's
    /// own name key counts as one too.
    /// </summary>
    public bool IsImplicitGrade(string? id) =>
        id is (null or StandardGradeId) && (HasImplicitGrade || Grade(StandardGradeId)?.NameKey == NameKey);

    /// <summary>
    /// The holes of a copy of the part at a grade: the grade's own when it replaces them
    /// (<see cref="GradeData.Holes"/>), otherwise the part's.
    /// </summary>
    public IReadOnlyList<HoleData> HolesAt(string? gradeId) => Grade(gradeId)?.Holes ?? Holes;

    /// <summary>
    /// The hole groups of a copy of the part at a grade: the grade's own when it replaces them
    /// (<see cref="GradeData.HoleGroups"/>), otherwise the part's.
    /// </summary>
    public IReadOnlyList<HoleGroupData> HoleGroupsAt(string? gradeId) => Grade(gradeId)?.HoleGroups ?? HoleGroups;

    /// <summary>
    /// Whether the part is a supply, and which: what a copy of the part at a grade is, the grade's own
    /// (<see cref="GradeData.Supply"/>) or otherwise the part's (<see cref="Supply"/>); <see langword="null"/> for one that is none.
    /// </summary>
    public SupplyData? SupplyAt(string? gradeId) => Grade(gradeId)?.Supply ?? Supply;

    /// <summary>The key of the translated name of a copy of the part at a grade: the grade's, or the part's own for its implicit grade.</summary>
    public string NameKeyAt(string? gradeId) => !IsImplicitGrade(gradeId) && Grade(gradeId) is { } grade ? grade.NameKey : NameKey;

    /// <summary>The index of the control with this id, in the order the part declares them, or −1.</summary>
    public int ControlIndex(string id)
    {
        for (var i = 0; i < Controls.Count; i++)
        {
            if (Controls[i].Id == id) return i;
        }
        return -1;
    }

    private static bool IsPassive(IReadOnlyList<PinData> pins, int pin) => pin >= 1 && pin <= pins.Count && pins[pin - 1].Kind == PinKind.Passive;

    private static void RequireGradesFromLowest(string partId, IReadOnlyList<GradeData> grades)
    {
        for (var i = 1; i < grades.Count; i++)
        {
            if (grades[i].Price.Cents < grades[i - 1].Price.Cents)
                throw new ArgumentException(
                    $"The grades of '{partId}' go from the lowest to the highest, so none costs less than the one before it: '{grades[i].Id}' costs less than '{grades[i - 1].Id}'.",
                    nameof(grades));
        }
    }

    private static void RequireGradesWithinControls(string partId, IReadOnlyList<GradeData> grades, IReadOnlyList<ControlData> controls)
    {
        foreach (var grade in grades)
        {
            RequireUniqueIds(partId, grade.Quantities.Select(quantity => quantity.Id), $"quantity of the grade '{grade.Id}'", "grades");
            RequireUniqueIds(partId, grade.SelectorLimits.Select(limit => limit.ControlId), $"selector limit of the grade '{grade.Id}'", "grades");
            foreach (var limit in grade.SelectorLimits)
            {
                var control = controls.FirstOrDefault(each => each.Id == limit.ControlId);
                if (control is not { Kind: ControlKind.Selector })
                    throw new ArgumentException($"The grade '{grade.Id}' of '{partId}' limits '{limit.ControlId}', which is not a selector of the part.", "grades");
                if (limit.Positions < 1 || limit.Positions > control.PositionKeys.Count)
                    throw new ArgumentException(
                        $"The grade '{grade.Id}' of '{partId}' opens {limit.Positions} positions of '{limit.ControlId}', which has {control.PositionKeys.Count}.", "grades");
            }
        }
    }

    private static void RequireLinksOfKnownPins(
        string partId, int pinCount, IReadOnlyList<ContactData> contacts, IReadOnlyList<ResistorData> resistors, IReadOnlyList<ControlData> controls)
    {
        void RequirePin(int pin, string what)
        {
            if (pin < 1 || pin > pinCount)
                throw new ArgumentException($"{what} of '{partId}' names the pin {pin}, which it does not have.", what == "A contact" ? "contacts" : "resistors");
        }

        foreach (var contact in contacts)
        {
            foreach (var pin in contact.Pins)
                RequirePin(pin, "A contact");
            if (contact.ControlId is { } controlId
                && controls.FirstOrDefault(control => control.Id == controlId) is not { Kind: ControlKind.Switch or ControlKind.PushButton })
                throw new ArgumentException($"A contact of '{partId}' follows '{controlId}', which is not a switch or a push-button of the part.", "contacts");
        }

        foreach (var resistor in resistors)
        {
            RequirePin(resistor.FirstPin, "A resistor");
            RequirePin(resistor.SecondPin, "A resistor");
        }
    }

    private static void RequireProbesOfTheirOwnPassivePins(string partId, IReadOnlyList<PinData> pins, IReadOnlyList<ProbeData> probes)
    {
        RequireUniqueIds(partId, probes.Select(probe => probe.Id), "probe", nameof(probes));
        var taken = new HashSet<int>();
        foreach (var probe in probes)
        {
            foreach (var pin in (ReadOnlySpan<int>)[probe.TipPin, probe.GroundPin])
            {
                if (pin < 1 || pin > pins.Count || pins[pin - 1].Kind != PinKind.Passive || !taken.Add(pin))
                    throw new ArgumentException($"The probe '{probe.Id}' of '{partId}' takes the pin {pin}: each end is a passive pin of its own.", nameof(probes));
            }
        }
    }

    private static void RequireAnalogDataWithinPins(
        string partId, IReadOnlyList<PinData> pins, IReadOnlyList<AnalogElementData> elements, IReadOnlyList<ControlData> controls)
    {
        foreach (var pin in pins)
        {
            if (!(pin.OutputOhms >= 0) || !double.IsFinite(pin.OutputOhms))
                throw new ArgumentException($"The pin {pin.Number} of '{partId}' has an internal resistance of {pin.OutputOhms}: it is 0 ohms or more, and finite.", nameof(pins));
        }
        foreach (var element in elements)
        {
            foreach (var pin in element.Pins)
            {
                if (pin < 1 || pin > pins.Count)
                    throw new ArgumentException($"An analog element of '{partId}' names the pin {pin}, which it does not have.", "analogElements");
            }
            if (element is VariableResistorData variable && controls.FirstOrDefault(control => control.Id == variable.ControlId) is not { Kind: ControlKind.Knob })
                throw new ArgumentException($"A variable resistor of '{partId}' follows '{variable.ControlId}', which is not a knob of the part.", "analogElements");
        }
    }

    private static void RequireHoleGroupsOfKnownHoles(
        string partId, IReadOnlyList<HoleData> holes, IReadOnlyList<HoleGroupData> groups, string where = "")
    {
        var known = holes.Select(hole => hole.Name).ToHashSet(StringComparer.Ordinal);
        var grouped = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            foreach (var hole in group.Holes)
            {
                if (!known.Contains(hole))
                    throw new ArgumentException($"A hole group of '{partId}'{where} names the hole '{hole}', which it does not have.", "holeGroups");
                if (!grouped.Add(hole))
                    throw new ArgumentException($"The hole '{hole}' of '{partId}'{where} is in two hole groups.", "holeGroups");
            }
        }
    }

    private static void RequireUniqueIds(string partId, IEnumerable<string> ids, string what, string parameter)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (!seen.Add(id))
                throw new ArgumentException($"Two {what}s of '{partId}' have the id '{id}'.", parameter);
        }
    }
}

/// <summary>A pin of a part.</summary>
/// <param name="Number">Its number, from 1, as on the datasheet.</param>
/// <param name="Name">Its name, as on the datasheet, never translated; several pins may share one (GND, NC).</param>
/// <param name="Kind">What it does electrically.</param>
public sealed record PinData(int Number, string Name, PinKind Kind)
{
    /// <summary>
    /// For an output, its internal resistance, in ohms, which only counts in volts (<see cref="AnalogNets"/>): loaded, a
    /// strong output's voltage gives way, yet digital inputs still read it as a clean 0 or 1. 0, the default, for a perfect
    /// one that no load moves, such as a supply's.
    /// </summary>
    public double OutputOhms { get; init; }

    /// <summary>
    /// For an output, how long one of its edges lasts, rising or falling, in nanoseconds: what a part that shows the signal or
    /// works out what a long wire does to it reads. 0, the default, when the part says nothing of it. The levels and the
    /// times of the simulation do not change with it.
    /// </summary>
    public double EdgeNanoseconds { get; init; }

    /// <summary>
    /// For an input that acts on an edge, such as a clock, the voltages it crosses; <see langword="null"/>, the default, for a
    /// pin that does not. Only such a pin takes a false pulse (<see cref="IChip.OnFalsePulse"/>).
    /// </summary>
    public EdgeThresholds? Edge { get; init; }
}

/// <summary>What a pin does electrically.</summary>
public enum PinKind
{
    /// <summary>A logic input.</summary>
    Input,

    /// <summary>A logic input with hysteresis.</summary>
    SchmittInput,

    /// <summary>An output that always drives 0 or 1.</summary>
    PushPull,

    /// <summary>An output that drives 0, 1 or releases the net.</summary>
    TriState,

    /// <summary>An output that drives 0 or releases the net.</summary>
    OpenDrain,

    /// <summary>An input and a tri-state output on the same pin.</summary>
    Bidirectional,

    /// <summary>A positive supply pin: the part is powered while it is at 1 and its ground pins at 0.</summary>
    Power,

    /// <summary>Not connected inside the part.</summary>
    NotConnected,

    /// <summary>A pin that takes a voltage: its net is analog, and its chip reads it with <see cref="IChipContext.Voltage"/>.</summary>
    Analog,

    /// <summary>A ground supply pin: the part is powered while it is at 0 and its power pins at 1.</summary>
    Ground,

    /// <summary>
    /// A lead of a part that drives nothing by itself, such as a resistor's or a push-button's: what joins it to the
    /// part's other pins is in the part's data (<see cref="PartData.Contacts"/>, <see cref="PartData.Resistors"/>).
    /// </summary>
    Passive,
}

/// <summary>
/// A grade of a part: a better or worse version of it, at its own price, with the quantities that set it
/// apart (a clock module's highest frequency) and how far it lets the player turn the part's selectors.
/// </summary>
/// <param name="Id">Its id, unique within the part.</param>
/// <param name="NameKey">The key of its translated name.</param>
/// <param name="Price">The price of the part at this grade.</param>
public sealed record GradeData(string Id, string NameKey, Money Price)
{
    /// <summary>
    /// What sets it apart, as quantities with a unit, ids unique within the grade; the game publishes each as the
    /// named value <c>&lt;part&gt;.grade.&lt;grade&gt;.&lt;id&gt;</c>. None by default.
    /// </summary>
    public IReadOnlyList<GradeQuantity> Quantities { get; init; } = [];

    /// <summary>
    /// For the part's selectors this grade does not open whole, how many of their first positions it opens. A
    /// selector not listed opens all its positions. None by default.
    /// </summary>
    public IReadOnlyList<SelectorLimit> SelectorLimits { get; init; } = [];

    /// <summary>
    /// The holes of the part at this grade, replacing the part's own (<see cref="PartData.Holes"/>), names unique
    /// within the grade; <see langword="null"/>, the default, for a grade that keeps the part's. Read them through
    /// <see cref="PartData.HolesAt"/>.
    /// </summary>
    public IReadOnlyList<HoleData>? Holes { get; init; }

    /// <summary>
    /// The hole groups of the part at this grade, replacing the part's own (<see cref="PartData.HoleGroups"/>), of
    /// the holes the grade has; <see langword="null"/>, the default, for a grade that keeps the part's. Read them
    /// through <see cref="PartData.HoleGroupsAt"/>.
    /// </summary>
    public IReadOnlyList<HoleGroupData>? HoleGroups { get; init; }

    /// <summary>
    /// What the part is at this grade when it is a supply the part is not at its other grades, such as a powered breadboard
    /// (<see cref="PartData.Supply"/>); <see langword="null"/>, the default, for a grade that keeps the part's. Read it through
    /// <see cref="PartData.SupplyAt"/>.
    /// </summary>
    public SupplyData? Supply { get; init; }

    /// <summary>The quantity with this id, or <see langword="null"/>.</summary>
    public GradeQuantity? Quantity(string id)
    {
        for (var i = 0; i < Quantities.Count; i++)
        {
            if (Quantities[i].Id == id) return Quantities[i];
        }
        return null;
    }

    /// <summary>
    /// How many of the first positions of a selector this grade opens: its limit, or <paramref name="positions"/>,
    /// all of them, when it has none. Allocates nothing.
    /// </summary>
    /// <param name="controlId">The selector's id.</param>
    /// <param name="positions">How many positions the selector has.</param>
    public int OpenPositions(string controlId, int positions)
    {
        // Indexed, not foreach: a chip may call it on the simulation loop, where an enumerator would allocate.
        for (var i = 0; i < SelectorLimits.Count; i++)
        {
            if (SelectorLimits[i].ControlId == controlId) return Math.Min(SelectorLimits[i].Positions, positions);
        }
        return positions;
    }
}

/// <summary>A quantity that sets a grade apart, such as a clock module's highest frequency.</summary>
/// <param name="Id">Its id, unique within the grade: <c>frequency</c>.</param>
/// <param name="Value">Its value, in the unit.</param>
/// <param name="Unit">The unit's symbol, never translated: <c>Hz</c>.</param>
public sealed record GradeQuantity(string Id, double Value, string Unit);

/// <summary>How many of a selector's first positions a grade opens.</summary>
/// <param name="ControlId">The selector's id.</param>
/// <param name="Positions">How many of its first positions are open, at least 1.</param>
public sealed record SelectorLimit(string ControlId, int Positions);

/// <summary>
/// The non-volatile memory of a chip, such as an EEPROM's: its bytes are part of the build, not of the powered-on
/// state, so they go with the chip, survive power-off and are saved.
/// </summary>
public sealed record ContentData
{
    /// <param name="size">How many bytes it holds, at least 1.</param>
    /// <param name="erased">What each byte of an erased chip holds, as a new one from the inventory: <c>$FF</c> for an EEPROM.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is not positive.</exception>
    public ContentData(int size, byte erased = 0xFF)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        Size = size;
        Erased = erased;
    }

    /// <summary>How many bytes it holds.</summary>
    public int Size { get; }

    /// <summary>What each byte of an erased chip holds.</summary>
    public byte Erased { get; }

    /// <summary>The bytes of an erased chip, as a new one from the inventory holds them.</summary>
    public byte[] NewErased()
    {
        var bytes = new byte[Size];
        Array.Fill(bytes, Erased);
        return bytes;
    }
}

/// <summary>What a part shows that changes as it runs, such as an LED's brightness.</summary>
/// <param name="Id">Its id, unique within the part.</param>
public sealed record VisualChannelData(string Id);
