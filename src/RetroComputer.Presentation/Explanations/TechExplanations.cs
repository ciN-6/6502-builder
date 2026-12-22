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
    public const string Extension = ExplanationFiles.Extension;

    private readonly ExplanationFiles _files;

    private TechExplanations(ExplanationFiles files, IReadOnlyList<string> techs)
    {
        _files = files;
        Techs = techs;
    }

    /// <summary>The ids of the techs of the mods loaded, in the tree's order.</summary>
    public IReadOnlyList<string> Techs { get; }

    /// <summary>What the explanations are read against.</summary>
    public ExplanationContext Context => _files.Context;

    /// <summary>The errors of every file that cannot be read, by mod, for the mod list.</summary>
    public IReadOnlyList<ModExplanationError> Errors { get; private set; } = [];

    /// <summary>Every language some explanation is written in, in order.</summary>
    public IReadOnlyList<string> Languages => _files.Languages;

    /// <summary>Finds the explanations of the mods loaded, in their load order, and reads each one for its errors.</summary>
    public static TechExplanations Load(LoadedMods mods, Localizer localizer)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var techs = (IReadOnlyList<string>)[.. mods.Techs.Techs.Select(tech => tech.Id)];
        var files = new ExplanationFiles(ExplanationContext.Of(mods, localizer), Folder, "tech", techs);
        return new TechExplanations(files, techs) { Errors = files.Load(mods) };
    }

    /// <summary>The techs with no explanation written in <paramref name="language"/>, before any fallback, in order.</summary>
    public IReadOnlyList<string> Missing(string language) => _files.Missing(language);

    /// <summary>
    /// The explanation of <paramref name="techId"/> in the player's language: its file, else the English
    /// one; when that file cannot be read, the English explanation if it can, else the file's raw text.
    /// <see langword="null"/> for a tech with no explanation at all.
    /// </summary>
    public ExplanationDocument? Document(string techId) => _files.Document(techId);
}

/// <summary>An error of an explanation file, and the mod that holds the file.</summary>
public sealed record ModExplanationError(string ModId, ExplanationError Error);
