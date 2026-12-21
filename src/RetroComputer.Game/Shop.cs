using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// What the career can buy, and the rules of buying it. A part is sold once an unlocked tech's batch holds it, at its
/// first grade; a better grade once an unlocked tech makes it available (<see cref="TechData.Grades"/>). Each purchase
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
    /// What is for sale, in the order of the parts' ids: each part available at each grade it is sold at, in the order of
    /// its grades.
    /// </summary>
    /// <param name="unlockedTechs">The ids of the techs the career unlocked.</param>
    public IReadOnlyList<ShopOffer> Offers(IReadOnlyCollection<string> unlockedTechs)
    {
        ArgumentNullException.ThrowIfNull(unlockedTechs);

        var (parts, grades) = Available(unlockedTechs);
        var offers = new List<ShopOffer>();
        foreach (var partId in parts)
        {
            if (!_parts.TryGet(partId, out var part)) continue;
            var data = part.Data;
            if (data.Grades.Count == 0)
            {
                offers.Add(new ShopOffer(partId, null, data.Price, ShopOfferKind.Copies));
                continue;
            }

            for (var index = 0; index < data.Grades.Count; index++)
            {
                var grade = data.Grades[index];
                if (index > 0 && !grades.Contains((partId, grade.Id))) continue;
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

    /// <summary>The Shop's rules, without changing anything: why a purchase is refused, or its unit price.</summary>
    private Refusal? Check(Career career, string partId, string? grade, int quantity, out Money price)
    {
        price = default;
        if (!_parts.TryGet(partId, out var part))
            return new(RejectionKeys.UnknownPart, EventArgument.Raw("part", partId));

        var data = part.Data;
        var name = EventArgument.Key("part", data.NameKey);
        if (grade is null && data.Grades.Count > 0)
            return new(RejectionKeys.GradeNeeded, name);
        if (grade is not null && !part.HasGrade(grade))
            return new(RejectionKeys.UnknownGrade, name, EventArgument.Raw("grade", grade));

        var (parts, grades) = Available(career.UnlockedTechs);
        if (!parts.Contains(partId))
            return new(RejectionKeys.PartNotAvailable, name);
        var index = grade is null ? -1 : IndexOf(data, grade);
        if (index > 0 && !grades.Contains((partId, grade!)))
            return new(RejectionKeys.GradeNotAvailable, name, EventArgument.Raw("grade", grade!));

        var betterEquipment = data.IsEquipment && index > 0;
        var max = betterEquipment ? 1 : MaxQuantity;
        if (quantity < 1 || quantity > max)
            return new(RejectionKeys.QuantityOutOfRange, EventArgument.Integer("max", max));
        if (betterEquipment && career.Money.Cents <= 0)
            return new(RejectionKeys.MoneyNotPositive, name);

        price = grade is null ? data.Price : data.Grades[index].Price;
        return null;
    }

    /// <summary>The price of one copy of a part at a grade; <see langword="null"/> when the part or the grade is unknown.</summary>
    internal Money? PriceOf(string partId, string? grade)
    {
        if (!_parts.TryGet(partId, out var part)) return null;
        if (grade is null) return part.Data.Price;
        var index = IndexOf(part.Data, grade);
        return index < 0 ? null : part.Data.Grades[index].Price;
    }

    /// <summary>The parts the unlocked techs' batches hold, and the better grades they make available.</summary>
    private (SortedSet<string> Parts, HashSet<(string, string)> Grades) Available(IReadOnlyCollection<string> unlockedTechs)
    {
        var parts = new SortedSet<string>(StringComparer.Ordinal);
        var grades = new HashSet<(string, string)>();
        foreach (var tech in _techs.Techs)
        {
            if (!unlockedTechs.Contains(tech.Id)) continue;
            foreach (var batch in tech.Batch)
                parts.Add(batch.PartId);
            foreach (var grade in tech.Grades)
            {
                parts.Add(grade.PartId);
                grades.Add((grade.PartId, grade.Grade));
            }
        }
        return (parts, grades);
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
/// <param name="Grade">The grade's id; <see langword="null"/> for a part without grades.</param>
/// <param name="Price">The price of one copy.</param>
/// <param name="Kind">Copies of the part, or one copy of a better grade of equipment.</param>
public sealed record ShopOffer(string PartId, string? Grade, Money Price, ShopOfferKind Kind);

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
