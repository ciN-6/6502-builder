using System.Globalization;
using System.Text.Json.Nodes;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Persistence;

/// <summary>
/// The per-user folder the game keeps its files in, written <c>&lt;data&gt;/</c>: one folder per career under
/// <c>saves/</c>, holding <c>career.json</c> and one file per workbench under <c>workbenches/</c>, and
/// <c>settings.json</c> beside them. The view only supplies where it is; every file is written atomically
/// (<see cref="AtomicFile"/>) and versioned (<see cref="VersionedFile"/>).
/// </summary>
/// <remarks>
/// A career is saved powered off (ADR-0005): what the player placed and owns, never what only lives while the
/// power is on. Not thread-safe: the logic thread alone saves and loads careers; listing them from another
/// thread only reads, and never sees a file half written.
/// </remarks>
public sealed class DataFolder
{
    /// <summary>The mode written in <c>career.json</c> for a career.</summary>
    public const string CareerMode = "career";

    /// <summary>The id of the main build's workbench, the name of its file.</summary>
    public const string MainWorkbenchId = "main";

    private const string CareerPrefix = "career-";

    /// <param name="path">The folder; made when the first file is written.</param>
    /// <param name="schemas">The schemas of the files; the game's own unless a test passes others.</param>
    public DataFolder(string path, SaveSchemas? schemas = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        Path = path;
        Schemas = schemas ?? SaveSchemas.Current;
    }

    /// <summary>The folder.</summary>
    public string Path { get; }

    /// <summary>The schemas of the files it reads and writes.</summary>
    public SaveSchemas Schemas { get; }

    /// <summary>Where the careers are, one folder each.</summary>
    public string SavesFolder => System.IO.Path.Combine(Path, "saves");

    /// <summary>The settings' file.</summary>
    public string SettingsFile => System.IO.Path.Combine(Path, "settings.json");

    /// <summary>A career's <c>career.json</c>.</summary>
    public string CareerFile(string careerId) => System.IO.Path.Combine(CareerFolder(careerId), "career.json");

    /// <summary>The file of a career's workbench.</summary>
    public string WorkbenchFile(string careerId, string workbenchId) =>
        System.IO.Path.Combine(CareerFolder(careerId), "workbenches", workbenchId + ".json");

    private string CareerFolder(string careerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(careerId);
        if (careerId.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || careerId is "." or "..")
            throw new ArgumentException($"A career's id names a folder: '{careerId}'.", nameof(careerId));
        return System.IO.Path.Combine(SavesFolder, careerId);
    }

    // ---- Careers. ----

    /// <summary>The careers saved, the most recently saved first; those this game cannot open are listed too, last.</summary>
    public IReadOnlyList<SavedCareer> ListCareers()
    {
        if (!Directory.Exists(SavesFolder)) return [];

        var careers = new List<SavedCareer>();
        foreach (var folder in Directory.EnumerateDirectories(SavesFolder))
        {
            var id = System.IO.Path.GetFileName(folder);
            var file = CareerFile(id);
            if (!File.Exists(file) && !File.Exists(file + AtomicFile.BackupSuffix)) continue;
            careers.Add(Describe(id, file));
        }
        return [.. careers
            .OrderBy(career => career.Status != SavedCareerStatus.Ready)
            .ThenByDescending(career => career.SavedAt)
            .ThenBy(career => career.Id, StringComparer.Ordinal)];
    }

    private SavedCareer Describe(string id, string file)
    {
        foreach (var candidate in (ReadOnlySpan<string>)[file, file + AtomicFile.BackupSuffix])
        {
            var version = VersionedFile.VersionOf(candidate);
            if (version is null) continue;
            if (version > Schemas.Career.Version)
                return new SavedCareer(id, File.GetLastWriteTimeUtc(candidate), SavedCareerStatus.Newer);
            try
            {
                var savedAt = JsonNode.Parse(File.ReadAllBytes(candidate))?["savedAt"]?.GetValue<DateTimeOffset>();
                return new SavedCareer(id, savedAt ?? File.GetLastWriteTimeUtc(candidate), SavedCareerStatus.Ready);
            }
            catch (Exception exception) when (exception is System.Text.Json.JsonException or FormatException or InvalidOperationException)
            {
                return new SavedCareer(id, File.GetLastWriteTimeUtc(candidate), SavedCareerStatus.Ready);
            }
        }
        return new SavedCareer(id, File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTimeOffset.MinValue, SavedCareerStatus.Unreadable);
    }

    /// <summary>An id for a new career, not yet taken by any folder: <c>career-1</c>, <c>career-2</c>…</summary>
    public string NewCareerId()
    {
        var highest = 0;
        if (Directory.Exists(SavesFolder))
        {
            foreach (var folder in Directory.EnumerateDirectories(SavesFolder))
            {
                var name = System.IO.Path.GetFileName(folder);
                if (name.StartsWith(CareerPrefix, StringComparison.Ordinal)
                    && int.TryParse(name.AsSpan(CareerPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                {
                    highest = Math.Max(highest, number);
                }
            }
        }

        var next = highest + 1;
        while (Directory.Exists(CareerFolder(CareerPrefix + next.ToString(CultureInfo.InvariantCulture))))
            next++;
        return CareerPrefix + next.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Saves a career, powered off: its workbenches first, then <c>career.json</c>. Each file is written
    /// atomically, the previous one kept as <c>.bak</c>.
    /// </summary>
    /// <param name="careerId">The career's id, the name of its folder.</param>
    /// <param name="career">The career, read on the thread that owns it.</param>
    /// <param name="registry">The parts the game knows, every part placed among them: their shapes are saved.</param>
    /// <param name="savedAt">When it is saved, to list the most recent first.</param>
    /// <exception cref="SaveRefusedException">A file there is newer than the game: it is left as it is.</exception>
    /// <exception cref="IOException">The disk refused the write.</exception>
    public void SaveCareer(string careerId, Career career, PartRegistry registry, DateTimeOffset savedAt)
    {
        ArgumentNullException.ThrowIfNull(career);
        ArgumentNullException.ThrowIfNull(registry);

        VersionedFile.Write(
            WorkbenchFile(careerId, MainWorkbenchId), ToFile(career.MainWorkbench, registry), Schemas.Workbench, SaveFilesContext.Default.WorkbenchFile);

        var file = new CareerFile
        {
            Mode = CareerMode,
            SavedAt = savedAt,
            Money = career.Money.Cents,
            Inventory = [.. career.Inventory.Copies.Select(copies =>
                new InventoryCopiesFile { Part = copies.Key.PartId, Grade = copies.Key.Grade, Count = copies.Value })],
            UnlockedTechs = [.. career.UnlockedTechs],
            Records = RecordsFile(career),
            Drawers = career.DrawerLayout is { } layout
                ? [.. layout.Drawers.Select(drawer => new DrawerFile
                {
                    Side = drawer.Side,
                    Groups = [.. drawer.Groups.Select(group => new TabGroupFile
                    {
                        Panels = [.. group.Panels],
                        ActivePanel = group.ActivePanel,
                        Share = group.Share,
                    })],
                    IsOpen = drawer.IsOpen,
                    Size = drawer.Size,
                })]
                : null,
            ClosedPanels = career.DrawerLayout is { ClosedPanels.Count: > 0 } closed ? [.. closed.ClosedPanels] : null,
            InstructionPanel = career.InstructionPanel is { } panel
                ? new InstructionPanelFile
                {
                    ShownTech = panel.ShownTech,
                    NewTechs = panel.NewTechs.Count > 0 ? [.. panel.NewTechs] : null,
                    OpenSections = panel.OpenSections is { Count: > 0 } open
                        ? open.ToDictionary(pair => pair.Key, pair => pair.Value.ToList(), StringComparer.Ordinal)
                        : null,
                }
                : null,
            OpcodeSheetPanel = career.OpcodeSheetPanel is { } opcodeSheet
                ? new OpcodeSheetPanelFile { Processor = opcodeSheet.Processor, Mode = opcodeSheet.Mode }
                : null,
            Editor = career.Editor.IsErased ? null : Convert.ToBase64String(career.Editor.Bytes),
            EditorSource = career.EditorSource.Length > 0 ? career.EditorSource : null,
            EditorOutOfDate = career.IsEditorOutOfDate ? true : null,
            Workbenches = [MainWorkbenchId],
        };
        VersionedFile.Write(CareerFile(careerId), file, Schemas.Career, SaveFilesContext.Default.CareerFile);
    }

    private static SortedDictionary<string, TechRecordsFile>? RecordsFile(Career career)
    {
        var records = new SortedDictionary<string, TechRecordsFile>(StringComparer.Ordinal);
        foreach (var (techId, kept) in career.RecordsByTech())
            records[techId] = TechRecordsFile.Of(kept);
        return records.Count > 0 ? records : null;
    }

    /// <summary>
    /// Loads a career with every workbench switched off. A part the game no longer knows as it was placed, its
    /// part unknown or its shape changed, refuses the whole career until ghost parts can stand in for it.
    /// </summary>
    /// <param name="careerId">The career's id, the name of its folder.</param>
    /// <param name="registry">The parts the game knows.</param>
    /// <exception cref="SaveRefusedException">A file is newer than the game, cannot be read, or holds a part the game does not know as placed.</exception>
    public Career LoadCareer(string careerId, PartRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var path = CareerFile(careerId);
        var file = VersionedFile.Read(path, Schemas.Career, SaveFilesContext.Default.CareerFile)
            ?? throw new SaveRefusedException(RejectionKeys.NoSuchCareer, [EventArgument.Raw("career", careerId)], path);
        if (file.Mode != CareerMode)
            throw Unreadable(path);

        var career = new Career(new Money(file.Money));
        try
        {
            foreach (var copies in file.Inventory ?? [])
            {
                // A copy without a grade comes from a file older than grades per copy, or from one older than the implicit standard grade.
                var grade = copies.Grade
                    ?? (registry.TryGet(copies.Part, out var part) ? part.Data.LowestGrade.Id : null);
                career.Inventory.Add(copies.Part, grade, copies.Count);
            }
            foreach (var tech in file.UnlockedTechs ?? [])
                career.RestoreUnlocked(tech);
            foreach (var (techId, kept) in file.Records ?? [])
                kept.RestoreTo(career, techId);
        }
        catch (ArgumentException exception)
        {
            throw Unreadable(path, exception);
        }

        if (file.Drawers is { } drawers)
        {
            career.DrawerLayout = new DrawerLayout([.. drawers.Select(drawer =>
                new DrawerState(
                    drawer.Side,
                    [.. (drawer.Groups ?? []).Select(group => new TabGroupState([.. group.Panels ?? []], group.ActivePanel, group.Share))],
                    drawer.IsOpen,
                    drawer.Size))])
            {
                ClosedPanels = [.. file.ClosedPanels ?? []],
            };
        }

        if (file.InstructionPanel is { } panel)
            career.InstructionPanel = new InstructionPanelState(
                panel.ShownTech, [.. panel.NewTechs ?? []],
                panel.OpenSections?.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<int>)pair.Value, StringComparer.Ordinal));


        if (file.OpcodeSheetPanel is { } opcodeSheetPanel)
            career.OpcodeSheetPanel = new OpcodeSheetPanelState(opcodeSheetPanel.Processor, opcodeSheetPanel.Mode);

        if (file.Editor is { } editor)
            career.Editor.Write(0, EditorImageOf(editor, path));
        career.RestoreEditorSource(file.EditorSource ?? "", file.EditorOutOfDate ?? false);

        var workbenchPath = WorkbenchFile(careerId, MainWorkbenchId);
        var workbench = VersionedFile.Read(workbenchPath, Schemas.Workbench, SaveFilesContext.Default.WorkbenchFile);
        if (workbench is not null)
            Restore(career.MainWorkbench, workbench, registry, workbenchPath);
        return career;
    }

    private static WorkbenchFile ToFile(Workbench workbench, PartRegistry registry)
    {
        var build = workbench.Build;
        return new WorkbenchFile
        {
            LastSeed = workbench.LastSeed,
            Parts = [.. build.Parts.Select(part => new PlacedPartFile
            {
                Id = part.Id,
                Part = part.PartId,
                Grade = part.Grade,
                Shape = ShapeOf(part.PartId, part.Grade),
                X = part.Position.XMils,
                Y = part.Position.YMils,
                Pins = part.PlantedPins.Count > 0
                    ? [.. part.PlantedPins.Select(pin => new PlantedPinFile { Pin = pin.Pin, Holder = pin.HolderId, Hole = pin.Hole })]
                    : null,
                Orientation = part.Orientation == Orientation.None ? null : (int)part.Orientation,
                Socket = part.Socket,
                Content = build.Content(part.Id) is { IsEmpty: false } content ? Convert.ToBase64String(content.Span) : null,
                Source = build.Source(part.Id)?.Text,
                SourceOutOfDate = build.Source(part.Id) is { IsOutOfDate: true } ? true : null,
                Burnt = build.IsBurnt(part.Id) ? [.. build.BurntElements(part.Id)] : null,
                Damage = build.IsDamaged(part.Id) ? build.DamageStep(part.Id) : null,
                Name = part.Name,
            })],
            Wires = [.. build.Wires.Select(wire => new PlacedWireFile
            {
                Id = wire.Id,
                Part = wire.PartId,
                Grade = wire.Grade,
                Shape = ShapeOf(wire.PartId, wire.Grade),
                From = ToFile(wire.From),
                To = ToFile(wire.To),
                Bends = wire.Bends.Count > 0 ? [.. wire.Bends.Select(bend => new PointFile { X = bend.XMils, Y = bend.YMils, Corner = bend.Corner })] : null,
            })],
            Controls = [.. build.Controls
                .OrderBy(control => control.Key.PartId)
                .ThenBy(control => control.Key.ControlId, StringComparer.Ordinal)
                .Select(control => new ControlValueFile { Part = control.Key.PartId, Control = control.Key.ControlId, Value = control.Value })],
        };

        string ShapeOf(string partId, string? grade) =>
            registry.TryGet(partId, out var registered)
                ? ShapeFingerprint.Of(registered.Data, grade)
                : throw new InvalidOperationException($"The part '{partId}' is in the build but not in the registry.");
    }

    private static WireEndFile ToFile(WireEnd end) => new()
    {
        Plugs = [.. end.Plugs.Select(ToFile)],
        Orientation = end.Orientation == Orientation.None ? null : (int)end.Orientation,
    };

    private static CircuitPointFile ToFile(CircuitPoint point) =>
        point.Hole is not null
            ? new CircuitPointFile { Part = point.PartId, Hole = point.Hole }
            : new CircuitPointFile { Part = point.PartId, Pin = point.Pin };

    private static void Restore(Workbench workbench, WorkbenchFile file, PartRegistry registry, string path)
    {
        var build = workbench.Build;
        workbench.LastSeed = file.LastSeed;
        try
        {
            foreach (var part in file.Parts ?? [])
            {
                var data = Known(part.Part, part.Grade, part.Shape, registry, path);
                var pins = (part.Pins ?? []).Select(pin => new PlantedPin(pin.Pin, pin.Holder, pin.Hole)).ToList();
                foreach (var pin in pins)
                {
                    if (pin.Pin < 1 || pin.Pin > data.Pins.Count || pin.HolderId == part.Id)
                        throw Unreadable(path);
                }
                if (part.Socket is not null && (pins.Count > 0 || data.Content is null))
                    throw Unreadable(path);
                if (part.Orientation is { } degrees && !Orientations.IsDefined(degrees))
                    throw Unreadable(path);
                build.Add(new PlacedPart(part.Id, part.Part, part.Grade, new WorkbenchPoint(part.X, part.Y), pins, part.Socket,
                    (Orientation)(part.Orientation ?? 0), PartNames.Normalize(part.Name)));
                foreach (var element in part.Burnt ?? [])
                {
                    // One the part's data no longer has is kept: its mod changed it, the part is burnt out all the same.
                    if (element < 0)
                        throw Unreadable(path);
                    build.Burn(part.Id, element);
                }
                if (part.Damage is { } damage)
                {
                    if (damage is < 1 or > ChipDamage.Steps)
                        throw Unreadable(path);
                    build.Damage(part.Id, damage);
                }
                if (part.Content is not null)
                    build.SetContent(part.Id, ContentOf(part.Content, data, path));
                if (part.Source is not null)
                {
                    if (data.Content is null)
                        throw Unreadable(path);
                    build.SetSource(part.Id, new ChipSource(part.Source, part.SourceOutOfDate ?? false));
                }
            }
            // Parts are saved by id, and a part may be planted in a holder placed after it: holes are checked once all are in.
            foreach (var pin in build.Parts.SelectMany(part => part.PlantedPins))
            {
                if (!HasHole(build, registry, pin.HolderId, pin.Hole))
                    throw Unreadable(path);
            }
            // A socket may hold a chip saved before it: each holds one chip at most, which fits it.
            var sockets = new HashSet<int>();
            foreach (var part in build.Parts)
            {
                if (part.Socket is not { } holder)
                    continue;
                if (!build.TryGetPart(holder, out var programmer) || !registry.TryGet(programmer.PartId, out var registered)
                    || registered.Data.Socket is not { } socket || !registry.TryGet(part.PartId, out var chip)
                    || !socket.Fits(chip.Data) || !sockets.Add(holder))
                    throw Unreadable(path);
            }
            foreach (var wire in file.Wires ?? [])
            {
                Known(wire.Part, wire.Grade, wire.Shape, registry, path);
                var from = ToEnd(wire.From, build, registry, path);
                var to = ToEnd(wire.To, build, registry, path);
                var conductors = registry.TryGet(wire.Part, out var wirePart) && wirePart.Data.Package is WirePackage cable ? cable.Conductors : 1;
                if (from.Plugs.Count != conductors || to.Plugs.Count != conductors)
                    throw Unreadable(path);
                var bends = (wire.Bends ?? []).Select(bend => new WorkbenchPoint(bend.X, bend.Y, bend.Corner)).ToList();
                if (build.HasId(wire.Id))
                    throw Unreadable(path);
                build.Add(new PlacedWire(wire.Id, wire.Part, wire.Grade, from, to, bends));
            }
            foreach (var control in file.Controls ?? [])
            {
                if (!build.TryGetPart(control.Part, out _))
                    throw Unreadable(path);
                build.SetControl(control.Part, control.Control, control.Value);
            }
        }
        catch (ArgumentException exception)
        {
            // Two parts with one id, or two pins in one hole.
            throw Unreadable(path, exception);
        }
    }

    /// <summary>The Editor's saved image, if it is base 64 and exactly as big as an image.</summary>
    private static byte[] EditorImageOf(string saved, string path)
    {
        try
        {
            var bytes = Convert.FromBase64String(saved);
            return bytes.Length == EditorImage.Size ? bytes : throw Unreadable(path);
        }
        catch (FormatException exception)
        {
            throw Unreadable(path, exception);
        }
    }

    /// <summary>A chip's saved bytes, if they are base 64 and as many as its part's content holds.</summary>
    private static byte[] ContentOf(string saved, PartData data, string path)
    {
        try
        {
            var bytes = Convert.FromBase64String(saved);
            return data.Content is { } content && bytes.Length == content.Size ? bytes : throw Unreadable(path);
        }
        catch (FormatException exception)
        {
            throw Unreadable(path, exception);
        }
    }

    /// <summary>The data of a placed part, if the game still knows it as it was placed.</summary>
    private static PartData Known(string partId, string? grade, string shape, PartRegistry registry, string path)
    {
        if (!registry.TryGet(partId, out var registered))
            throw new SaveRefusedException(RejectionKeys.SaveUnknownPart, [EventArgument.Raw("part", partId)], path);
        if (ShapeFingerprint.Of(registered.Data, grade) != shape || (grade is not null && !registered.HasGrade(grade)))
            throw new SaveRefusedException(RejectionKeys.SaveChangedPart, [EventArgument.Key("part", registered.Data.NameKey)], path);
        return registered.Data;
    }

    private static bool HasHole(Build build, PartRegistry registry, int holderId, string hole) =>
        build.TryGetPart(holderId, out var holder) && registry.TryGet(holder.PartId, out var registered) && registered.HasHole(hole, holder.Grade);

    private static WireEnd ToEnd(WireEndFile end, Build build, PartRegistry registry, string path)
    {
        if (end.Plugs is not { Count: > 0 } || (end.Orientation is { } degrees && !Orientations.IsDefined(degrees)))
            throw Unreadable(path);
        var plugs = end.Plugs.Select(plug => ToPoint(plug, build, registry, path)).ToList();
        // An end is one holder's holes, or one part's pins.
        if (plugs.Any(plug => plug.PartId != plugs[0].PartId || (plug.Hole is null) != (plugs[0].Hole is null)))
            throw Unreadable(path);
        return new WireEnd(plugs, (Orientation)(end.Orientation ?? 0));
    }

    private static CircuitPoint ToPoint(CircuitPointFile point, Build build, PartRegistry registry, string path)
    {
        if (point.Hole is not null && point.Pin is null && HasHole(build, registry, point.Part, point.Hole))
            return CircuitPoint.AtHole(point.Part, point.Hole);
        if (point.Hole is null && point.Pin is { } pin && build.TryGetPart(point.Part, out var part)
            && registry.TryGet(part.PartId, out var registered) && pin >= 1 && pin <= registered.Data.Pins.Count)
            return CircuitPoint.AtPin(point.Part, pin);
        throw Unreadable(path);
    }

    private static SaveRefusedException Unreadable(string path, Exception? inner = null) =>
        new(RejectionKeys.SaveUnreadable, [EventArgument.Raw("file", System.IO.Path.GetFileName(path))], path, inner);

    // ---- Settings. ----

    /// <summary>
    /// The player's settings, or the defaults when there are none yet, or when the file cannot be read or is
    /// newer than the game, in which case it is never written over.
    /// </summary>
    public GameSettings LoadSettings()
    {
        SettingsFile? file;
        try
        {
            file = VersionedFile.Read(SettingsFile, Schemas.Settings, SaveFilesContext.Default.SettingsFile);
        }
        catch (SaveRefusedException)
        {
            return GameSettings.Default;
        }
        if (file is null) return GameSettings.Default;

        var interval = Math.Clamp(
            file.SaveIntervalMinutes ?? GameSettings.Default.SaveIntervalMinutes,
            GameSettings.MinimumSaveIntervalMinutes, GameSettings.MaximumSaveIntervalMinutes);
        var zooms = (file.PanelZooms ?? []).ToDictionary(
            zoom => zoom.Key,
            zoom => Math.Clamp(zoom.Value, GameSettings.MinimumZoomPercent, GameSettings.MaximumZoomPercent),
            StringComparer.Ordinal);
        return new GameSettings(string.IsNullOrWhiteSpace(file.Language) ? GameSettings.Default.Language : file.Language, interval, zooms, file.Palette, file.Display);
    }

    /// <summary>Saves the player's settings, unless the file there is newer than the game.</summary>
    /// <returns>Whether they were written.</returns>
    public bool SaveSettings(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            VersionedFile.Write(
                SettingsFile,
                new SettingsFile
                {
                    Language = settings.Language,
                    SaveIntervalMinutes = settings.SaveIntervalMinutes,
                    PanelZooms = settings.PanelZooms.Count == 0 ? null : new Dictionary<string, int>(settings.PanelZooms, StringComparer.Ordinal),
                    Palette = settings.Palette,
                    Display = settings.Display,
                },
                Schemas.Settings,
                SaveFilesContext.Default.SettingsFile);
            return true;
        }
        catch (SaveRefusedException)
        {
            return false;
        }
    }
}

/// <summary>A career found in the data folder, for the main menu.</summary>
/// <param name="Id">Its id, the name of its folder.</param>
/// <param name="SavedAt">When it was last saved.</param>
/// <param name="Status">Whether this game can open it.</param>
public sealed record SavedCareer(string Id, DateTimeOffset SavedAt, SavedCareerStatus Status);

/// <summary>Whether a saved career can be opened.</summary>
public enum SavedCareerStatus
{
    /// <summary>It can be opened.</summary>
    Ready,

    /// <summary>A newer version of the game saved it: it is refused, and never written over.</summary>
    Newer,

    /// <summary>Its file cannot be read.</summary>
    Unreadable,
}
