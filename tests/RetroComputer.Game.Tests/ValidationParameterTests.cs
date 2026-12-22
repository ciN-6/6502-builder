using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Game.Persistence;
using RetroComputer.Game.Validations;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>
/// A validation with parameters: a success condition gives it values, which set its trial length and its judges; two
/// techs that give different values each have their own judge, trial and record, and the same values share them.
/// </summary>
public sealed class ValidationParameterTests : IDisposable
{
    private const string MetricId = "work-units-per-second";

    private static readonly MessageValidation Message = new();

    private static SuccessCondition On(string message, double threshold = 0) =>
        new(MessageValidation.ValidationId, MetricId, threshold, new ValidationValues([new("message", message)]));

    private static TechData Tech(string id, SuccessCondition condition) =>
        new($"test.{id}", $"test.tech.{id}", [], successConditions: [condition], source: $"{id}.json");

    /// <summary>A trial of 3000 microseconds of the meter.</summary>
    private static readonly TechData Short = Tech("short", On("abc"));

    /// <summary>A trial of 5000 microseconds.</summary>
    private static readonly TechData Long = Tech("long", On("abcde"));

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static LoopDriver Driver(params TechData[] techs)
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id, 1);
        return new LoopDriver(career, techs: new TechTree(techs, TestParts.Registry(), [Message]));
    }

    private static void PowerOn(LoopDriver driver)
    {
        driver.Send(command => new PlacePart(command, 7, TestParts.Meter.Id, null, default));
        driver.Send(command => new SetPower(command, On: true));
        driver.Slice();
    }

    [Fact]
    public void Values_tell_a_validation_apart_in_a_key_that_is_its_id_when_it_has_none()
    {
        Assert.Equal("core.nop", new SuccessCondition("core.nop", MetricId, 0).ValidationKey);
        Assert.Equal("test.message{message=\"abc\"}", On("abc").ValidationKey);
        Assert.Equal(On("abc").ValidationKey, On("abc", threshold: 5).ValidationKey);
        Assert.NotEqual(On("abc").ValidationKey, On("abd").ValidationKey);
        Assert.Equal(On("abc"), On("abc"));
        Assert.NotEqual(On("abc"), On("abd"));
        Assert.Equal(
            new ValidationValues([new("b", "2"), new("a", "1")]).KeyOf("test.v"),
            new ValidationValues([new("a", "1"), new("b", "2")]).KeyOf("test.v"));
    }

    [Fact]
    public void Two_techs_with_two_messages_have_two_trial_lengths_and_two_progressions()
    {
        var driver = Driver(Short, Long);
        PowerOn(driver);

        var snapshot = driver.Slice(TimeSpan.FromMilliseconds(2));

        Assert.Equal(2, driver.Loop.Runs.Count);
        var (first, second) = (snapshot.TrialOf(On("abc").ValidationKey), snapshot.TrialOf(On("abcde").ValidationKey));
        Assert.Equal((2000, 3000), (first.Progress, first.Length));
        Assert.Equal((2000, 5000), (second.Progress, second.Length));
    }

    [Fact]
    public void A_tech_that_succeeded_leaves_the_condition_of_the_other_alone()
    {
        var driver = Driver(Short, Long);
        PowerOn(driver);

        var snapshot = driver.Slice(TimeSpan.FromMilliseconds(4));

        Assert.True(driver.Career.HasSucceeded(Short));
        Assert.False(driver.Career.HasSucceeded(Long));
        Assert.False(driver.Career.IsConditionMet(Long.Id, Long.SuccessConditions[0]));
        var run = Assert.Single(driver.Loop.Runs);
        Assert.Equal(On("abcde").ValidationKey, run.Key);
        Assert.Equal(4000, snapshot.TrialOf(run.Key).Progress);
        Assert.Equal([new TechSucceeded(Short.Id, Short.NameKey)], driver.Events().OfType<TechSucceeded>());
        Assert.Equal([new RecordId(On("abc").ValidationKey, MetricId)], driver.Career.RecordsOf(Short.Id).Keys);
        Assert.Empty(driver.Career.RecordsOf(Long.Id));
    }

    [Fact]
    public void Each_tech_has_its_own_record_and_both_come_back_from_a_saved_career()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Driver(Short, Long);
        PowerOn(driver);
        driver.Slice(TimeSpan.FromMilliseconds(4));
        driver.Slice(TimeSpan.FromMilliseconds(2));

        data.SaveCareer("career-1", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var loaded = data.LoadCareer("career-1", TestParts.Registry());

        Assert.True(loaded.HasSucceeded(Short));
        Assert.True(loaded.HasSucceeded(Long));
        var records = loaded.RecordsOf(Short.Id).Concat(loaded.RecordsOf(Long.Id)).Select(pair => pair.Key).ToList();
        Assert.Equal([new RecordId(On("abc").ValidationKey, MetricId), new RecordId(On("abcde").ValidationKey, MetricId)], records);
        Assert.Equal(driver.Career.RecordsOf(Short.Id), loaded.RecordsOf(Short.Id));
        Assert.Equal(driver.Career.RecordsOf(Long.Id), loaded.RecordsOf(Long.Id));
    }

    [Fact]
    public void Techs_with_the_same_values_share_one_judge_and_one_trial()
    {
        var twin = Tech("twin", On("abc", threshold: 1e18));
        var driver = Driver(Short, twin);
        PowerOn(driver);

        var snapshot = driver.Slice(TimeSpan.FromMilliseconds(2));

        Assert.Single(driver.Loop.Runs);
        Assert.Single(snapshot.Trials.ToArray());
        Assert.Equal(2000, snapshot.TrialOf(On("abc").ValidationKey).Progress);
    }

    [Fact]
    public void A_hint_shows_the_gap_of_the_judge_of_the_tech_asked()
    {
        // The judge of a message with a bang breaks its trial at 500 microseconds a character.
        var (first, second) = (Tech("first", On("a!")), Tech("second", On("abc!")));
        var driver = Driver(first, second);
        PowerOn(driver);
        driver.Slice(TimeSpan.FromMilliseconds(3));

        Gap? Gap(TechData tech)
        {
            driver.Send(id => new AskHint(id, tech.Id));
            driver.Slice(TimeSpan.Zero);
            return Assert.Single(Assert.Single(driver.Events().OfType<HintGiven>()).Seen).LastGap;
        }

        Assert.Equal(new Gap("test.gap.message", 2, 1000), Gap(first));
        Assert.Equal(new Gap("test.gap.message", 4, 2000), Gap(second));
    }

    [Fact]
    public void A_validation_with_no_parameter_keeps_its_id_for_key_and_its_instance()
    {
        var plain = new PlainValidation();
        var tree = new TechTree([Tech("plain", new SuccessCondition(plain.Id, MetricId, 0))], new PartRegistry(), [plain, Message]);

        var instance = Assert.Single(tree.Validations);
        Assert.Equal((plain.Id, true), (instance.Key, ReferenceEquals(plain, instance.Validation)));
        Assert.True(tree.TryGetValidation(plain.Id, out _));
    }

    [Fact]
    public void An_unknown_parameter_is_a_load_error_naming_the_file()
    {
        var wrong = Tech("wrong", new SuccessCondition(
            MessageValidation.ValidationId, MetricId, 0, new ValidationValues([new("message", "abc"), new("colour", "red")])));

        var error = Assert.Throws<ModLoadException>(() => new TechTree([wrong], new PartRegistry(), [Message]));

        Assert.Equal("wrong.json", error.File);
        Assert.Contains("colour", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_parameter_given_to_a_validation_that_has_none_is_a_load_error_naming_the_file()
    {
        var wrong = Tech("wrong", new SuccessCondition(PlainValidation.ValidationId, MetricId, 0, new ValidationValues([new("message", "abc")])));

        var error = Assert.Throws<ModLoadException>(() => new TechTree([wrong], new PartRegistry(), [new PlainValidation()]));

        Assert.Equal("wrong.json", error.File);
        Assert.Contains("message", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_parameter_is_a_load_error_naming_the_file()
    {
        var wrong = Tech("wrong", new SuccessCondition(MessageValidation.ValidationId, MetricId, 0));

        var error = Assert.Throws<ModLoadException>(() => new TechTree([wrong], new PartRegistry(), [Message]));

        Assert.Equal("wrong.json", error.File);
        Assert.Contains("message", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_refused_value_is_a_load_error_naming_the_file_and_saying_why()
    {
        var wrong = Tech("wrong", On(""));

        var error = Assert.Throws<ModLoadException>(() => new TechTree([wrong], new PartRegistry(), [Message]));

        Assert.Equal("wrong.json", error.File);
        Assert.Contains(MessageValidation.EmptyReason, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_parameter_that_is_not_a_text_is_a_load_error_naming_the_file()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        var file = mods.Write("full", "techs/start.json", """
            { "id": "full.start", "nameKey": "full.tech.start",
              "successConditions": [ { "validation": "full.message", "metric": "work-units-per-second", "threshold": 0, "message": 12 } ] }
            """);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(file, error.File);
        Assert.Contains("message", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_success_condition_in_a_tech_file_carries_the_parameters_next_to_its_validation()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "techs/start.json", """
            { "id": "full.start", "nameKey": "full.tech.start",
              "successConditions": [ { "validation": "full.message", "metric": "work-units-per-second", "threshold": 0, "message": "Hello, \nworld!" } ] }
            """);

        var condition = Assert.Single(ModLoader.Load(mods.Path).Techs.Techs[0].SuccessConditions);

        Assert.Equal("full.message", condition.ValidationId);
        Assert.Equal("Hello, \nworld!", condition.Values["message"]);
        Assert.Equal("full.message{message=\"Hello, \\nworld!\"}", condition.ValidationKey);
    }

    [Fact]
    public void A_mod_s_validation_with_parameters_is_configured_by_the_techs_that_use_it()
    {
        using var mods = new TestMods();
        var assembly = typeof(ValidationParameterTests).Assembly.Location;
        mods.Write("shown", "mod.json", $$"""
            {
              "id": "shown", "version": "1.0.0", "contract": "{{TestMods.Contract}}", "dependencies": [],
              "assembly": "{{Path.GetFileName(assembly)}}", "class": "{{typeof(ShownMod).FullName}}"
            }
            """);
        File.Copy(assembly, Path.Combine(mods.Path, "shown", Path.GetFileName(assembly)));
        mods.Write("shown", "techs/one.json", """
            { "id": "shown.one", "nameKey": "shown.tech.one",
              "successConditions": [ { "validation": "shown.message", "metric": "work-units-per-second", "threshold": 0, "message": "ab" } ] }
            """);
        mods.Write("shown", "techs/two.json", """
            { "id": "shown.two", "nameKey": "shown.tech.two",
              "successConditions": [ { "validation": "shown.message", "metric": "work-units-per-second", "threshold": 0, "message": "abcd" } ] }
            """);

        var techs = ModLoader.Load(mods.Path).Techs;

        Assert.Equal(["shown.message{message=\"ab\"}", "shown.message{message=\"abcd\"}"], techs.Validations.Select(instance => instance.Key));
        Assert.Equal([2000, 4000], techs.Validations.Select(instance => instance.Validation.TrialLength));
    }

    [Fact]
    public void A_threshold_is_published_under_the_id_of_its_validation_and_a_rank_for_other_values()
    {
        var tech = new TechData(
            "test.thresholds", "test.tech.thresholds", [],
            successConditions: [On("abc", 5), On("abcde", 7), new SuccessCondition("test.plain", MetricId, 9)], source: "thresholds.json");
        var values = new NamedValues();

        GameValues.Publish(new PartRegistry(), new TechTree([tech], new PartRegistry(), [Message, new PlainValidation()]), values);

        Assert.Equal(5, values.TryGet("test.thresholds.threshold.test.message.work-units-per-second", out var first) ? first.Value : -1);
        Assert.Equal(7, values.TryGet("test.thresholds.threshold.test.message.work-units-per-second.2", out var second) ? second.Value : -1);
        Assert.Equal(9, values.TryGet("test.thresholds.threshold.test.plain.work-units-per-second", out var plain) ? plain.Value : -1);
    }

    public sealed class ShownMod : IModClass
    {
        public IReadOnlyList<IValidation> Validations { get; } = [new MessageValidation("shown.message")];
    }

    private sealed class PlainValidation : IValidation
    {
        public const string ValidationId = "test.plain";

        public string Id => ValidationId;

        public string InterfacePart => TestParts.Meter.Id;

        public int TrialLength => 1;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => throw new NotSupportedException();
    }

    /// <summary>
    /// Counts the microseconds of the meter's reading as work units, in a trial a thousand of them long for each
    /// character of its <c>message</c>; a message with a bang breaks its trial at 500 microseconds a character, once.
    /// </summary>
    public sealed class MessageValidation(string id = MessageValidation.ValidationId, string message = "") : IValidation
    {
        public const string ValidationId = "test.message";

        public const string EmptyReason = "the message is empty";

        public string Id => id;

        public string InterfacePart => TestParts.Meter.Id;

        public IReadOnlyList<string> Parameters { get; } = ["message"];

        public IValidation Configure(IReadOnlyDictionary<string, string> values) =>
            values["message"].Length == 0 ? throw new ArgumentException(EmptyReason) : new MessageValidation(id, values["message"]);

        public int TrialLength => message.Length * 1000;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => new Judge(message);

        private sealed class Judge(string message) : IJudge
        {
            private double _seen;

            public void Begin(IJudgeContext context)
            {
                _seen = context.Reading[1];
                context.StartTrial();
            }

            public void Observe(IJudgeContext context)
            {
                var ticks = context.Reading[1];
                if (ticks == _seen) return;
                _seen = ticks;
                if (message.Contains('!', StringComparison.Ordinal) && ticks == 500 * message.Length)
                {
                    context.Break(new Gap("test.gap.message", message.Length, (long)ticks));
                    return;
                }
                context.WorkUnit();
            }
        }
    }
}
