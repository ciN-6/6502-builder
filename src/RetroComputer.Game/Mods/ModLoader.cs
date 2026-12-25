using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RetroComputer.Game.Validations;
using RetroComputer.Modding;

namespace RetroComputer.Game.Mods;

/// <summary>
/// Loads every mod of a folder, the core mod as any other: one folder per mod, holding <c>mod.json</c>, its
/// assembly and the class in it that <c>mod.json</c> names (its figure kinds, validations and named values), <c>parts/*.json</c>,
/// <c>techs/*.json</c> and <c>lang/</c> (read by the view). Mods load after
/// their dependencies, then by id; on a conflict the last loaded wins. A mod built against another major
/// version of the contract is refused, and so are the mods that depend on it (ADR-0006).
/// </summary>
/// <remarks>
/// Each mod's assembly is loaded in its own <see cref="System.Runtime.Loader.AssemblyLoadContext"/>, which
/// resolves the contract from the game's context, and is never unloaded. Files are read in the order of
/// their names.
/// </remarks>
public static class ModLoader
{
    /// <summary>The folder of a mod's parts.</summary>
    public const string PartsFolder = "parts";

    /// <summary>The folder of a mod's techs.</summary>
    public const string TechsFolder = "techs";

    /// <summary>Loads every mod of <paramref name="modsFolder"/>: each of its folders that holds a <c>mod.json</c>.</summary>
    /// <exception cref="ModLoadException">A file is invalid, two mods have the same id, dependencies make a cycle, or the tech tree is invalid.</exception>
    public static LoadedMods Load(string modsFolder)
    {
        ArgumentNullException.ThrowIfNull(modsFolder);

        var manifests = new SortedDictionary<string, ModManifest>(StringComparer.Ordinal);
        foreach (var folder in Directory.EnumerateDirectories(modsFolder).Order(StringComparer.Ordinal))
        {
            var file = Path.Combine(folder, ModManifest.FileName);
            if (!File.Exists(file)) continue;
            var manifest = ReadManifest(file);
            if (!manifests.TryAdd(manifest.Id, manifest))
                throw new ModLoadException(file, $"the mod id '{manifest.Id}' is already taken by {Path.Combine(manifests[manifest.Id].Folder, ModManifest.FileName)}.");
        }

        var refused = Refuse(manifests);
        var order = LoadOrder(manifests, refused);

        var parts = new PartRegistry();
        var partMods = new Dictionary<string, string>(StringComparer.Ordinal);
        var techs = new List<TechData>();
        var techIndex = new Dictionary<string, (int Index, string Mod)>(StringComparer.Ordinal);
        var conflicts = new List<ModConflict>();
        var assemblies = new Dictionary<string, Assembly>(StringComparer.Ordinal);
        var figureKinds = new SortedDictionary<string, (IFigureKind Kind, string Mod)>(StringComparer.Ordinal);
        var validations = new List<IValidation>();
        var validationIndex = new Dictionary<string, (int Index, string Mod)>(StringComparer.Ordinal);
        var values = new NamedValues();

        foreach (var mod in order)
        {
            var assembly = LoadAssembly(mod, assemblies);
            if (assembly is not null)
                assemblies[mod.Id] = assembly;

            if (mod.Class is not null)
            {
                var modClass = CreateModClass(mod, assembly);
                foreach (var kind in modClass.FigureKinds)
                {
                    if (figureKinds.TryGetValue(kind.Name, out var existing))
                        conflicts.Add(new ModConflict(ModContent.FigureKind, kind.Name, existing.Mod, mod.Id));
                    figureKinds[kind.Name] = (kind, mod.Id);
                }

                foreach (var validation in modClass.Validations)
                {
                    if (!validation.Id.StartsWith(mod.Id + ".", StringComparison.Ordinal))
                        throw new ModLoadException(Path.Combine(mod.Folder, ModManifest.FileName), $"the validation '{validation.Id}' of its class does not start with its id '{mod.Id}.'.");
                    if (validationIndex.TryGetValue(validation.Id, out var existing))
                    {
                        conflicts.Add(new ModConflict(ModContent.Validation, validation.Id, existing.Mod, mod.Id));
                        validations[existing.Index] = validation;
                        validationIndex[validation.Id] = (existing.Index, mod.Id);
                    }
                    else
                    {
                        validationIndex[validation.Id] = (validations.Count, mod.Id);
                        validations.Add(validation);
                    }
                }

                foreach (var value in modClass.Values)
                {
                    if (!value.Name.StartsWith(mod.Id + ".", StringComparison.Ordinal))
                        throw new ModLoadException(Path.Combine(mod.Folder, ModManifest.FileName), $"the named value '{value.Name}' of its class does not start with its id '{mod.Id}.'.");
                    values.Set(value);
                }
            }

            foreach (var file in DataFiles(mod, PartsFolder))
            {
                var (data, createChip) = ReadPart(file, assembly);
                if (partMods.TryGetValue(data.Id, out var overridden))
                    conflicts.Add(new ModConflict(ModContent.Part, data.Id, overridden, mod.Id));
                partMods[data.Id] = mod.Id;
                parts.Register(data, createChip);
            }

            foreach (var file in DataFiles(mod, TechsFolder))
            {
                var tech = ReadTech(file);
                if (techIndex.TryGetValue(tech.Id, out var existing))
                {
                    conflicts.Add(new ModConflict(ModContent.Tech, tech.Id, existing.Mod, mod.Id));
                    techs[existing.Index] = tech;
                    techIndex[tech.Id] = (existing.Index, mod.Id);
                }
                else
                {
                    techIndex[tech.Id] = (techs.Count, mod.Id);
                    techs.Add(tech);
                }
            }
        }

        var tree = new TechTree(techs, parts, validations);
        GameValues.Publish(parts, tree, values);
        return new LoadedMods(
            order,
            [.. refused.Values],
            conflicts,
            parts,
            tree,
            figureKinds.ToDictionary(pair => pair.Key, pair => pair.Value.Kind, StringComparer.Ordinal),
            values);
    }

    // ---- Which mods load, and in which order. ----

    /// <summary>The mods refused, by id: a contract they cannot run on, or a dependency missing or refused.</summary>
    private static SortedDictionary<string, RefusedMod> Refuse(SortedDictionary<string, ModManifest> manifests)
    {
        var refused = new SortedDictionary<string, RefusedMod>(StringComparer.Ordinal);
        foreach (var mod in manifests.Values)
        {
            if (!ContractVersion.Accepts(mod.Contract))
                refused[mod.Id] = new RefusedMod(mod, ModRefusal.ContractVersion);
        }

        bool changed;
        do
        {
            changed = false;
            foreach (var mod in manifests.Values)
            {
                if (refused.ContainsKey(mod.Id)) continue;
                foreach (var dependency in mod.Dependencies)
                {
                    RefusedMod? refusal =
                        !manifests.ContainsKey(dependency) ? new(mod, ModRefusal.MissingDependency, dependency)
                        : refused.ContainsKey(dependency) ? new(mod, ModRefusal.RefusedDependency, dependency)
                        : null;
                    if (refusal is null) continue;
                    refused[mod.Id] = refusal;
                    changed = true;
                    break;
                }
            }
        } while (changed);
        return refused;
    }

    /// <summary>The mods not refused, each after its dependencies, the lowest id first among those ready.</summary>
    private static List<ModManifest> LoadOrder(SortedDictionary<string, ModManifest> manifests, SortedDictionary<string, RefusedMod> refused)
    {
        var waiting = manifests.Values.Where(mod => !refused.ContainsKey(mod.Id)).ToList();
        var loaded = new HashSet<string>(StringComparer.Ordinal);
        var order = new List<ModManifest>(waiting.Count);
        while (waiting.Count > 0)
        {
            var next = waiting.FirstOrDefault(mod => mod.Dependencies.All(loaded.Contains))
                ?? throw new ModLoadException(
                    Path.Combine(waiting[0].Folder, ModManifest.FileName),
                    $"the dependencies of the mods {string.Join(", ", waiting.Select(mod => mod.Id))} make a cycle.");
            waiting.Remove(next);
            loaded.Add(next.Id);
            order.Add(next);
        }
        return order;
    }

    // ---- Files. ----

    private static IEnumerable<string> DataFiles(ModManifest mod, string folder)
    {
        var path = Path.Combine(mod.Folder, folder);
        return Directory.Exists(path)
            ? Directory.EnumerateFiles(path, "*.json").Order(StringComparer.Ordinal).ToList()
            : [];
    }

    private static T Read<T>(string file, JsonTypeInfo<T> type)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(file), type)
                ?? throw new ModLoadException(file, "the file holds null.");
        }
        catch (JsonException exception)
        {
            throw new ModLoadException(file, exception.Message, exception);
        }
    }

    private static ModManifest ReadManifest(string file)
    {
        var read = Read(file, ModFilesContext.Default.ManifestFile);
        return new ModManifest(
            read.Id,
            ParseVersion(file, read.Version, "version"),
            ParseVersion(file, read.Contract, "contract"),
            [.. read.Dependencies ?? []],
            read.Assembly,
            Path.GetDirectoryName(file)!,
            read.Class);
    }

    private static Version ParseVersion(string file, string text, string what) =>
        Version.TryParse(text, out var version) && version.Build >= 0 && version.Revision < 0
            ? version
            : throw new ModLoadException(file, $"the {what} '{text}' is not a version major.minor.patch.");

    private static Assembly? LoadAssembly(ModManifest mod, Dictionary<string, Assembly> loaded)
    {
        if (mod.Assembly is null) return null;

        var file = Path.Combine(mod.Folder, ModManifest.FileName);
        var path = Path.Combine(mod.Folder, mod.Assembly);
        if (!File.Exists(path))
            throw new ModLoadException(file, $"its assembly '{mod.Assembly}' is not in its folder.");

        var dependencies = mod.Dependencies.Where(loaded.ContainsKey).Select(id => loaded[id]).ToList();
        try
        {
            return new ModLoadContext(mod, dependencies).LoadFromAssemblyPath(Path.GetFullPath(path));
        }
        catch (Exception exception) when (exception is BadImageFormatException or FileLoadException)
        {
            throw new ModLoadException(file, $"its assembly '{mod.Assembly}' could not be loaded: {exception.Message}", exception);
        }
    }

    /// <summary>What a grade replaces: the list of its file or of its class, never both; <see langword="null"/> when neither gives one.</summary>
    private static List<T>? GradeItems<T>(string file, string gradeId, string what, List<T>? fromFile, IReadOnlyList<T>? fromClass) =>
        fromClass is null ? fromFile
        : fromFile is null ? [.. fromClass]
        : throw new ModLoadException(file, $"the {what} of its grade '{gradeId}' are both in the file and given by its class.");

    private static (PartData Data, Func<IChip>? CreateChip) ReadPart(string file, Assembly? assembly)
    {
        var read = Read(file, ModFilesContext.Default.PartFile);
        var partClass = read.Class is null ? null : CreatePartClass(file, read.Class, assembly);

        try
        {
            var holes = read.Holes?.Select(hole => new HoleData(hole.Name, hole.XMils, hole.YMils)).ToList();
            var groups = read.HoleGroups?.Select(group => HoleGroup(file, group)).ToList();
            if (partClass is not null)
            {
                if (partClass.Holes.Count > 0)
                    holes = holes is null ? [.. partClass.Holes] : throw new ModLoadException(file, "its holes are both in the file and given by its class.");
                if (partClass.HoleGroups.Count > 0)
                    groups = groups is null ? [.. partClass.HoleGroups] : throw new ModLoadException(file, "its hole groups are both in the file and given by its class.");
            }

            var pins = read.Pins ?? [];
            var data = new PartData(
                read.Id,
                read.NameKey,
                [.. pins.Select((pin, index) => new PinData(index + 1, pin.Name, ParseKind<PinKind>(file, pin.Kind, "pin kind")) { OutputOhms = pin.OutputOhms, EdgeNanoseconds = pin.EdgeNanoseconds, Edge = pin.Edge is { } edge ? new EdgeThresholds(edge.LowVolts, edge.HighVolts) : null })],
                Package(file, read.Package),
                MoneyOf(file, read.Price),
                read.Grades?.Select(grade => new GradeData(grade.Id, grade.NameKey, MoneyOf(file, grade.Price))
                {
                    Quantities = [.. (grade.Quantities ?? []).Select(quantity => new GradeQuantity(quantity.Id, quantity.Value, quantity.Unit))],
                    SelectorLimits = [.. (grade.SelectorLimits ?? []).Select(limit => new SelectorLimit(limit.Control, limit.Positions))],
                    Holes = GradeItems(
                        file, grade.Id, "holes", grade.Holes?.Select(hole => new HoleData(hole.Name, hole.XMils, hole.YMils)).ToList(), partClass?.HolesAt(grade.Id)),
                    HoleGroups = GradeItems(
                        file, grade.Id, "hole groups", grade.HoleGroups?.Select(group => HoleGroup(file, group)).ToList(), partClass?.HoleGroupsAt(grade.Id)),
                    Supply = Supply(grade.Supply),
                }).ToList(),
                read.Controls?.Select(control => new ControlData(
                    control.Id, control.NameKey, ParseKind<ControlKind>(file, control.Kind, "control kind"), control.Positions,
                    control.Bounds is { } bounds ? new PaintRectangle(bounds.X, bounds.Y, bounds.Width, bounds.Height) : null,
                    control.KnobPositions ?? 0, control.Initial ?? 0)).ToList(),
                read.VisualChannels?.Select(channel => new VisualChannelData(channel)).ToList(),
                read.Reading is null ? null : new ReadingLayout(
                    [.. read.Reading.Select(field => new ReadingField(field.Id, ParseKind<ReadingFieldKind>(file, field.Kind, "reading field kind"), field.Length))]),
                holes,
                groups,
                partClass?.Opcodes,
                partClass?.Drawing,
                read.Equipment,
                partClass?.Assembler,
                read.Contacts?.Select(contact => new ContactData(contact.Pins, contact.Control)).ToList(),
                read.Resistors?.Select(resistor => resistor.Pins.Count == 2
                    ? new ResistorData(resistor.Pins[0], resistor.Pins[1], resistor.Ohms) { MaxWatts = resistor.MaxWatts }
                    : throw new ModLoadException(file, $"a resistor joins two pins, not {resistor.Pins.Count}.")).ToList(),
                read.Content is null ? null : new ContentData(
                    read.Content.Size,
                    read.Content.Erased is >= 0 and <= 0xFF
                        ? (byte)read.Content.Erased
                        : throw new ModLoadException(file, $"an erased byte holds 0 to 255, not {read.Content.Erased}.")),
                read.Socket is null ? null : new SocketData(
                    read.Socket.Pins, ParseKind<DipWidth>(file, read.Socket.Width, "DIP width"), read.Socket.XMils, read.Socket.YMils),
                read.AnalogElements?.Select(element => AnalogElement(file, element) with { NameKey = element.NameKey, MaxAmperes = element.MaxAmperes }).ToList(),
                Supply(read.Supply),
                read.Probes?.Select(probe => new ProbeData(probe.Id, probe.NameKey, probe.Tip, probe.Ground)).ToList(),
                read.Decoupling is not { } decoupling ? null
                    : decoupling.Pins.Count == 2 ? new DecouplingData(decoupling.Pins[0], decoupling.Pins[1], decoupling.ReachMils)
                    : throw new ModLoadException(file, $"a capacitor has two pins, not {decoupling.Pins.Count}."));

            Func<IChip>? createChip = partClass?.CreateChip() is null ? null : () => partClass.CreateChip()!;
            return (data, createChip);
        }
        catch (ArgumentException exception)
        {
            throw new ModLoadException(file, exception.Message, exception);
        }
    }

    private static SupplyData? Supply(SupplyFile? supply) =>
        supply is null ? null : new SupplyData(supply.NameKey, supply.MaxAmperes, supply.ShortCircuitAmperes);

    private static IModClass CreateModClass(ModManifest mod, Assembly? assembly) =>
        Create<IModClass>(Path.Combine(mod.Folder, ModManifest.FileName), mod.Class!, assembly);

    private static IPartClass CreatePartClass(string file, string name, Assembly? assembly) => Create<IPartClass>(file, name, assembly);

    private static T Create<T>(string file, string name, Assembly? assembly) where T : class
    {
        if (assembly is null)
            throw new ModLoadException(file, $"its class '{name}' cannot be found: its mod has no assembly.");

        var type = assembly.GetType(name, throwOnError: false)
            ?? throw new ModLoadException(file, $"its class '{name}' is not in {assembly.GetName().Name}.");
        if (!typeof(T).IsAssignableFrom(type))
            throw new ModLoadException(file, $"its class '{name}' does not implement {typeof(T).Name} of the contract.");

        try
        {
            return (T)Activator.CreateInstance(type)!;
        }
        catch (Exception exception) when (exception is MissingMethodException or TargetInvocationException or MemberAccessException)
        {
            throw new ModLoadException(file, $"its class '{name}' could not be made: {exception.InnerException?.Message ?? exception.Message}", exception);
        }
    }

    private static AnalogElementData AnalogElement(string file, AnalogElementFile element) => element switch
    {
        { Kind: "source", Pins: [var pin], Siemens: { } siemens, Ohms: null, Volts: { } volts } => new SourceElementData(pin, siemens, volts),
        { Kind: "source" } => throw new ModLoadException(file, "a source element has one pin, its conductance (siemens) and its voltage (volts)."),
        { Kind: "one-way", Pins: [var anode, var cathode], Ohms: { } ohms, Siemens: null, Volts: { } threshold } => new OneWayElementData(anode, cathode, threshold, ohms),
        { Kind: "one-way" } => throw new ModLoadException(file, "a one-way element has two pins, anode then cathode, its threshold (volts) and its resistance (ohms)."),
        { Kind: "variable-resistor", Pins: [var first, var second], Control: { } control, OhmsAtFirstStop: { } atFirst, OhmsAtLastStop: { } atLast } =>
            new VariableResistorData(first, second, atFirst, atLast, control),
        { Kind: "variable-resistor" } => throw new ModLoadException(file, "a variable resistor has two pins, its knob (control) and its resistance at the knob's first and last stops (ohmsAtFirstStop, ohmsAtLastStop)."),
        _ => throw new ModLoadException(file, $"'{element.Kind}' is not an analog element: source, one-way or variable-resistor."),
    };

    private static HoleGroupData HoleGroup(string file, HoleGroupFile group) =>
        new(group.Holes) { Level = group.Level is null ? null : ParseKind<HoleLevel>(file, group.Level, "hole level") };

    private static Package Package(string file, PackageFile package)
    {
        int Pins() => package.Pins ?? throw new ModLoadException(file, $"a {package.Kind} package says how many pins it has.");

        return package.Kind switch
        {
            "dip" => new DipPackage(Pins(), ParseKind<DipWidth>(file, package.Width ?? "", "DIP width")) { Legs = package.Legs },
            "module" => new ModulePackage(Pins()),
            "board" => new BoardPackage(),
            "two-lead" => new TwoLeadPackage(package.MaxSpan),
            "pattern" => new PinPatternPackage(
                [.. (package.Offsets ?? throw new ModLoadException(file, "a pattern package lists where its pins stand (offsets).")).Select(offset => new PaintPoint(offset.XMils, offset.YMils))],
                package.Body is { } patternBody
                    ? new PaintRectangle(patternBody.X, patternBody.Y, patternBody.Width, patternBody.Height)
                    : throw new ModLoadException(file, "a pattern package says what its body covers (body).")),
            "wire" => package.Conductors is < 1
                ? throw new ModLoadException(file, "a wire package has at least one conductor (conductors).")
                : new WirePackage(package.Conductors ?? 1),
            "headers" => new HeaderPackage(
                package.WidthMils ?? throw new ModLoadException(file, "a headers package says how wide its board is (widthMils)."),
                package.HeightMils ?? throw new ModLoadException(file, "a headers package says how high its board is (heightMils)."),
                [.. (package.Headers ?? throw new ModLoadException(file, "a headers package lists its headers.")).Select(header =>
                    new PinHeader(header.XMils, header.YMils, ParseKind<HeaderDirection>(file, header.Direction, "header direction"), header.Pins))]),
            _ => throw new ModLoadException(file, $"'{package.Kind}' is not a package: dip, module, board, two-lead, pattern, wire or headers."),
        };
    }

    private static TechData ReadTech(string file)
    {
        var read = Read(file, ModFilesContext.Default.TechFile);
        var conditions = new List<UnlockCondition>();
        foreach (var condition in read.UnlockConditions ?? [])
            conditions.Add(new SucceededTech(condition.Succeeded));

        try
        {
            return new TechData(
                read.Id,
                read.NameKey,
                conditions,
                MoneyOf(file, read.Money),
                read.Panels,
                read.SimulationSpeedCeiling ?? 1,
                read.SuccessConditions?.Select(condition => new SuccessCondition(condition.Validation, condition.Metric, condition.Threshold, ParameterValues(file, condition))).ToList(),
                read.Hints,
                read.UnlockedParts?.Select(unlocked => new UnlockedPart(unlocked.Part, unlocked.Grade, ParseKind<SaleMoment>(file, unlocked.Sale, "sale moment"))).ToList(),
                read.PartsToPlace?.Select(part => new PartToPlace(part.Part, part.Count)).ToList(),
                read.ExpectedConnections is null ? null : ExpectedConnectionsOf(read.ExpectedConnections),
                file);
        }
        catch (ArgumentException exception)
        {
            throw new ModLoadException(file, exception.Message, exception);
        }
    }

    private static ExpectedConnections ExpectedConnectionsOf(ExpectedConnectionsFile read) => new(
        PinRef.Parse(read.Rails.Plus),
        PinRef.Parse(read.Rails.Minus),
        [.. read.Pins.Select(pin => new ExpectedPin(
            PinRef.Parse(pin.Pin),
            [.. pin.All.Select(link => new ExpectedLink([.. link.To.Select(ConnectionTarget.Parse)], link.Through))]))]);

    /// <summary>The values a success condition gives its validation's parameters: its other members, each a text.</summary>
    private static ValidationValues ParameterValues(string file, SuccessConditionFile condition)
    {
        if (condition.Parameters is not { Count: > 0 } parameters)
            return ValidationValues.None;
        var values = new List<KeyValuePair<string, string>>(parameters.Count);
        foreach (var (name, value) in parameters)
        {
            if (value.ValueKind != JsonValueKind.String)
                throw new ModLoadException(file, $"the parameter '{name}' of a success condition on '{condition.Validation}' is a text.");
            values.Add(new(name, value.GetString()!));
        }
        return new ValidationValues(values);
    }

    /// <summary>An amount in the game's currency, such as <c>8.00</c>, exact to the cent.</summary>
    private static Money MoneyOf(string file, decimal amount)
    {
        var cents = amount * 100;
        return cents == decimal.Truncate(cents)
            ? new Money((long)cents)
            : throw new ModLoadException(file, $"the amount {amount} is not a whole number of cents.");
    }

    /// <summary>An enum value written in kebab case in the files: <c>push-pull</c> for <see cref="PinKind.PushPull"/>.</summary>
    private static T ParseKind<T>(string file, string text, string what) where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (KebabCase(value.ToString()) == text) return value;
        }
        throw new ModLoadException(file, $"'{text}' is not a {what}: {string.Join(", ", Enum.GetValues<T>().Select(value => KebabCase(value.ToString())))}.");
    }

    private static string KebabCase(string name) =>
        string.Concat(name.Select((c, i) => char.IsUpper(c) ? (i > 0 ? "-" : "") + char.ToLowerInvariant(c) : c.ToString()));
}
