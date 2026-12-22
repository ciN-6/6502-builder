using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The matching rule of the search field, shared by the Shop and the Inventory: it looks at the name shown in the
/// player's language, never at a part's id nor its Datasheet.
/// </summary>
public static class ListSearch
{
    /// <summary>
    /// Whether <paramref name="name"/> holds every word of <paramref name="typed"/>, in any order and even in the middle of
    /// a word. Case, accents and spaces of the name are ignored; there is no tolerance for typing mistakes. Text that is
    /// empty or made of spaces matches every name.
    /// </summary>
    public static bool Matches(string typed, string name)
    {
        var words = typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return true;
        var folded = Fold(name);
        foreach (var word in words)
        {
            if (!folded.Contains(Fold(word), StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    /// <summary>Lower case, accents removed, spaces removed.</summary>
    private static string Fold(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsWhiteSpace(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}

/// <summary>What the search field of a panel shows: the text typed, and whether the field is there at all.</summary>
public interface ISearchField : System.ComponentModel.INotifyPropertyChanged
{
    /// <summary>What is typed in the field.</summary>
    string Text { get; set; }

    /// <summary>The field is shown unless the unfiltered list is empty.</summary>
    bool IsFieldVisible { get; }
}

/// <summary>
/// The state of the search field above a panel's list: the text typed, which lives as long as the panel (the career is
/// open) and is never saved, and the lines of the list it lets through, in the list's own order.
/// </summary>
public abstract partial class ListSearch<T> : ObservableObject, ISearchField where T : class
{
    private readonly Localizer _localizer;
    private readonly ObservableCollection<T> _source;
    private readonly Func<T, string> _name;
    private readonly string _noMatchKey;

    /// <param name="localizer">Translates the message shown without result, and tells when the names change.</param>
    /// <param name="source">The unfiltered list.</param>
    /// <param name="name">The name of a line, in the current language.</param>
    /// <param name="noMatchKey">The key of the message for no result, which takes <c>{text}</c>.</param>
    protected ListSearch(Localizer localizer, ObservableCollection<T> source, Func<T, string> name, string noMatchKey)
    {
        _localizer = localizer;
        _source = source;
        _name = name;
        _noMatchKey = noMatchKey;
        NoMatch = new MessageText(localizer, new Message(noMatchKey, MessageArgument.Raw("text", "")));
        source.CollectionChanged += OnSourceChanged;
        localizer.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>What is typed in the field.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = "";

    /// <summary>The lines that match, in the order of the unfiltered list.</summary>
    public ObservableCollection<T> VisibleItems { get; } = [];

    /// <summary>The field is shown unless the unfiltered list is empty.</summary>
    public bool IsFieldVisible => _source.Count > 0;

    /// <summary>The message for a search with no result, quoting the text typed.</summary>
    [ObservableProperty]
    public partial MessageText NoMatch { get; private set; }

    /// <summary>Whether the list has lines and the text lets none through.</summary>
    public bool IsNoMatchShown => _source.Count > 0 && VisibleItems.Count == 0;

    partial void OnTextChanged(string value)
    {
        var old = NoMatch;
        NoMatch = new MessageText(_localizer, new Message(_noMatchKey, MessageArgument.Raw("text", value.Trim())));
        old.Dispose();
        Refresh();
    }

    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e) => Refresh();

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>Filters again, touching only the lines that come or go.</summary>
    private void Refresh()
    {
        var wanted = new List<T>();
        foreach (var item in _source)
        {
            if (ListSearch.Matches(Text, _name(item)))
                wanted.Add(item);
        }

        var keep = new HashSet<T>(wanted);
        for (var index = VisibleItems.Count - 1; index >= 0; index--)
        {
            if (!keep.Contains(VisibleItems[index]))
                VisibleItems.RemoveAt(index);
        }

        for (var index = 0; index < wanted.Count; index++)
        {
            if (index >= VisibleItems.Count || !ReferenceEquals(VisibleItems[index], wanted[index]))
                VisibleItems.Insert(index, wanted[index]);
        }

        OnPropertyChanged(nameof(IsFieldVisible));
        OnPropertyChanged(nameof(IsNoMatchShown));
    }
}

/// <summary>The search of the Shop.</summary>
public sealed class ShopSearch(Localizer localizer, ObservableCollection<ShopItemViewModel> source)
    : ListSearch<ShopItemViewModel>(localizer, source, item => item.Name.Text, "core.ui.shop.no-match");

/// <summary>The search of the Inventory.</summary>
public sealed class InventorySearch(Localizer localizer, ObservableCollection<InventoryItemViewModel> source)
    : ListSearch<InventoryItemViewModel>(localizer, source, item => item.Name.Text, "core.ui.inventory.no-match");
