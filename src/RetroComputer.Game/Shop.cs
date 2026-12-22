using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// What the career can buy, and the rules of buying it. A part a tech unlocks (<see cref="TechData.UnlockedParts"/>) is sold
/// at the grade its entry names, from the tech's unlock or its completion, as the entry says. Each purchase
/// buys copies, each at the grade bought, which it keeps. Parts may be bought into debt; a better grade of equipment,
/// one copy at a time, only out of a positive balance. Amounts are whole cents.
/// </summary>
public sealed class Shop
{
    /// <summary>The most copies one purchase buys.</summary>
    public const int MaxQuantity = 100;

    private readonly PartRegistry _parts;
    private readonly TechTree _techs;

    /// <param name="parts">The parts the game knows.</param>
    /// <param name="techs">The tech tree, whose unlocked techs make parts and grades available.</param>
    public Shop(PartRegistry parts, TechTree techs)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(techs);
        _parts = parts;
        _techs = techs;
    }

    /// <summary>
    /// What is for sale, in the order of the parts' ids: each part at each grade it is on sale at, in the order of its
    /// grades.
    /// </summary>
    /// <param name="unlockedTechs">The ids of the techs the career unlocked.</param>
    public IReadOnlyList<ShopOffer> Offers(IReadOnlyCollection<string> unlockedTechs)
    {
        ArgumentNullException.ThrowIfNull(unlockedTechs);

        var onSale = OnSale(unlockedTechs);
        var offers = new List<ShopOffer>();
        foreach (var partId in onSale.Select(each => each.PartId).Distinct().Order(StringComparer.Ordinal))
        {
            if (!_parts.TryGet(partId, out var part)) continue;
            var data = part.Data;
            for (var index = 0; index < data.Grades.Count; index++)
            {
                var grade = data.Grades[index];
                if (!onSale.Contains((partId, grade.Id))) continue;
                var kind = data.IsEquipment && index > 0 ? ShopOfferKind.EquipmentGrade : ShopOfferKind.Copies;
                offers.Add(new ShopOffer(partId, grade.Id, grade.Price, kind));
            }
        }
        return offers;
    }

    /// <summary>
    /// Buys <paramref name="quantity"/> copies of a part at a grade for the career: they go into its inventory at that
    /// grade and their price comes out of its money, even into debt; a better grade of equipment is bought one copy at a
    /// time, out of a positive balance.
    /// </summary>
    /// <returns>Why it is refused, with nothing changed; <see langword="null"/> once bought.</returns>
    internal Refusal? Buy(Career career, string partId, string? grade, int quantity)
    {
        if (Check(career, partId, grade, quantity, out var price) is { } refusal)
            return refusal;

        career.Inventory.Add(partId, grade, quantity);
        career.Money = new Money(career.Money.Cents - (price.Cents * quantity));
        return null;
    }

    /// <summary>
    /// Whether <see cref="Buy"/> would sell one copy of a part at a grade to the career, changing nothing.
    /// </summary>
    /// <returns>Why it would be refused; <see langword="null"/> when it would sell.</returns>
    internal Refusal? CanBuy(Career career, string partId, string? grade) => Check(career, partId, grade, 1, out _);

    /// <summary>
    /// Buys one copy of a part at the lowest grade on sale to the career, as <see cref="Buy"/> does.
    /// </summary>
    /// <param name="grade">The grade bought; <see langword="null"/> when refused.</param>
    /// <returns>Why it is refused, with nothing changed (a part on sale at no grade is not available); <see langword="null"/> once bought.</returns>
    internal Refusal? BuyAtLowestGrade(Career career, string partId, out string? grade)
    {
        grade = null;
        if (!_parts.TryGet(partId, out var part))
            return new(RejectionKeys.UnknownPart, EventArgument.Raw("part", partId));
        var onSale = OnSale(career.UnlockedTechs);
        grade = part.Data.Grades.Select(each => each.Id).FirstOrDefault(each => onSale.Contains((partId, each)));
        if (grade is null)
            return new(RejectionKeys.PartNotAvailable, EventArgument.Key("part", part.Data.NameKey));
        return Buy(career, partId, grade, 1);
    }

    /// <summary>The Shop's rules, without changing anything: why a purchase is refused, or its unit price.</summary>
    private Refusal? Check(Career career, string partId, string? grade, int quantity, out Money price)
    {
        price = default;
        if (!_parts.TryGet(partId, out var part))
            return new(RejectionKeys.UnknownPart, EventArgument.Raw("part", partId));

        var data = part.Data;
        var name = EventArgument.Key("part", data.NameKey);
        if (grade is null)
            return new(RejectionKeys.GradeNeeded, name);
        if (!part.HasGrade(grade))
            return new(RejectionKeys.UnknownGrade, name, EventArgument.Raw("grade", grade));

        var onSale = OnSale(career.UnlockedTechs);
        if (!onSale.Any(each => each.PartId == partId))
            return new(RejectionKeys.PartNotAvailable, name);
        if (!onSale.Contains((partId, grade)))
            return new(RejectionKeys.GradeNotAvailable, name, EventArgument.Raw("grade", grade));
        var index = IndexOf(data, grade);

        var betterEquipment = data.IsEquipment && index > 0;
        var max = betterEquipment ? 1 : MaxQuantity;
        if (quantity < 1 || quantity > max)
            return new(RejectionKeys.QuantityOutOfRange, EventArgument.Integer("max", max));
        if (betterEquipment && career.Money.Cents <= 0)
            return new(RejectionKeys.MoneyNotPositive, name);

        price = data.Grades[index].Price;
        return null;
    }

    /// <summary>The price of one copy of a part at a grade; <see langword="null"/> when the part or the grade is unknown.</summary>
    internal Money? PriceOf(string partId, string? grade)
    {
        if (!_parts.TryGet(partId, out var part)) return null;
        if (grade is null) return null;
        var index = IndexOf(part.Data, grade);
        return index < 0 ? null : part.Data.Grades[index].Price;
    }

    /// <summary>
    /// The parts at a grade on sale: those the unlocked techs put on sale at their unlock, and those the completed techs
    /// put on sale at their completion, each at the grade its entry names (the part's lowest by default). A tech is
    /// completed once a tech that follows it in the tech tree has unlocked.
    /// </summary>
    private HashSet<(string PartId, string Grade)> OnSale(IReadOnlyCollection<string> unlockedTechs)
    {
        var onSale = new HashSet<(string, string)>();
        foreach (var tech in _techs.Techs)
        {
            if (!unlockedTechs.Contains(tech.Id)) continue;
            foreach (var unlocked in tech.UnlockedParts)
            {
                if (unlocked.Sale == SaleMoment.Unlock && _parts.TryGet(unlocked.PartId, out var part))
                    onSale.Add((unlocked.PartId, unlocked.Grade ?? part.Data.LowestGrade.Id));
            }
        }

        var completed = _techs.CompletedTechs(unlockedTechs);
        foreach (var tech in _techs.Techs)
        {
            if (!completed.Contains(tech.Id)) continue;
            foreach (var unlocked in tech.UnlockedParts)
            {
                if (unlocked.Sale == SaleMoment.Completion && _parts.TryGet(unlocked.PartId, out var part))
                    onSale.Add((unlocked.PartId, unlocked.Grade ?? part.Data.LowestGrade.Id));
            }
        }
        return onSale;
    }

    private static int IndexOf(PartData data, string grade)
    {
        for (var index = 0; index < data.Grades.Count; index++)
        {
            if (data.Grades[index].Id == grade) return index;
        }
        return -1;
    }
}

/// <summary>Something the Shop sells.</summary>
/// <param name="PartId">The part's id: <c>core.wire</c>.</param>
/// <param name="Grade">The grade's id; <c>standard</c> for a part that declares none.</param>
/// <param name="Price">The price of one copy.</param>
/// <param name="Kind">Copies of the part, or one copy of a better grade of equipment.</param>
public sealed record ShopOffer(string PartId, string Grade, Money Price, ShopOfferKind Kind);

/// <summary>What buying a <see cref="ShopOffer"/> gives.</summary>
public enum ShopOfferKind
{
    /// <summary>Copies of the part, into the inventory; they may be bought into debt.</summary>
    Copies,

    /// <summary>One copy of a better grade of equipment, into the inventory; bought only out of a positive balance.</summary>
    EquipmentGrade,
}

/// <summary>Why the rules refuse a command: the key of the reason and its arguments.</summary>
internal sealed record Refusal(string Key, params EventArgument[] Arguments);
