namespace RetroComputer.Modding;

/// <summary>
/// How a pin of a figure stands against what its tech expects it to be joined to (an expected connection): the colour a
/// pinout draws its lead in. Decided from the Nets alone, never from levels.
/// </summary>
public enum PinState
{
    /// <summary>Not decided yet: the part is not placed, nothing is joined to the pin, the connection is started but incomplete, or the tech declares nothing for it.</summary>
    Pending,

    /// <summary>Every connection declared for the pin is there, and none is forbidden.</summary>
    Right,

    /// <summary>A connection is forbidden, or the pin is joined only to what the tech does not expect.</summary>
    Wrong,
}
