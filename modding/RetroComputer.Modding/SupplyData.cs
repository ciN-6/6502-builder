namespace RetroComputer.Modding;

/// <summary>
/// A part that is a supply: what a powered breadboard's rails and a power module's pins are held at. Declared in the part's
/// data (<see cref="PartData.Supply"/>, or a grade's, <see cref="GradeData.Supply"/>), with no code. What it holds is the net
/// of each hole group it holds at a level (<see cref="HoleGroupData.Level"/>) and of each of its pins it drives strongly.
/// While a net it holds is also held at the other level by a supply, itself or another, it is overloaded: it carries
/// <see cref="ShortCircuitAmperes"/>, and burns out by the rule of <see cref="ElementOverload"/> with <see cref="MaxAmperes"/> for
/// its limit. A burnt supply holds nothing. They are values of the game, not of a datasheet.
/// </summary>
public sealed record SupplyData
{
    /// <param name="nameKey">The key of its translated name, whole and standing alone (<see cref="NameKey"/>).</param>
    /// <param name="maxAmperes">The most current it stands, in amperes.</param>
    /// <param name="shortCircuitAmperes">The current it carries while shorted, in amperes.</param>
    /// <exception cref="ArgumentOutOfRangeException">A current is not more than 0, or not finite.</exception>
    public SupplyData(string nameKey, double maxAmperes, double shortCircuitAmperes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        NameKey = nameKey;
        MaxAmperes = ElementOverload.CheckLimit(maxAmperes, nameof(maxAmperes));
        ShortCircuitAmperes = ElementOverload.CheckLimit(shortCircuitAmperes, nameof(shortCircuitAmperes));
    }

    /// <summary>
    /// The key of its translated name, such as "Power module supply". The name is whole, as it begins the announcement of its
    /// burn-out ("<em>Power module supply</em> burnt out: short circuit"): it says which part it belongs to.
    /// </summary>
    public string NameKey { get; }

    /// <summary>The most current it stands, in amperes: above it an overload builds up (<see cref="ElementOverload"/>).</summary>
    public double MaxAmperes { get; }

    /// <summary>The current it carries while a net it holds is held at the other level by a supply, in amperes.</summary>
    public double ShortCircuitAmperes { get; }
}
