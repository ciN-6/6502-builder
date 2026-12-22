namespace RetroComputer.Modding.Tests;

/// <summary>What a validation and its metrics say of themselves, for the Tech tree to show their records.</summary>
public sealed class ValidationTests
{
    [Fact]
    public void A_validation_with_no_name_key_is_named_by_its_id()
    {
        IValidation validation = new Unnamed();

        Assert.Equal("test.unnamed", validation.NameKey);
    }

    [Fact]
    public void A_metric_s_values_are_written_as_its_value_key_says_or_by_its_id()
    {
        Assert.Equal("core.metric.work-units-per-second", Metric.WorkUnitsPerSecond.ValueKey);
        Assert.Equal("test.metric.latency", new Metric("latency", _ => 0, "test.metric.latency").ValueKey);
        Assert.Equal("latency", new Metric("latency", _ => 0).ValueKey);
    }

    [Fact]
    public void A_validation_has_no_parameter_by_default_and_is_its_own_configuration_for_no_value()
    {
        IValidation validation = new Unnamed();

        Assert.Empty(validation.Parameters);
        Assert.Same(validation, ValidationParameters.Configure(validation, new Dictionary<string, string>()));
    }

    [Fact]
    public void A_validation_with_no_parameter_refuses_a_value()
    {
        var error = Assert.Throws<ArgumentException>(() => ValidationParameters.Configure(new Unnamed(), new Dictionary<string, string> { ["message"] = "x" }));

        Assert.Contains("message", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_values_of_all_the_parameters_and_of_no_other_make_a_configured_validation_of_its_own()
    {
        var configured = ValidationParameters.Configure(new Parametered(), new Dictionary<string, string> { ["length"] = "5" });

        Assert.Equal(5, configured.TrialLength);
    }

    [Fact]
    public void A_missing_parameter_an_unknown_one_and_a_refused_value_are_each_an_error_that_says_why()
    {
        var validation = new Parametered();

        Assert.Contains("length", Assert.Throws<ArgumentException>(() => ValidationParameters.Configure(validation, new Dictionary<string, string>())).Message, StringComparison.Ordinal);
        Assert.Contains("width", Assert.Throws<ArgumentException>(() => ValidationParameters.Configure(
            validation, new Dictionary<string, string> { ["length"] = "5", ["width"] = "1" })).Message, StringComparison.Ordinal);
        Assert.Contains("not a number", Assert.Throws<ArgumentException>(() => ValidationParameters.Configure(
            validation, new Dictionary<string, string> { ["length"] = "five" })).Message, StringComparison.Ordinal);
    }

    private sealed class Parametered(int length = 1) : IValidation
    {
        public string Id => "test.parametered";

        public string InterfacePart => "test.part";

        public IReadOnlyList<string> Parameters { get; } = ["length"];

        public IValidation Configure(IReadOnlyDictionary<string, string> values) =>
            int.TryParse(values["length"], out var parsed) ? new Parametered(parsed) : throw new ArgumentException("the length is not a number.");

        public int TrialLength => length;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => throw new NotSupportedException();
    }

    private sealed class Unnamed : IValidation
    {
        public string Id => "test.unnamed";

        public string InterfacePart => "test.part";

        public int TrialLength => 1;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => throw new NotSupportedException();
    }
}
