namespace RetroComputer.Modding.Testing.Tests;

/// <summary>The validation test bench: the contract's rule for a validation's parameters, as a mod's tests use it.</summary>
public sealed class ValidationTestBenchTests
{
    [Fact]
    public void A_validation_is_configured_by_its_values_as_the_game_does()
    {
        var configured = ValidationTestBench.Configure(new Repeated(), ("count", "4"));

        Assert.Equal(4, configured.TrialLength);
    }

    [Fact]
    public void A_missing_unknown_or_refused_value_is_an_error_that_says_why()
    {
        var validation = new Repeated();

        Assert.Contains("count", Assert.Throws<ArgumentException>(() => ValidationTestBench.Configure(validation)).Message, StringComparison.Ordinal);
        Assert.Contains("size", Assert.Throws<ArgumentException>(() => ValidationTestBench.Configure(validation, ("count", "4"), ("size", "1"))).Message, StringComparison.Ordinal);
        Assert.Contains("at least one", Assert.Throws<ArgumentException>(() => ValidationTestBench.Configure(validation, ("count", "0"))).Message, StringComparison.Ordinal);
    }

    private sealed class Repeated(int count = 1) : IValidation
    {
        public string Id => "test.repeated";

        public string InterfacePart => "test.part";

        public IReadOnlyList<string> Parameters { get; } = ["count"];

        public IValidation Configure(IReadOnlyDictionary<string, string> values) =>
            int.Parse(values["count"], System.Globalization.CultureInfo.InvariantCulture) is var parsed and > 0
                ? new Repeated(parsed)
                : throw new ArgumentException("the count is at least one.");

        public int TrialLength => count;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => throw new NotSupportedException();
    }
}
