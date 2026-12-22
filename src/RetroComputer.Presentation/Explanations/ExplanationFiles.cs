using RetroComputer.Game.Mods;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Explanations;

/// <summary>
/// The Markdown files of one kind of subject (techs, parts) across the mods loaded, one per subject and per language,
/// <c>&lt;mod&gt;/lang/&lt;language&gt;/&lt;folder&gt;/&lt;id&gt;.md</c>. They follow the rules of keys: read mod by mod in load order, the last
/// mod loaded wins a file for the same subject and language, and a language with no file for a subject falls back to English.
/// </summary>
internal sealed class ExplanationFiles
{
    /// <summary>The extension of an explanation file.</summary>
    public const string Extension = ".md";

    private readonly Dictionary<(string Language, string Id), ExplanationFile> _files = [];
    private readonly string _folder;
    private readonly string _subject;
    private readonly HashSet<string> _subjects;

    /// <param name="context">What the files are read against.</param>
    /// <param name="folder">The folder of a language's files, under <c>lang/&lt;language&gt;/</c>: <c>techs</c>.</param>
    /// <param name="subject">What a file explains, for the error of a file with nothing to explain: <c>tech</c>.</param>
    /// <param name="subjects">The ids of the subjects of the mods loaded.</param>
    public ExplanationFiles(ExplanationContext context, string folder, string subject, IEnumerable<string> subjects)
    {
        Context = context;
        _folder = folder;
        _subject = subject;
        _subjects = new HashSet<string>(subjects, StringComparer.Ordinal);
    }

    public ExplanationContext Context { get; }

    /// <summary>Every language some file is written in, in order.</summary>
    public IReadOnlyList<string> Languages =>
        [.. _files.Keys.Select(key => key.Language).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>Finds the files of the mods loaded, in their load order, and reads each one for its errors.</summary>
    public IReadOnlyList<ModExplanationError> Load(LoadedMods mods)
    {
        var errors = new List<ModExplanationError>();
        foreach (var mod in mods.Mods)
        {
            foreach (var file in AddMod(mod))
            {
                foreach (var error in ErrorsOf(file))
                    errors.Add(new ModExplanationError(mod.Id, error));
            }
        }
        return errors;
    }

    /// <summary>The subjects with no file written in <paramref name="language"/>, before any fallback, in order.</summary>
    public IReadOnlyList<string> Missing(string language) =>
        [.. _subjects.Where(id => !_files.ContainsKey((language, id))).Order(StringComparer.Ordinal)];

    /// <summary>
    /// The document of <paramref name="id"/> in the player's language: its file, else the English one; when that file cannot
    /// be read, the English one if it can, else the file's raw text. <see langword="null"/> for a subject with no file at all.
    /// </summary>
    public ExplanationDocument? Document(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var language = Context.Localizer.Language;
        if (!_files.TryGetValue((language, id), out var file) && !_files.TryGetValue((Localizer.English, id), out file))
            return null;

        if (Read(file).Document is { } document)
            return document;

        if (file.Language != Localizer.English
            && _files.TryGetValue((Localizer.English, id), out var english)
            && Read(english).Document is { } fallback)
            return fallback;

        return new ExplanationDocument([new RawText(File.ReadAllText(file.Path))]);
    }

    /// <summary>Adds the files of <paramref name="mod"/>, replacing those of mods loaded before it for the same subject and language.</summary>
    private List<ExplanationFile> AddMod(ModManifest mod)
    {
        var added = new List<ExplanationFile>();
        var lang = Path.Combine(mod.Folder, "lang");
        if (!Directory.Exists(lang))
            return added;

        foreach (var languageFolder in Directory.EnumerateDirectories(lang).Order(StringComparer.Ordinal))
        {
            var folder = Path.Combine(languageFolder, _folder);
            if (!Directory.Exists(folder))
                continue;

            var language = Path.GetFileName(languageFolder);
            foreach (var path in Directory.EnumerateFiles(folder, "*" + Extension).Order(StringComparer.Ordinal))
            {
                var file = new ExplanationFile(path, language, Path.GetFileNameWithoutExtension(path));
                _files[(language, file.Id)] = file;
                added.Add(file);
            }
        }

        return added;
    }

    private IReadOnlyList<ExplanationError> ErrorsOf(ExplanationFile file) =>
        _subjects.Contains(file.Id)
            ? Read(file).Errors
            : [new ExplanationError(file.Path, 1, 1, $"there is no {_subject} {file.Id} to explain.")];

    private ExplanationReading Read(ExplanationFile file) =>
        ExplanationReader.Read(File.ReadAllText(file.Path), file.Path, file.Language, Context);

    private sealed record ExplanationFile(string Path, string Language, string Id);
}
