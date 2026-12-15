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

    private sealed class Unnamed : IValidation
    {
        public string Id => "test.unnamed";

        public string InterfacePart => "test.part";

        public int StreakLength => 1;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => throw new NotSupportedException();
    }
}
