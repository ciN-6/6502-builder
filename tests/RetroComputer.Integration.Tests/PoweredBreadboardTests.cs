using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The powered grade of the core Breadboard, played through the three channels on the real logic thread with the core mod:
/// its rails hold 5 V and ground while the workbench is on, a chip takes its power from them, and it counts as a breadboard.
/// </summary>
public sealed class PoweredBreadboardTests : IDisposable
{
    private const int Board = 1, Other = 2, Cpu = 3, Power = 4;

    // The CPU straddles the groove from column 10: pins 1-20 along row g (columns 10-29), pins 21-40 back along row f.
    private const int Column = 10;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private static Career CareerWith(int boards, int wires = 10, params string[] more)
    {
        var career = new Career();
        career.Inventory.Add("core.breadboard", "powered", boards);
        career.Inventory.Add("core.wire", wires);
        foreach (var part in more)
            career.Inventory.Add(part);
        return career;
    }

    private static void Wire(FakeClient client, int id, int fromBoard, string from, int toBoard, string to) =>
        client.Send(command => new AddWire(command, id, "core.wire", null, CircuitPoint.AtHole(fromBoard, from), CircuitPoint.AtHole(toBoard, to)));

    private static NetValue ValueAt(Snapshot snapshot, int board, string hole)
    {
        var net = snapshot.Topology.NetOf(CircuitPoint.AtHole(board, hole));
        return net < 0 ? NetValue.Z : snapshot.NetValues[net];
    }

    private static int Pin(string name)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.w65c02s", out var cpu));
        return cpu.Data.Pins.Single(pin => pin.Name == name).Number;
    }

    private static void PlaceCpu(FakeClient client, string plus, string minus)
    {
        client.Send(id => new PlacePart(id, Board, "core.breadboard", "powered", default));
        client.Send(id => new PlacePart(id, Cpu, "core.w65c02s", null, default,
            [.. Enumerable.Range(1, 40).Select(pin => new PlantedPin(pin, Board, pin <= 20 ? $"g{Column + pin - 1}" : $"f{Column + 40 - pin}"))]));
        var wire = 10;
        void Tie(string pinName, string rail)
        {
            var pin = Pin(pinName);
            var hole = pin <= 20 ? $"l{Column + pin - 1}" : $"a{Column + 40 - pin}";
            Wire(client, wire++, Board, hole, Board, rail);
        }
        Tie("VDD", plus + "2");
        Tie("VSS", minus + "2");
        Tie("RDY", plus + "3");
        Tie("IRQB", plus + "4");
        Tie("NMIB", plus + "5");
        Tie("BE", plus + "6");
        Tie("SOB", plus + "7");
    }

    [Theory]
    [InlineData("bp", "bn")]
    [InlineData("tp", "tn")]
    public void A_chip_wired_to_the_rails_of_the_powered_board_runs_without_a_power_module_on_either_pair_of_rails(string plus, string minus)
    {
        using var client = new FakeClient(CoreMod.Loaded, CareerWith(1, wires: 7, "core.w65c02s"));
        client.WaitFor(_ => true);

        PlaceCpu(client, plus, minus);
        client.Send(id => new SetPower(id, On: true));
        var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);

        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Empty(client.Events.OfType<ShortCircuit>());
        Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(on, Cpu, Pin("VDD")));
        Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(on, Cpu, Pin("RDY")));
        Assert.Equal(NetValue.Strong0, FakeClient.ValueAtPin(on, Cpu, Pin("VSS")));
        Assert.DoesNotContain(on.Topology.Parts, part => part.Part.PartId == "core.power-module");
    }

    [Fact]
    public void A_dip_straddles_the_groove_between_rows_f_and_g_each_pin_in_a_strip_of_its_own()
    {
        using var client = new FakeClient(CoreMod.Loaded, CareerWith(1, wires: 7, "core.w65c02s"));
        client.WaitFor(_ => true);

        PlaceCpu(client, "bp", "bn");
        var built = client.WaitForAllCommands();

        Assert.Empty(client.Events.OfType<Rejected>());
        var cpu = built.Topology.Parts.Single(part => part.Part.Id == Cpu);
        Assert.NotEqual(cpu.NetOfPin[0], cpu.NetOfPin[39]);
        Assert.Equal(35, cpu.NetOfPin.Distinct().Count());  // the six pins tied to the + rail share its net
        Assert.Equal(built.Topology.NetOf(CircuitPoint.AtHole(Board, "g10")), cpu.NetOfPin[0]);
        Assert.Equal(built.Topology.NetOf(CircuitPoint.AtHole(Board, "f10")), cpu.NetOfPin[39]);
    }

    [Fact]
    public void Switched_off_the_rails_are_held_at_no_level_and_switched_on_the_plus_ones_are_at_5_V_and_the_minus_ones_at_ground()
    {
        using var client = new FakeClient(CoreMod.Loaded, CareerWith(1));
        client.WaitFor(_ => true);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", "powered", default));

        var off = client.WaitForAllCommands();
        client.Send(id => new SetPower(id, On: true));
        var on = client.WaitForAllCommands(snapshot => snapshot.IsPowered && snapshot.SimulatedTime > 0);
        client.Send(id => new SetPower(id, On: false));
        var off2 = client.WaitForAllCommands(snapshot => !snapshot.IsPowered);

        foreach (var hole in new[] { "tp1", "tp50", "bp25" })
        {
            Assert.Equal(NetValue.Z, ValueAt(off, Board, hole));
            Assert.Equal(NetValue.Strong1, ValueAt(on, Board, hole));
            Assert.Equal(NetValue.Z, ValueAt(off2, Board, hole));
        }
        foreach (var hole in new[] { "tn1", "tn50", "bn25" })
        {
            Assert.Equal(NetValue.Z, ValueAt(off, Board, hole));
            Assert.Equal(NetValue.Strong0, ValueAt(on, Board, hole));
            Assert.Equal(NetValue.Z, ValueAt(off2, Board, hole));
        }
    }

    [Fact]
    public void The_six_holes_of_a_strip_share_a_net_and_the_two_strips_of_a_column_do_not()
    {
        using var client = new FakeClient(CoreMod.Loaded, CareerWith(1, wires: 3));
        client.WaitFor(_ => true);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", "powered", default));
        Wire(client, 10, Board, "a7", Board, "tp1");
        Wire(client, 11, Board, "l7", Board, "tn1");
        Wire(client, 12, Board, "a8", Board, "tp2");
        var built = client.WaitForAllCommands();

        int Net(string hole) => built.Topology.NetOf(CircuitPoint.AtHole(Board, hole));
        Assert.All("bcdef", row => Assert.Equal(Net("a7"), Net($"{row}7")));
        Assert.All("hijkl", row => Assert.Equal(Net("g7"), Net($"{row}7")));
        Assert.NotEqual(Net("a7"), Net("g7"));
        Assert.NotEqual(Net("a7"), Net("g7"));
        Assert.Equal(Net("a7"), Net("tp1"));
        Assert.Equal(Net("g7"), Net("tn1"));
        Assert.Equal(12, built.Topology.Parts.Single().Data.HolesAt("powered").Count(hole => hole.Name.EndsWith('7') && hole.Name.Length == 2));
    }

    [Fact]
    public void A_power_module_the_right_way_round_or_two_powered_boards_joined_plus_to_plus_and_minus_to_minus_make_no_short_circuit()
    {
        using var client = new FakeClient(CoreMod.Loaded, CareerWith(2, wires: 4, "core.power-module"));
        client.WaitFor(_ => true);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", "powered", default));
        client.Send(id => new PlacePart(id, Other, "core.breadboard", "powered", new WorkbenchPoint(0, 3000)));
        client.Send(id => new PlacePart(id, Power, "core.power-module", null, new WorkbenchPoint(-300, 0)));
        client.Send(id => new AddWire(id, 20, "core.wire", null, CircuitPoint.AtPin(Power, 1), CircuitPoint.AtHole(Board, "tp1")));
        client.Send(id => new AddWire(id, 21, "core.wire", null, CircuitPoint.AtPin(Power, 2), CircuitPoint.AtHole(Board, "tn1")));
        Wire(client, 22, Board, "bp1", Other, "tp1");
        Wire(client, 23, Board, "bn1", Other, "tn1");
        client.Send(id => new SetPower(id, On: true));
        var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
        client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > on.SimulatedTime);

        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Empty(client.Events.OfType<ShortCircuit>());
        Assert.Equal(NetValue.Strong1, ValueAt(on, Other, "bp9"));
        Assert.Equal(NetValue.Strong0, ValueAt(on, Other, "bn9"));
    }

    [Fact]
    public void Joining_a_plus_rail_to_a_minus_rail_is_a_short_circuit()
    {
        using var client = new FakeClient(CoreMod.Loaded, CareerWith(1, wires: 1));
        client.WaitFor(_ => true);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", "powered", default));
        Wire(client, 10, Board, "tp1", Board, "bn1");
        client.Send(id => new SetPower(id, On: true));
        var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
        client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > on.SimulatedTime);

        Assert.NotEmpty(client.Events.OfType<ShortCircuit>());
    }

    [Fact]
    public void A_powered_board_counts_as_the_breadboard_a_tech_asks_to_place_so_buying_what_is_missing_buys_no_other()
    {
        var career = new Career();
        career.Inventory.Add("core.breadboard", "powered");
        using var client = new FakeClient(CoreMod.Loaded, career);
        client.WaitFor(_ => true);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", "powered", default));
        client.WaitForAllCommands();

        client.Send(id => new BuyMissingParts(id, "core.hard-wired-nop"));
        var bought = client.WaitForAllCommands();

        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Equal(0, bought.Career.Copies("core.breadboard"));
        Assert.Equal(1, bought.Career.Copies("core.power-module"));
        Assert.Equal(1, bought.Topology.Parts.Count(part => part.Part.PartId == "core.breadboard" && part.Part.Grade == "powered"));
    }

    [Fact]
    public void The_powered_board_is_for_sale_only_once_a_hard_wired_NOP_is_completed()
    {
        using var client = new FakeClient(CoreMod.Loaded, new Career());
        client.WaitFor(_ => true);

        client.Send(id => new Buy(id, "core.breadboard", "powered", 1));
        var refused = client.WaitForAllCommands();

        var rejected = Assert.Single(client.Events.OfType<Rejected>());
        Assert.Equal(RejectionKeys.GradeNotAvailable, rejected.MessageKey);
        Assert.Equal(0, refused.Career.Copies("core.breadboard", "powered"));
        Assert.True(CoreMod.Loaded.Techs.TryGet("core.hard-wired-nop", out var tech));
        Assert.Contains(tech.UnlockedParts, unlocked => unlocked is { PartId: "core.breadboard", Grade: "powered", Sale: SaleMoment.Completion });
        Assert.Contains(tech.UnlockedParts, unlocked => unlocked is { PartId: "core.breadboard", Grade: null, Sale: SaleMoment.Unlock });
    }

    [Fact]
    public void Once_the_next_tech_is_unlocked_the_powered_board_is_bought_at_twelve_and_the_standard_one_at_five()
    {
        var data = new DataFolder(_folder);
        WriteCareer(data, "done", ["core.hard-wired-nop", "core.rom-full-of-instructions"], money: 5000);
        var career = data.LoadCareer("done", CoreMod.Loaded.Parts);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);

        loop.Send(new Buy(1, "core.breadboard", "powered", 1));
        loop.Send(new Buy(2, "core.breadboard", PartData.StandardGradeId, 1));
        loop.RunSlice();

        Assert.False(loop.TryTakeEvent(out var unexpected) && unexpected is Rejected, $"{unexpected}");
        Assert.Equal(1, career.Inventory.Count("core.breadboard", "powered"));
        Assert.Equal(1, career.Inventory.Count("core.breadboard", PartData.StandardGradeId));
        Assert.Equal(new Money(5000 - 1200 - 500), career.Money);
    }

    [Fact]
    public void Saving_and_opening_again_keeps_the_grade_and_what_is_plugged_in_its_holes()
    {
        var data = new DataFolder(_folder);
        string built;
        using (var client = new FakeClient(CoreMod.Loaded, CareerWith(1, wires: 7, "core.w65c02s"), data))
        {
            client.WaitFor(_ => true);
            PlaceCpu(client, "bp", "bn");
            client.Send(id => new SetPower(id, On: true));
            var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
            Assert.Empty(client.Events.OfType<Rejected>());
            Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(on, Cpu, Pin("VDD")));
            built = Describe(on.Topology);
        }

        var saved = Assert.Single(data.ListCareers());
        using var reopened = new FakeClient(CoreMod.Loaded, career: null, data);
        reopened.Send(id => new OpenCareer(id, saved.Id));
        var opened = reopened.WaitForAllCommands();
        reopened.Send(id => new SetPower(id, On: true));
        var on2 = reopened.WaitForAllCommands(snapshot => snapshot.IsPowered && snapshot.SimulatedTime > 0);

        Assert.Equal(built, Describe(opened.Topology));
        Assert.Equal("powered", opened.Topology.Parts.Single(part => part.Part.Id == Board).Part.Grade);
        Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(on2, Cpu, Pin("VDD")));
        Assert.Equal(NetValue.Strong0, FakeClient.ValueAtPin(on2, Cpu, Pin("VSS")));
        Assert.DoesNotContain(reopened.Events, gameEvent => gameEvent is Rejected or SaveFailed);
    }

    private static string Describe(Topology topology) => string.Join("\n", [
        .. topology.Parts.Select(part =>
            $"{part.Part.Id} {part.Part.PartId} {part.Part.Grade} {part.Part.Position} [{string.Join(", ", part.Part.PlantedPins)}]"),
        .. topology.Wires.Select(wire => $"{wire.Wire.Id} {wire.Wire.PartId} {wire.Wire.From} {wire.Wire.To}"),
    ]);

    private static void WriteCareer(DataFolder data, string id, string[] techs, long money)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(id, "main"))!);
        var unlocked = string.Join(",", techs.Select(tech => $"\"{tech}\""));
        File.WriteAllText(data.CareerFile(id),
            $$"""{ "schemaVersion": 2, "mode": "career", "savedAt": "2026-12-15T00:00:00+00:00", "money": {{money}}, "inventory": [], "unlockedTechs": [{{unlocked}}], "workbenches": ["main"] }""");
        File.WriteAllText(data.WorkbenchFile(id, "main"), """{ "schemaVersion": 1, "parts": [] }""");
    }

    private sealed class HandClock : TimeProvider
    {
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => 0;
    }
}
