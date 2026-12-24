using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>When the logic loop saves the career played, and how it opens a saved one.</summary>
public sealed class CareerSavingTests : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(2);

    private readonly TemporaryFolder _folder = new();
    private readonly DataFolder _data;

    public CareerSavingTests()
    {
        _data = new DataFolder(_folder.Path);
    }

    public void Dispose() => _folder.Dispose();

    private string CareerFile => _data.CareerFile("career-1");

    [Fact]
    public void A_career_that_changed_is_saved_once_the_interval_has_passed()
    {
        var driver = new LoopDriver(data: _data, saveInterval: Interval);
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Slice();

        driver.Slice(Interval - TimeSpan.FromSeconds(1));
        Assert.False(File.Exists(CareerFile));

        driver.Slice(TimeSpan.FromSeconds(1));
        Assert.True(File.Exists(CareerFile));
        Assert.Equal(1, _data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build.PartCount);
    }

    [Fact]
    public void A_chip_moved_to_a_board_placed_after_it_comes_back_planted_there()
    {
        const int Chip = 2, SecondBoard = 3;
        var driver = new LoopDriver(data: _data, saveInterval: Interval);
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Chip, TestParts.High.Id, null, default,
            [new(1, LoopDriver.Board, "a1"), new(2, LoopDriver.Board, "c1")]));
        driver.Send(id => new PlacePart(id, SecondBoard, TestParts.Board.Id, null, new WorkbenchPoint(1000, 0)));
        driver.Send(id => new MovePart(id, Chip, new WorkbenchPoint(1000, 0), [new(1, SecondBoard, "a1"), new(2, SecondBoard, "c1")]));
        driver.Slice();
        Assert.Empty(driver.Events());

        driver.Slice(Interval);
        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetPart(Chip, out var chip));
        Assert.Equal([new PlantedPin(1, SecondBoard, "a1"), new PlantedPin(2, SecondBoard, "c1")], chip.PlantedPins);
        Assert.Equal(Chip, loaded.Occupant(SecondBoard, "a1"));
    }

    [Fact]
    public void A_career_that_did_not_change_is_not_written_again()
    {
        var driver = new LoopDriver(data: _data, saveInterval: Interval);
        driver.Slice(Interval);
        var written = File.GetLastWriteTimeUtc(CareerFile);
        File.Delete(CareerFile);

        driver.Slice(Interval);
        driver.Slice(Interval);

        Assert.False(File.Exists(CareerFile));
        Assert.NotEqual(default, written);
    }

    [Fact]
    public void Switched_off_with_changes_unsaved_the_loop_wakes_in_time_to_save_them()
    {
        var driver = new LoopDriver(data: _data, saveInterval: Interval);
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));

        var wait = driver.Loop.RunSlice();

        Assert.Equal(Interval, wait);
        driver.Clock.Advance(wait);
        Assert.Equal(Timeout.InfiniteTimeSpan, driver.Loop.RunSlice());
        Assert.True(File.Exists(CareerFile));
    }

    [Fact]
    public void Unlocking_a_tech_saves_the_career_at_once()
    {
        var driver = new LoopDriver(techs: TestTechs.Tree(TestTechs.Validated), data: _data, saveInterval: Interval);
        driver.Slice();

        Assert.Equal(["test.validated"], _data.LoadCareer("career-1", TestParts.Registry()).UnlockedTechs);
    }

    [Fact]
    public void Quitting_cuts_the_power_and_saves_the_career()
    {
        var driver = new LoopDriver(data: _data, saveInterval: Interval);
        driver.PlaceInverterCircuit();
        driver.Send(id => new SetPower(id, On: true));
        Assert.True(driver.Slice().IsPowered);

        driver.Loop.Quit();

        Assert.False(driver.Slice().IsPowered);
        Assert.Equal(3, _data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build.PartCount);
    }

    [Fact]
    public void The_logic_thread_saves_the_career_when_it_stops()
    {
        using (var thread = new LogicThread(TestParts.Registry(), TestParts.Career(), data: _data))
            thread.Send(new SetDrawerLayout(1, new DrawerLayout([DrawerState.Single(DrawerSide.Left, ["core.shop"], "core.shop", true, 300)])));

        Assert.Equal("core.shop", _data.LoadCareer("career-1", TestParts.Registry()).DrawerLayout?.Drawers[0].Groups[0].ActivePanel);
    }

    [Fact]
    public void A_new_career_takes_the_place_of_the_one_played_which_is_saved_first_under_its_own_id()
    {
        var driver = LoopDriver.WithoutCareer(data: _data);
        driver.Send(id => new NewCareer(id));
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Send(id => new NewCareer(id));
        driver.Slice();
        driver.Loop.Quit();

        Assert.Equal(["career-1", "career-2"], _data.ListCareers().Select(career => career.Id).Order());
        Assert.Equal(1, _data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build.PartCount);
        Assert.Equal(0, _data.LoadCareer("career-2", TestParts.Registry()).MainWorkbench.Build.PartCount);
    }

    [Fact]
    public void An_opened_career_comes_back_switched_off_with_its_build_its_layout_and_its_seed_to_replay()
    {
        var layout = new DrawerLayout([DrawerState.Single(DrawerSide.Right, ["core.tech"], "core.tech", false, 500)]);
        var first = new LoopDriver(newSeed: () => 77, data: _data);
        first.PlaceInverterCircuit();
        first.Send(id => new SetPower(id, On: true));
        first.Send(id => new SetDrawerLayout(id, layout));
        first.Send(id => new SetInstructionPanel(id, new InstructionPanelState("core.clock", ["core.reset"])));
        first.Send(id => new SetOpcodeSheetPanel(id, new OpcodeSheetPanelState("core.w65c02s", OpcodeSheetMode.Grid)));
        var before = first.Slice();
        first.Loop.Quit();

        var driver = LoopDriver.WithoutCareer(data: _data, newSeed: () => 99);
        var open = driver.Send(id => new OpenCareer(id, "career-1"));
        var opened = driver.Slice();

        Assert.False(opened.IsPowered);
        Assert.Equal(77UL, opened.Seed);
        Assert.Equal(3, opened.Topology.Parts.Length);
        Assert.Equal(before.Career.Inventory, opened.Career.Inventory);
        Assert.Equal(before.Career.Money, opened.Career.Money);
        var events = driver.Events();
        var careerOpened = Assert.IsType<CareerOpened>(Assert.Single(events));
        Assert.Equal((open, "career-1"), (careerOpened.CommandId, careerOpened.CareerId));
        Assert.Equal("core.tech", careerOpened.DrawerLayout?.Drawers[0].Groups[0].ActivePanel);
        Assert.Equal("core.clock", careerOpened.InstructionPanel?.ShownTech);
        Assert.Equal(["core.reset"], careerOpened.InstructionPanel!.NewTechs);
        Assert.Equal(new OpcodeSheetPanelState("core.w65c02s", OpcodeSheetMode.Grid), careerOpened.OpcodeSheetPanel);

        driver.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        driver.Slice();
        Assert.Equal(new PoweredOn(77, Replayed: true), Assert.Single(driver.Events()));
    }

    [Fact]
    public void A_debt_and_the_copies_at_each_grade_come_back_with_the_career()
    {
        var shop = new TechData(
            "test.shop", "test.tech.shop", [],
            successConditions: [new SuccessCondition("test.shop.validation", "work-units-per-second", 0)],
            unlockedParts: [new UnlockedPart(TestParts.Lever.Id, "pro")], source: "shop.json");
        var follower = TestTechs.Follower(shop);
        var techs = TestTechs.Tree(shop, follower);
        var firstCareer = new Career(new Money(100));
        firstCareer.RestoreUnlocked(follower.Id);
        firstCareer.Inventory.Add(TestParts.Lever.Id, "basic");
        var first = new LoopDriver(firstCareer, techs: techs, data: _data);
        first.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var before = first.Slice();
        Assert.Equal(new Money(-800), before.Career.Money);
        first.Loop.Quit();

        var driver = LoopDriver.WithoutCareer(techs: techs, data: _data);
        driver.Send(id => new OpenCareer(id, "career-1"));
        var opened = driver.Slice();

        Assert.Equal(new Money(-800), opened.Career.Money);
        Assert.Equal(1, opened.Career.Copies(TestParts.Lever.Id, "pro"));
        Assert.Equal(1, opened.Career.Copies(TestParts.Lever.Id, "basic"));
    }

    [Fact]
    public void Opening_the_career_played_keeps_what_changed_since_its_last_save()
    {
        var driver = LoopDriver.WithoutCareer(data: _data);
        driver.Send(id => new NewCareer(id));
        driver.Slice();
        driver.Loop.Quit();
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Send(id => new OpenCareer(id, "career-1"));

        var opened = driver.Slice();

        Assert.Single(opened.Topology.Parts);
        Assert.IsType<CareerOpened>(Assert.Single(driver.Events()));
    }

    [Fact]
    public void A_career_saved_by_a_newer_game_is_refused_the_one_played_stays_and_its_file_is_left_untouched()
    {
        var newer = _folder.Write("saves/career-7/career.json", """{ "schemaVersion": 99, "mode": "career", "future": true }""");
        var driver = LoopDriver.WithoutCareer(data: _data);
        driver.Send(id => new NewCareer(id));
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));

        var open = driver.Send(id => new OpenCareer(id, "career-7"));
        var after = driver.Slice();
        driver.Loop.Quit();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events()));
        Assert.Equal((open, RejectionKeys.SaveNewer), (rejected.CommandId, rejected.MessageKey));
        Assert.Single(after.Topology.Parts);
        Assert.Equal("""{ "schemaVersion": 99, "mode": "career", "future": true }""", File.ReadAllText(newer));
        Assert.False(File.Exists(newer + ".bak"));
    }

    [Fact]
    public void With_no_data_folder_nothing_is_saved_and_no_career_opens()
    {
        var driver = LoopDriver.WithoutCareer();
        var open = driver.Send(id => new OpenCareer(id, "career-1"));
        driver.Slice();

        Assert.Equal(new Rejected(open, RejectionKeys.NoSuchCareer, [EventArgument.Raw("career", "career-1")]).MessageKey,
            Assert.IsType<Rejected>(Assert.Single(driver.Events())).MessageKey);
        Assert.False(Directory.Exists(_data.SavesFolder));
    }

    [Fact]
    public void A_save_the_disk_refuses_is_told_and_the_game_goes_on()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "saves"), "a file where the folder should be");
        var driver = new LoopDriver(data: _data, saveInterval: Interval);
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Slice(Interval);

        var failed = Assert.IsType<SaveFailed>(Assert.Single(driver.Events()));
        Assert.Equal(SaveFailed.DiskRefusedKey, failed.MessageKey);
        Assert.Single(driver.Slice().Topology.Parts);
    }

    [Fact]
    public void A_seed_drawn_at_power_on_is_kept_with_the_workbench()
    {
        var driver = new LoopDriver(newSeed: () => 5, data: _data);
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        driver.Loop.Quit();

        Assert.Equal(5UL, _data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.LastSeed);
        Assert.Equal(new Money(10_000), _data.LoadCareer("career-1", TestParts.Registry()).Money);
    }
}
