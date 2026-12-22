using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>Small techs written for the rules layer's tests, over the test parts.</summary>
internal static class TestTechs
{
    /// <summary>No unlock condition: a board and a wire on sale as soon as it unlocks, and 20.00.</summary>
    public static readonly TechData Start = new(
        "test.start", "test.tech.start",
        unlockConditions: [],
        unlockedParts: [new(TestParts.Board.Id, Sale: SaleMoment.Unlock), new(TestParts.Wire.Id, Sale: SaleMoment.Unlock)],
        money: new Money(2000),
        source: "test/techs/start.json");

    /// <summary>Carries a validation, with no unlock condition.</summary>
    public static readonly TechData Validated = new(
        "test.validated", "test.tech.validated",
        unlockConditions: [],
        successConditions: [new SuccessCondition("test.count", "work-units-per-second", 0)],
        source: "test/techs/validated.json");

    /// <summary>Waits for <see cref="Validated"/> to succeed.</summary>
    public static readonly TechData Recorded = new(
        "test.recorded", "test.tech.recorded",
        unlockConditions: [new SucceededTech(Validated.Id)],
        source: "test/techs/recorded.json");

    /// <summary>Unlocked once <see cref="Validated"/> has succeeded: an inverter on sale and 5.00.</summary>
    public static readonly TechData HighAndLow = new(
        "test.high-and-low", "test.tech.high-and-low",
        unlockConditions: [new SucceededTech(Validated.Id)],
        unlockedParts: [new(TestParts.Inverter.Id, Sale: SaleMoment.Unlock)],
        money: new Money(500),
        source: "test/techs/high-and-low.json");

    /// <summary>
    /// A tech that follows <paramref name="tech"/> in the tech tree, so that unlocking it completes <paramref name="tech"/>:
    /// it waits for <paramref name="tech"/> to succeed, so that it needs a success condition.
    /// </summary>
    public static TechData Follower(TechData tech) => new(
        tech.Id + ".follower", "test.tech.follower",
        unlockConditions: [new SucceededTech(tech.Id)],
        source: "test/techs/follower.json");

    public static TechTree Tree(params TechData[] techs) => new(techs, TestParts.Registry());
}
