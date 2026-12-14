namespace RetroComputer.Modding;

/// <summary>An amount of money, such as a part's price, in cents. Whole cents keep sums exact.</summary>
/// <param name="Cents">The amount, in hundredths of the game's currency.</param>
public readonly record struct Money(long Cents);
