using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Inventory panel: the parts the career owns and has not placed, one line per part and grade, with their
/// translated names and how many copies are left, as the snapshot's career summary has them. A copy is taken in hand
/// here, then placed on the workbench at its grade.
/// </summary>
public sealed partial class InventoryViewModel : ObservableObject
{
    private readonly PartRegistry _parts;
    private readonly Localizer _localizer;
    private long _version = -1;
    private string? _highlighted;

    public InventoryViewModel(PartRegistry parts, Localizer localizer)
    {
        _parts = parts;
        _localizer = localizer;
        Search = new InventorySearch(localizer, Items);
    }

    /// <summary>One line per part and grade with at least one copy, in the order of the parts' ids, then of the part's grades.</summary>
    public ObservableCollection<InventoryItemViewModel> Items { get; } = [];

    /// <summary>The search field above the list, and the lines it lets through.</summary>
    public InventorySearch Search { get; }

    /// <summary>The line of the part in the player's hand, if any; its copy still counts here.</summary>
    [ObservableProperty]
    public partial InventoryItemViewModel? InHand { get; private set; }

    /// <summary>Follows the career summary; does nothing while its version is the one already shown.</summary>
    public void Update(CareerSummary summary)
    {
        if (summary.Version == _version)
            return;
        _version = summary.Version;

        var lines = summary.Inventory.ToList();
        lines.Sort((a, b) => Compare(a.Key, b.Key));
        var index = 0;
        foreach (var (copies, count) in lines)
        {
            while (index < Items.Count && Compare(Items[index].Copies, copies) < 0)
                Remove(index);

            if (index < Items.Count && Items[index].Copies == copies)
                Items[index].Count = count;
            else
                Items.Insert(index, NewItem(copies, count));
            index++;
        }

        while (index < Items.Count)
            Remove(index);
    }

    /// <summary>
    /// A click on a line: takes a copy in hand, in place of the part already there if any; a second click on
    /// the same line puts it back.
    /// </summary>
    [RelayCommand]
    private void Take(InventoryItemViewModel item)
    {
        if (item.Gesture == PartGesture.None)
            return;
        SetInHand(InHand == item ? null : item);
    }

    /// <summary>The player asked, in the context menu of a part, to read its Datasheet; carries the part's id.</summary>
    public event EventHandler<string>? DatasheetRequested;

    /// <summary>The player asks to read the Datasheet of a part.</summary>
    public void RequestDatasheet(string partId)
    {
        ArgumentNullException.ThrowIfNull(partId);
        DatasheetRequested?.Invoke(this, partId);
    }

    /// <summary>The context menu of a line: asks for the Datasheet of its part.</summary>
    [RelayCommand]
    private void ReadDatasheet(InventoryItemViewModel item) => RequestDatasheet(item.PartId);

    /// <summary>Marks the line of <paramref name="partId"/>, which a reference hovered points at; <see langword="null"/> marks none.</summary>
    public void Highlight(string? partId)
    {
        _highlighted = partId;
        foreach (var item in Items)
            item.IsHighlighted = item.PartId == partId;
    }

    /// <summary>Puts back the part in hand, if any.</summary>
    public void EmptyHand() => SetInHand(null);

    /// <summary>The first wire left, to draw a wire with when the hand is empty.</summary>
    public InventoryItemViewModel? FirstWire => Items.FirstOrDefault(item => item.Gesture == PartGesture.Wire && item.Data?.Package is WirePackage { Conductors: 1 });

    private void SetInHand(InventoryItemViewModel? item)
    {
        if (InHand is not null)
            InHand.IsInHand = false;
        InHand = item;
        if (item is not null)
            item.IsInHand = true;
    }

    private void Remove(int index)
    {
        var item = Items[index];
        if (InHand == item)
            SetInHand(null);
        item.Name.Dispose();
        Items.RemoveAt(index);
    }

    /// <summary>By part id, then in the order of the part's grades; a grade it does not know after those it knows.</summary>
    private int Compare(PartAtGrade a, PartAtGrade b)
    {
        var byPart = string.CompareOrdinal(a.PartId, b.PartId);
        if (byPart != 0 || a.Grade == b.Grade)
            return byPart;
        var byGrade = GradeIndex(a).CompareTo(GradeIndex(b));
        return byGrade != 0 ? byGrade : string.CompareOrdinal(a.Grade, b.Grade);
    }

    private int GradeIndex(PartAtGrade copies)
    {
        if (copies.Grade is null || !_parts.TryGet(copies.PartId, out var part))
            return -1;
        var grades = part.Data.Grades;
        for (var index = 0; index < grades.Count; index++)
        {
            if (grades[index].Id == copies.Grade) return index;
        }
        return grades.Count;
    }

    private InventoryItemViewModel NewItem(PartAtGrade copies, int count)
    {
        var data = _parts.TryGet(copies.PartId, out var part) ? part.Data : null;
        var nameKey = data?.NameKeyAt(copies.Grade) ?? copies.PartId;
        var name = new MessageText(_localizer, new Message(nameKey));
        return new InventoryItemViewModel(copies, data, name, GestureOf(data)) { Count = count, IsHighlighted = copies.PartId == _highlighted };
    }

    private static PartGesture GestureOf(PartData? data) => data?.Package switch
    {
        null => PartGesture.None,
        WirePackage => PartGesture.Wire,
        TwoLeadPackage => PartGesture.HoleToHole,
        _ => PartGesture.Whole,
    };
}

/// <summary>A part of the Inventory at one grade, and its count.</summary>
public sealed partial class InventoryItemViewModel(PartAtGrade copies, PartData? data, MessageText name, PartGesture gesture) : ObservableObject
{
    /// <summary>The part and grade of its copies.</summary>
    public PartAtGrade Copies { get; } = copies;

    /// <summary>The part's id: <c>core.w65c02s</c>.</summary>
    public string PartId => Copies.PartId;

    /// <summary>The grade its copies are at, and are placed at; <see langword="null"/> for a part without grades.</summary>
    public string? Grade => Copies.Grade;

    /// <summary>Its data, or <see langword="null"/> for a part the game no longer knows.</summary>
    public PartData? Data { get; } = data;

    /// <summary>Its translated name: the part's, or its grade's for a part with grades.</summary>
    public MessageText Name { get; } = name;

    /// <summary>How it goes onto the workbench.</summary>
    public PartGesture Gesture { get; } = gesture;

    /// <summary>How many copies are left.</summary>
    [ObservableProperty]
    public partial int Count { get; set; }

    /// <summary>Whether a copy of it is in the player's hand.</summary>
    [ObservableProperty]
    public partial bool IsInHand { get; set; }

    /// <summary>Whether a reference hovered in an explanation points at it, or at one of its pins.</summary>
    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }
}

/// <summary>How a part of the Inventory goes onto the workbench.</summary>
public enum PartGesture
{
    /// <summary>Not at all: the game no longer knows the part.</summary>
    None,

    /// <summary>Placed whole, snapping to holes: a DIP, a module, a breadboard.</summary>
    Whole,

    /// <summary>Placed one lead after the other, each in a hole: a resistor, an LED.</summary>
    HoleToHole,

    /// <summary>Placed one end after the other, each in a hole or on a pin.</summary>
    Wire,
}
