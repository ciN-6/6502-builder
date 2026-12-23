using System.Collections.Immutable;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Datasheets of a career: the Datasheet menu of the top bar, which lists the <see cref="KnownParts"/> by name, and the
/// <see cref="DatasheetViewModel"/> of each part, made when its panel is first needed and kept. Which panels are open, and where,
/// is the drawers' to keep with the career.
/// </summary>
public sealed partial class DatasheetsViewModel : ObservableObject, IDisposable
{
    private readonly PartDatasheets? _datasheets;
    private readonly Localizer? _localizer;
    private readonly PartRegistry? _parts;
    private readonly KnownParts? _known;
    private readonly Action<string> _open;
    private readonly bool _sandbox;
    private readonly Dictionary<string, DatasheetViewModel> _panels = new(StringComparer.Ordinal);
    private HashSet<string> _opened = new(StringComparer.Ordinal);
    private CareerSummary _career = new(
        0, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(), ImmutableSortedSet.Create<string>(StringComparer.Ordinal));
    private ImmutableArray<TopologyPart> _placed = [];

    /// <param name="datasheets">The written parts of the mods loaded; with none, no part is known and no panel can be made.</param>
    /// <param name="known">Which parts the player knows; with none, none is listed.</param>
    /// <param name="parts">The parts, whose data the generated part is made of.</param>
    /// <param name="open">Told of the part whose line the player chose.</param>
    /// <param name="sandbox">Whether the career is the Sandbox's, where every part is known.</param>
    public DatasheetsViewModel(PartDatasheets? datasheets, KnownParts? known, PartRegistry? parts, Action<string> open, bool sandbox = false)
    {
        _datasheets = datasheets;
        _known = known;
        _parts = parts ?? datasheets?.Context.Parts;
        _open = open;
        _sandbox = sandbox;
        if (datasheets is not null)
        {
            _localizer = datasheets.Context.Localizer;
            _localizer.LanguageChanged += OnLanguageChanged;
        }
    }

    /// <summary>The parts the player knows, by name in the player's language: the lines of the Datasheet menu.</summary>
    public ObservableCollection<DatasheetMenuItem> Menu { get; } = [];

    /// <summary>Whether the player knows a part: an empty menu is greyed.</summary>
    [ObservableProperty]
    public partial bool HasParts { get; private set; }

    /// <summary>Whether the player knows a part, as the menu lists it.</summary>
    public bool Knows(string partId) => Menu.Any(item => item.PartId == partId);

    /// <summary>The panel of a part, made once; <see langword="null"/> when no mod gives the part (any more).</summary>
    public DatasheetViewModel? Panel(string partId)
    {
        if (_panels.TryGetValue(partId, out var panel))
            return panel;
        if (_datasheets is null || _parts is null || !_parts.TryGet(partId, out _))
            return null;

        return _panels[partId] = new DatasheetViewModel(partId, _datasheets, _parts);
    }

    /// <summary>
    /// The definition of the panel with this id when it is a Datasheet of a part a mod gives; <see langword="null"/> otherwise, as
    /// when the part's mod has vanished. Its tab bears the part's name, so it is translated with the language.
    /// </summary>
    public PanelDefinition? Define(string panelId)
    {
        if (CorePanels.PartOfDatasheet(panelId) is not { } partId || _parts is null || !_parts.TryGet(partId, out var part))
            return null;

        return new PanelDefinition(panelId, part.Data.NameKey, DrawerSide.Right, CorePanels.DatasheetZoom);
    }

    /// <summary>The parts whose Datasheet is open now: their lines are ticked.</summary>
    public void SetOpen(IEnumerable<string> partIds)
    {
        _opened = new HashSet<string>(partIds, StringComparer.Ordinal);
        foreach (var item in Menu)
            item.IsOpen = _opened.Contains(item.PartId);
    }

    /// <summary>The career's summary: its unlocked techs and its inventory change which parts are known.</summary>
    public void Update(CareerSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (ReferenceEquals(summary, _career))
            return;
        _career = summary;
        Refresh();
    }

    /// <summary>The parts placed on the build on screen, which are known whatever the Shop sells.</summary>
    public void OnPartsPlaced(ImmutableArray<TopologyPart> parts)
    {
        if (_placed == parts)
            return;
        _placed = parts;
        Refresh();
    }

    public void Dispose()
    {
        if (_localizer is not null)
            _localizer.LanguageChanged -= OnLanguageChanged;
        foreach (var panel in _panels.Values)
            panel.Dispose();
        _panels.Clear();
    }

    /// <summary>Makes the lines again, by name, from the parts known.</summary>
    private void Refresh()
    {
        if (_known is null || _parts is null || _localizer is null)
            return;

        var ids = _known.Of(_career, _placed.Where(part => part.Standing != PartStanding.Ghost).Select(part => part.Part.PartId), _sandbox);
        var lines = ids
            .Select(id => (Id: id, Name: NameOf(id)))
            .OrderBy(line => line.Name, StringComparer.Create(_localizer.Culture, ignoreCase: true))
            .ThenBy(line => line.Id, StringComparer.Ordinal)
            .ToList();

        if (lines.Select(line => (line.Id, line.Name)).SequenceEqual(Menu.Select(item => (item.PartId, item.Name))))
            return;

        Menu.Clear();
        foreach (var (id, name) in lines)
            Menu.Add(new DatasheetMenuItem(id, name, _opened.Contains(id), _open));
        HasParts = Menu.Count > 0;
    }

    private string NameOf(string partId) =>
        _parts!.TryGet(partId, out var part) ? _localizer![part.Data.NameKey] : partId;

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();
}
