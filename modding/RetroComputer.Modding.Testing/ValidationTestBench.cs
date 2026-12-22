namespace RetroComputer.Modding.Testing;

/// <summary>
/// The validation test bench: what a mod's tests use to check how its validation takes the parameters a tech's
/// success condition gives it, by the contract's rule (<see cref="ValidationParameters"/>), as the game does when it
/// loads the techs.
/// </summary>
public static class ValidationTestBench
{
    /// <summary>The validation for these values, with its own trial length and judges.</summary>
    /// <exception cref="ArgumentException">An unknown or a missing parameter, or values the validation refuses; the message says why.</exception>
    public static IValidation Configure(IValidation validation, params (string Name, string Value)[] values) =>
        ValidationParameters.Configure(validation, values.ToDictionary(pair => pair.Name, pair => pair.Value, StringComparer.Ordinal));
}
