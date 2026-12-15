using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Localization;

/// <summary>
/// Holds the current language and the loaded translation tables, and turns message keys into text
/// (Docs/architecture.md, "Text crosses as keys"). Switching language notifies the indexer as
/// <c>Item[]</c>, so every text bound to it re-translates itself.
/// </summary>
public sealed class Localizer : ObservableObject
{
    private readonly Dictionary<string, Dictionary<string, string>> _tables = new(StringComparer.Ordinal);

    /// <summary>The language every missing text falls back to; English ships first.</summary>
    public const string English = "en";

    /// <summary>
    /// The key of how money is written, its <c>{amount}</c> a number with two decimals: <c>${amount}</c> in English,
    /// <c>{amount} $</c> in French.
    /// </summary>
    public const string MoneyKey = "core.ui.money";

    /// <summary>The indexer's name in property change notifications.</summary>
    public const string IndexerName = "Item[]";

    /// <summary>The current language, such as <c>en</c> or <c>fr</c>.</summary>
    public string Language
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;
            OnPropertyChanged(nameof(Language));
            OnPropertyChanged(nameof(Culture));
            OnPropertyChanged(IndexerName);
            LanguageChanged?.Invoke(this, EventArgs.Empty);
        }
    } = English;

    /// <summary>Raised once the language has changed, after the property notifications.</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>
    /// The text of <paramref name="key"/> in the current language, else in English, else the key itself,
    /// so that a missing text still shows.
    /// </summary>
    public string this[string key] => Find(key)?.Text ?? key;

    /// <summary>
    /// The text of a message: its key's text, with its arguments put in. Plurals follow the rules of
    /// the language the text was found in.
    /// </summary>
    public string Format(Message message)
    {
        var (text, language) = Find(message.Key) ?? (message.Key, Language);
        return new MessageFormatter(this, language, text, message).Format();
    }

    /// <summary>
    /// A pattern written in <paramref name="language"/>, with the message's arguments put in, such as the
    /// <c>{name, plural, …}</c> of a named value in an explanation.
    /// </summary>
    internal string FormatPattern(string pattern, string language, Message message) =>
        new MessageFormatter(this, language, pattern, message).Format();

    /// <summary>The culture numbers are formatted with, the current language's.</summary>
    public CultureInfo Culture => CultureInfo.GetCultureInfo(Language);

    /// <summary>A number with <paramref name="decimals"/> decimals, formatted for the language.</summary>
    public string FormatNumber(double value, int decimals) =>
        value.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), Culture);

    /// <summary>
    /// An amount of money, written as <see cref="MoneyKey"/> says in the language (<c>$8.00</c>, <c>8,00 $</c>); below
    /// zero, the language's minus sign comes before it all (<c>-$12.50</c>).
    /// </summary>
    public string FormatMoney(Money amount)
    {
        var text = Format(new Message(MoneyKey, MessageArgument.Number("amount", Math.Abs(amount.Cents) / 100.0, 2)));
        return amount.Cents < 0 ? Culture.NumberFormat.NegativeSign + text : text;
    }

    /// <summary>
    /// A number with a unit: scaled to the SI prefix that leaves between 1 and 1000 before the unit,
    /// then formatted for the language (<c>1.00 MHz</c>, <c>1,00 MHz</c>).
    /// </summary>
    public string FormatQuantity(double value, Unit unit, int decimals)
    {
        var prefix = 0;
        if (value != 0)
        {
            prefix = (int)Math.Floor(Math.Log10(Math.Abs(value)) / 3);
            prefix = Math.Clamp(prefix, -SiPrefixes.Smallest, SiPrefixes.Largest);
        }

        var scaled = Math.Round(value / Math.Pow(1000, prefix), decimals);
        if (Math.Abs(scaled) >= 1000 && prefix < SiPrefixes.Largest)
        {
            prefix++;
            scaled = Math.Round(value / Math.Pow(1000, prefix), decimals);
        }

        return FormatNumber(scaled, decimals) + " " + SiPrefixes.Symbol(prefix) + unit.Symbol;
    }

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

    /// <summary>The text of <paramref name="key"/> in <paramref name="language"/> exactly, with no fallback; none if missing.</summary>
    public string? TextIn(string language, string key) =>
        _tables.TryGetValue(language, out var table) && table.TryGetValue(key, out var text) ? text : null;

    /// <summary>The text of <paramref name="key"/> in the current language, else in English, and the language it was found in; none if missing.</summary>
    internal (string Text, string Language)? Find(string key)
    {
        foreach (var language in (ReadOnlySpan<string>)[Language, English])
        {
            if (_tables.TryGetValue(language, out var table) && table.TryGetValue(key, out var text))
                return (text, language);
        }

        return null;
    }
}
