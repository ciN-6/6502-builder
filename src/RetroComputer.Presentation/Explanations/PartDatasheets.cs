using RetroComputer.Game.Mods;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Explanations;

/// <summary>
/// The written part of every part's Datasheet, one Markdown file per part and per language,
/// <c>&lt;mod&gt;/lang/&lt;language&gt;/parts/&lt;part-id&gt;.md</c>, in the format of a tech's explanation and read by the same reader.
/// The rules are the explanations': read mod by mod in load order, the last mod loaded wins a file for the same part and
/// language, and a language with no text for a part falls back to English. A part with no file has no written part; its
/// Datasheet still shows what the game generates from its data.
/// </summary>
public sealed class PartDatasheets
{
    /// <summary>The folder of a language's datasheet texts, under <c>lang/&lt;language&gt;/</c>.</summary>
    public const string Folder = "parts";

    private readonly ExplanationFiles _files;

    private PartDatasheets(ExplanationFiles files) => _files = files;

    /// <summary>What the texts are read against.</summary>
    public ExplanationContext Context => _files.Context;

    /// <summary>The errors of every file that cannot be read, by mod, for the mod list.</summary>
    public IReadOnlyList<ModExplanationError> Errors { get; private set; } = [];

    /// <summary>Every language some text is written in, in order.</summary>
    public IReadOnlyList<string> Languages => _files.Languages;

    /// <summary>Finds the texts of the mods loaded, in their load order, and reads each one for its errors.</summary>
    public static PartDatasheets Load(LoadedMods mods, Localizer localizer)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var files = new ExplanationFiles(ExplanationContext.Of(mods, localizer), Folder, "part", mods.Parts.Parts.Select(part => part.Data.Id));
        return new PartDatasheets(files) { Errors = files.Load(mods) };
    }

    /// <summary>The parts with no text written in <paramref name="language"/>, before any fallback, in order.</summary>
    public IReadOnlyList<string> Missing(string language) => _files.Missing(language);

    /// <summary>
    /// The written part of <paramref name="partId"/> in the player's language: its file, else the English one; when that file
    /// cannot be read, the English text if it can, else the file's raw text. <see langword="null"/> for a part with no text at all.
    /// </summary>
    public ExplanationDocument? Document(string partId) => _files.Document(partId);
}
