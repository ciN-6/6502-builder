using System.Text.Json;

namespace RetroComputer.Presentation.Localization;

/// <summary>
/// Holds the current language and the loaded translation tables, and turns message keys into text
/// (Docs/architecture.md, "Text crosses as keys").
/// </summary>
public sealed class Localizer
{
    private readonly Dictionary<string, Dictionary<string, string>> _tables = new(StringComparer.Ordinal);

    /// <summary>The language every missing text falls back to; English ships first.</summary>
    public const string English = "en";

    public string Language { get; set; } = English;

    /// <summary>
    /// The text of <paramref name="key"/> in the current language, else in English, else the key itself,
    /// so that a missing text still shows.
    /// </summary>
    public string this[string key] => Find(key) ?? key;

    /// <summary>
    /// Adds every table of a mod, one per <c>&lt;mod&gt;/lang/&lt;language&gt;.json</c>. Mods are added in
    /// their load order: on a conflict the last one wins.
    /// </summary>
    public void AddModTables(string modFolder)
    {
        var lang = Path.Combine(modFolder, "lang");
        if (!Directory.Exists(lang))
            return;

        foreach (var file in Directory.EnumerateFiles(lang, "*.json").Order(StringComparer.Ordinal))
            AddTable(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
    }

    /// <summary>
    /// Adds a flat table of key → text for <paramref name="language"/>, the content of a mod's
    /// <c>lang/&lt;language&gt;.json</c>.
    /// </summary>
    public void AddTable(string language, string json)
    {
        if (!_tables.TryGetValue(language, out var table))
            _tables[language] = table = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, text) in JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [])
            table[key] = text;
    }

    private string? Find(string key)
    {
        foreach (var language in (ReadOnlySpan<string>)[Language, English])
        {
            if (_tables.TryGetValue(language, out var table) && table.TryGetValue(key, out var text))
                return text;
        }

        return null;
    }
}
