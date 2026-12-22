using RetroComputer.Game.Logic;

namespace RetroComputer.Game;

/// <summary>
/// The parts the player knows: those a tech of the career put on sale (<see cref="Shop"/>) and those in one of its builds or
/// its inventory; in the Sandbox, every part. The Datasheet picks the part it shows among them, and so does the Opcode
/// sheet. A part no mod gives any more is never listed, though the career may still hold it: it stays in the save, unused.
/// </summary>
public sealed class KnownParts
{
    private readonly PartRegistry _parts;
    private readonly Shop _shop;

    /// <param name="parts">The parts the game knows.</param>
    /// <param name="techs">The tech tree, whose unlocked techs put parts on sale.</param>
    public KnownParts(PartRegistry parts, TechTree techs)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(techs);
        _parts = parts;
        _shop = new Shop(parts, techs);
    }

    /// <summary>The ids of the parts known, each once, in the order of their ids.</summary>
    /// <param name="career">The career as its summary shows it: its unlocked techs and its inventory.</param>
    /// <param name="inBuilds">The ids of the parts standing in its builds.</param>
    /// <param name="sandbox">Whether the career is the Sandbox's, where every part is known.</param>
    public IReadOnlyList<string> Of(CareerSummary career, IEnumerable<string> inBuilds, bool sandbox = false)
    {
        ArgumentNullException.ThrowIfNull(career);
        ArgumentNullException.ThrowIfNull(inBuilds);

        var known = new HashSet<string>(StringComparer.Ordinal);
        if (sandbox)
        {
            known.UnionWith(_parts.Parts.Select(part => part.Data.Id));
        }
        else
        {
            known.UnionWith(_shop.Offers(career.UnlockedTechs).Select(offer => offer.PartId));
            known.UnionWith(career.Inventory.Keys.Select(copies => copies.PartId));
            known.UnionWith(inBuilds);
        }

        return [.. known.Where(id => _parts.TryGet(id, out _)).Order(StringComparer.Ordinal)];
    }
}
