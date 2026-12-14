using RetroComputer.Game.Mods;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Explanations;

/// <summary>
/// The explanations of every tech, one Markdown file per tech and per language,
/// <c>&lt;mod&gt;/lang/&lt;language&gt;/techs/&lt;tech-id&gt;.md</c> (Docs/architecture.md, "A tech's explanation").
/// They follow the rules of keys: read mod by mod in load order, the last mod loaded wins a file for the
/// same tech and language, and a language with no explanation for a tech falls back to English.
/// </summary>
/// <remarks>
/// Every file is read once when the mods load to find its errors, kept for the mod list; a mod with an
/// invalid file still loads. A document is read again each time it is asked for: when it is shown, when
/// the language changes and when a named value changes (see <see cref="TechExplanation"/>).
/// </remarks>
public sealed class TechExplanations
{
    /// <summary>The folder of a language's explanations, under <c>lang/&lt;language&gt;/</c>.</summary>
    public const string Folder = "techs";

    /// <summary>The extension of an explanation file.</summary>
    public const string Extension = ".md";

    private readonly Dictionary<(string Language, string TechId), ExplanationFile> _files = [];
    private readonly HashSet<string> _techs;

    private TechExplanations(ExplanationContext context, IReadOnlyList<string> techs)
    {
        Context = context;
        Techs = techs;
        _techs = new HashSet<string>(techs, StringComparer.Ordinal);
    }

    /// <summary>The ids of the techs of the mods loaded, in the tree's order.</summary>
    public IReadOnlyList<string> Techs { get; }

    /// <summary>What the explanations are read against.</summary>
    public ExplanationContext Context { get; }

    /// <summary>The errors of every file that cannot be read, by mod, for the mod list.</summary>
    public IReadOnlyList<ModExplanationError> Errors { get; private set; } = [];

    /// <summary>Every language some explanation is written in, in order.</summary>
    public IReadOnlyList<string> Languages =>
        [.. _files.Keys.Select(key => key.Language).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>Finds the explanations of the mods loaded, in their load order, and reads each one for its errors.</summary>
    public static TechExplanations Load(LoadedMods mods, Localizer localizer)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var explanations = new TechExplanations(ExplanationContext.Of(mods, localizer), [.. mods.Techs.Techs.Select(tech => tech.Id)]);
        var errors = new List<ModExplanationError>();
        foreach (var mod in mods.Mods)
        {
            foreach (var file in explanations.AddMod(mod))
            {
                foreach (var error in explanations.ErrorsOf(file))
                    errors.Add(new ModExplanationError(mod.Id, error));
            }
        }

        explanations.Errors = errors;
        return explanations;
    }

    /// <summary>The techs with no explanation written in <paramref name="language"/>, before any fallback, in order.</summary>
    public IReadOnlyList<string> Missing(string language) =>
        [.. _techs.Where(tech => !_files.ContainsKey((language, tech))).Order(StringComparer.Ordinal)];

    /// <summary>
    /// The explanation of <paramref name="techId"/> in the player's language: its file, else the English
    /// one; when that file cannot be read, the English explanation if it can, else the file's raw text.
    /// <see langword="null"/> for a tech with no explanation at all.
    /// </summary>
    public ExplanationDocument? Document(string techId)
    {
        ArgumentNullException.ThrowIfNull(techId);
        var language = Context.Localizer.Language;
        if (!_files.TryGetValue((language, techId), out var file) && !_files.TryGetValue((Localizer.English, techId), out file))
            return null;

        if (Read(file).Document is { } document)
            return document;

        if (file.Language != Localizer.English
            && _files.TryGetValue((Localizer.English, techId), out var english)
            && Read(english).Document is { } fallback)
            return fallback;

        return new ExplanationDocument([new RawText(File.ReadAllText(file.Path))]);
    }

    /// <summary>Adds the files of <paramref name="mod"/>, replacing those of mods loaded before it for the same tech and language.</summary>
    private List<ExplanationFile> AddMod(ModManifest mod)
    {
        var added = new List<ExplanationFile>();
        var lang = Path.Combine(mod.Folder, "lang");
        if (!Directory.Exists(lang))
            return added;

        foreach (var languageFolder in Directory.EnumerateDirectories(lang).Order(StringComparer.Ordinal))
        {
            var techs = Path.Combine(languageFolder, Folder);
            if (!Directory.Exists(techs))
                continue;

            var language = Path.GetFileName(languageFolder);
            foreach (var path in Directory.EnumerateFiles(techs, "*" + Extension).Order(StringComparer.Ordinal))
            {
                var file = new ExplanationFile(path, language, Path.GetFileNameWithoutExtension(path));
                _files[(language, file.TechId)] = file;
                added.Add(file);
            }
        }

        return added;
    }

    private IReadOnlyList<ExplanationError> ErrorsOf(ExplanationFile file) =>
        _techs.Contains(file.TechId)
            ? Read(file).Errors
            : [new ExplanationError(file.Path, 1, 1, $"there is no tech {file.TechId} to explain.")];

    private ExplanationReading Read(ExplanationFile file) =>
        ExplanationReader.Read(File.ReadAllText(file.Path), file.Path, file.Language, Context);

    private sealed record ExplanationFile(string Path, string Language, string TechId);
}

/// <summary>An error of an explanation file, and the mod that holds the file.</summary>
public sealed record ModExplanationError(string ModId, ExplanationError Error);
