using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>Small techs written for the rules layer's tests, over the test parts.</summary>
internal static class TestTechs
{
    /// <summary>No unlock condition: a board and two wires, and 20.00.</summary>
    public static readonly TechData Start = new(
        "test.start", "test.tech.start",
        unlockConditions: [],
        batch: [new(TestParts.Board.Id, 1), new(TestParts.Wire.Id, 2)],
        money: new Money(2000),
        source: "test/techs/start.json");

    /// <summary>Unlocked once a High and a Low part have both been placed: an inverter and 5.00.</summary>
    public static readonly TechData HighAndLow = new(
        "test.high-and-low", "test.tech.high-and-low",
        unlockConditions: [new PartPlaced(TestParts.High.Id), new PartPlaced(TestParts.Low.Id)],
        batch: [new(TestParts.Inverter.Id, 1)],
        money: new Money(500),
        source: "test/techs/high-and-low.json");

    /// <summary>Carries a validation, and unlocks on nothing yet.</summary>
    public static readonly TechData Validated = new(
        "test.validated", "test.tech.validated",
        unlockConditions: [new PartPlaced(TestParts.Inverter.Id)],
        validations: ["test.count"],
        source: "test/techs/validated.json");

    /// <summary>Waits for a record of the validation of <see cref="Validated"/>.</summary>
    public static readonly TechData Recorded = new(
        "test.recorded", "test.tech.recorded",
        unlockConditions: [new RecordThreshold("test.count", "work-units-per-second", 0)],
        source: "test/techs/recorded.json");

    /// <summary>
    /// A tech that follows <paramref name="tech"/> in the tech tree, so that unlocking it completes <paramref name="tech"/>:
    /// it waits for a record of the validation <paramref name="tech"/> carries, which <c>&lt;id&gt;.validation</c> must name.
    /// </summary>
    public static TechData Follower(TechData tech) => new(
        tech.Id + ".follower", "test.tech.follower",
        unlockConditions: [new RecordThreshold(tech.Id + ".validation", "work-units-per-second", 0)],
        source: "test/techs/follower.json");

    public static TechTree Tree(params TechData[] techs) => new(techs, TestParts.Registry());
}
