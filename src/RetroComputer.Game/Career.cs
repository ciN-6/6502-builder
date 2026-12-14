using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// One game the player has going. For now: the main build on its workbench, the inventory, the money and
/// the unlocked techs. Once handed to the logic thread, only that thread touches it.
/// </summary>
public sealed class Career
{
    private readonly SortedSet<string> _unlockedTechs = new(StringComparer.Ordinal);

    /// <param name="money">The money it starts with.</param>
    public Career(Money money = default)
    {
        Money = money;
    }

    /// <summary>The workbench of the main build.</summary>
    public Workbench MainWorkbench { get; } = new();

    /// <summary>The parts owned but not placed.</summary>
    public Inventory Inventory { get; } = new();

    /// <summary>The money, exact to the cent; it may go negative.</summary>
    public Money Money { get; set; }

    /// <summary>The ids of the techs unlocked, which never lock again. Empty until techs exist.</summary>
    public IReadOnlyCollection<string> UnlockedTechs => _unlockedTechs;
}
