using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Shop panel, beside the Inventory: what the unlocked techs make available, each with its price written for the
/// language, and a purchase per click, with a quantity for copies of a part. The logic thread decides: a refusal comes
/// back as a <see cref="Rejected"/> event, as for any command.
/// </summary>
public sealed partial class ShopViewModel : ObservableObject
{
    private readonly PartRegistry _parts;
    private readonly Localizer _localizer;
    private readonly ViewChannels _channels;
    private readonly Shop _shop;
    private long _version = -1;
    private IReadOnlyList<ShopOffer> _offers = [];

    /// <param name="parts">The parts the game knows.</param>
    /// <param name="techs">The tech tree, whose unlocked techs make parts and grades available.</param>
    /// <param name="localizer">Translates the names and writes the prices.</param>
    /// <param name="channels">Where purchases are sent.</param>
    public ShopViewModel(PartRegistry parts, TechTree techs, Localizer localizer, ViewChannels channels)
    {
        _parts = parts;
        _localizer = localizer;
        _channels = channels;
        _shop = new Shop(parts, techs);
    }

    /// <summary>One line per offer, in the order of the parts' ids.</summary>
    public ObservableCollection<ShopItemViewModel> Items { get; } = [];

    /// <summary>Follows the career summary; does nothing while its version is the one already shown, nor while the offers stay the same.</summary>
    public void Update(CareerSummary summary)
    {
        if (summary.Version == _version)
            return;
        _version = summary.Version;

        var offers = _shop.Offers(summary.UnlockedTechs, summary.EquipmentGrades);
        if (offers.SequenceEqual(_offers))
            return;
        _offers = offers;

        foreach (var item in Items)
            item.Dispose();
        Items.Clear();
        foreach (var offer in offers)
            Items.Add(NewItem(offer));
    }

    /// <summary>Buys the line: its quantity of copies, or its better grade of equipment.</summary>
    [RelayCommand]
    private void Buy(ShopItemViewModel item)
    {
        var quantity = item.IsEquipmentGrade ? 1 : item.Quantity;
        _channels.Send(id => new Buy(id, item.PartId, item.Grade, quantity));
    }

    private ShopItemViewModel NewItem(ShopOffer offer)
    {
        var data = _parts.TryGet(offer.PartId, out var part) ? part.Data : null;
        var nameKey = offer.Grade is not null && data?.Grade(offer.Grade) is { } grade ? grade.NameKey : data?.NameKey ?? offer.PartId;
        var name = new MessageText(_localizer, new Message(nameKey));
        var price = new MessageText(_localizer, PriceMessage(offer.Price));
        return new ShopItemViewModel(offer, name, price);
    }

    /// <summary>A price, written as <see cref="Localizer.MoneyKey"/> says in the language.</summary>
    public static Message PriceMessage(Money price) =>
        new(Localizer.MoneyKey, MessageArgument.Number("amount", price.Cents / 100.0, 2));
}

/// <summary>A line of the Shop: a part at a grade, or a better grade of equipment, its price and how many to buy.</summary>
public sealed partial class ShopItemViewModel(ShopOffer offer, MessageText name, MessageText price) : ObservableObject, IDisposable
{
    /// <summary>The part's id: <c>core.wire</c>.</summary>
    public string PartId { get; } = offer.PartId;

    /// <summary>The grade's id; <see langword="null"/> for a part without grades.</summary>
    public string? Grade { get; } = offer.Grade;

    /// <summary>Whether it sells a better grade of equipment, bought once and kept, rather than copies.</summary>
    public bool IsEquipmentGrade { get; } = offer.Kind == ShopOfferKind.EquipmentGrade;

    /// <summary>Whether a quantity is chosen: copies only.</summary>
    public bool HasQuantity => !IsEquipmentGrade;

    /// <summary>Its translated name: the part's, or its grade's for a part with grades.</summary>
    public MessageText Name { get; } = name;

    /// <summary>The price of one copy, or of the grade, written for the language.</summary>
    public MessageText Price { get; } = price;

    /// <summary>The most copies one purchase buys.</summary>
    public int MaxQuantity => Shop.MaxQuantity;

    /// <summary>How many copies a click buys, 1 to <see cref="MaxQuantity"/>.</summary>
    public int Quantity
    {
        get;
        set => SetProperty(ref field, Math.Clamp(value, 1, Shop.MaxQuantity));
    } = 1;

    public void Dispose()
    {
        Name.Dispose();
        Price.Dispose();
    }
}
