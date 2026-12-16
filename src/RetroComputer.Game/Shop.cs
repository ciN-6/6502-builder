using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// What the career can buy, and the rules of buying it. A part is sold once an unlocked tech's batch holds it, at its
/// first grade; a better grade once an unlocked tech makes it available (<see cref="TechData.Grades"/>). Parts may be
/// bought into debt; a better grade of equipment only out of a positive balance, once, and the career keeps it.
/// Amounts are whole cents.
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
    /// What is for sale, in the order of the parts' ids: each part available at the grades it is sold at (for
    /// equipment, the grade owned, or its first), then each better grade of equipment not yet owned.
    /// </summary>
    /// <param name="unlockedTechs">The ids of the techs the career unlocked.</param>
    /// <param name="equipmentGrades">The grade of each piece of equipment the career owns, by part id.</param>
    public IReadOnlyList<ShopOffer> Offers(IReadOnlyCollection<string> unlockedTechs, IReadOnlyDictionary<string, string> equipmentGrades)
    {
        ArgumentNullException.ThrowIfNull(unlockedTechs);
        ArgumentNullException.ThrowIfNull(equipmentGrades);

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

            var owned = data.IsEquipment ? OwnedIndex(data, equipmentGrades) : -1;
            var copiesAt = data.IsEquipment ? Math.Max(owned, 0) : -1;
            for (var index = 0; index < data.Grades.Count; index++)
            {
                var grade = data.Grades[index];
                if (index > 0 && !grades.Contains((partId, grade.Id))) continue;
                if (!data.IsEquipment)
                    offers.Add(new ShopOffer(partId, grade.Id, grade.Price, ShopOfferKind.Copies));
                else if (index == copiesAt)
                    offers.Add(new ShopOffer(partId, grade.Id, grade.Price, ShopOfferKind.Copies));
                else if (index > copiesAt)
                    offers.Add(new ShopOffer(partId, grade.Id, grade.Price, ShopOfferKind.EquipmentGrade));
            }
        }
        return offers;
    }

    /// <summary>
    /// Buys <paramref name="quantity"/> copies of a part at a grade, or a better grade of equipment, for the career:
    /// copies go into its inventory and their price comes out of its money, even into debt; a better grade of
    /// equipment is bought once, out of a positive balance, and the career keeps it, its copies placed at it from then on.
    /// </summary>
    /// <returns>Why it is refused, with nothing changed; <see langword="null"/> once bought.</returns>
    internal Refusal? Buy(Career career, string partId, string? grade, int quantity)
    {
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
        if (quantity < 1 || quantity > MaxQuantity)
            return new(RejectionKeys.QuantityOutOfRange, EventArgument.Integer("max", MaxQuantity));

        var price = grade is null ? data.Price : data.Grades[index].Price;
        if (data.IsEquipment && grade is not null)
        {
            var owned = OwnedIndex(data, career.EquipmentGrades);
            if (index > Math.Max(owned, 0))
                return BuyGrade(career, partId, grade, price, quantity, name);
            if (index < owned)
                return new(RejectionKeys.GradeOwned, name, EventArgument.Raw("grade", grade));
            if (owned < 0)
                career.OwnGrade(partId, grade);
        }

        career.Inventory.Add(partId, quantity);
        career.Money = new Money(career.Money.Cents - (price.Cents * quantity));
        return null;
    }

    /// <summary>A better grade of equipment: once, out of a positive balance; no copy comes with it.</summary>
    private static Refusal? BuyGrade(Career career, string partId, string grade, Money price, int quantity, EventArgument name)
    {
        if (quantity != 1)
            return new(RejectionKeys.QuantityOutOfRange, EventArgument.Integer("max", 1));
        if (career.Money.Cents <= 0)
            return new(RejectionKeys.MoneyNotPositive, name);
        career.OwnGrade(partId, grade);
        career.Money = new Money(career.Money.Cents - price.Cents);
        return null;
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

    private static int OwnedIndex(PartData data, IReadOnlyDictionary<string, string> equipmentGrades) =>
        equipmentGrades.TryGetValue(data.Id, out var owned) ? IndexOf(data, owned) : -1;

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
/// <param name="Price">The price of one copy, or of the grade.</param>
/// <param name="Kind">Copies of the part, or a better grade of equipment.</param>
public sealed record ShopOffer(string PartId, string? Grade, Money Price, ShopOfferKind Kind);

/// <summary>What buying a <see cref="ShopOffer"/> gives.</summary>
public enum ShopOfferKind
{
    /// <summary>Copies of the part, into the inventory; they may be bought into debt.</summary>
    Copies,

    /// <summary>A better grade of equipment, bought once out of a positive balance and kept by the career.</summary>
    EquipmentGrade,
}

/// <summary>Why the rules refuse a command: the key of the reason and its arguments.</summary>
internal sealed record Refusal(string Key, params EventArgument[] Arguments);
