using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// <em>Assembly</em>, with the core mod, on the reference build of <em>A ROM full of instructions</em>
/// (<c>ReferenceBuilds/rom-full-of-instructions</c>): the tech unlocks on the first record of Blink, the blink program of
/// stage 3 assembled by the 65C02's assembler gives the program typed in hex at stage 2, an error comes back with its key,
/// line and column, and the Editor's source, image and flag make the round trip of the save.
/// </summary>
public sealed class AssemblyTests : IDisposable
{
    private const string TechId = "core.assembly";
    private const int Button = 6, Rom = 90;
    private const long Millisecond = 1_000_000;
    private const string ReferenceCareer = "rom-full-of-instructions", Assembled = "assembled";

    private static readonly RecordId BlinkRecord = new("core.blink", "work-units-per-second");

    /// <summary>The blink program of stage 3, steps 3.5 to 3.8: mnemonics, <c>.org</c>, <c>.word</c> and labels.</summary>
    private const string Blink = """
          .org $8000

        reset:
          lda #$ff
          sta $6002

        loop:
          lda #$55
          sta $6000
          lda #$aa
          sta $6000
          jmp loop

          .org $fffc
          .word reset
          .word $0000
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly DataFolder _data;

    public AssemblyTests()
    {
        _data = new DataFolder(_folder);
        CopyReference(ReferenceCareer, workbench => workbench);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Assembly_unlocks_once_A_ROM_full_of_instructions_succeeded_pays_50_puts_no_part_on_sale_at_unlock_opens_the_Editor_s_assembly_and_carries_Rotation_and_the_500_Hz_grade()
    {
        Assert.True(CoreMod.Loaded.Techs.TryGet(TechId, out var tech));
        Assert.Equal([new SucceededTech("core.rom-full-of-instructions")], tech.UnlockConditions);
        Assert.Equal(new Money(5000), tech.Money);
        Assert.Equal(["core.editor.assembly"], tech.Panels);
        Assert.Equal([new SuccessCondition("core.rotation", "work-units-per-second", 0)], tech.SuccessConditions);
        Assert.Equal([new UnlockedPart("core.clock-module", "fast", SaleMoment.Completion)], tech.UnlockedParts);
    }

    [Fact]
    public void The_blink_program_of_stage_3_assembles_to_the_bytes_typed_in_hex_at_stage_2_and_its_image_unlocks_Assembly()
    {
        var reference = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var hex = reference.MainWorkbench.Build.Content(Rom).ToArray();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, reference, new HandClock(), () => 42, CoreMod.Loaded.Techs);

        loop.Send(new SetEditorSource(1, Blink));
        loop.Send(new AssembleEditorSource(2));
        loop.RunSlice();

        var events = Events(loop);
        Assert.True(Assert.Single(events.OfType<SourceAssembled>()).Succeeded);
        var image = reference.Editor.Bytes.ToArray();
        Assert.False(reference.IsEditorOutOfDate);
        // The hex version fills its gaps with $EA, the assembler with $00: every byte the program and its vector write is
        // the same, at the same chip address.
        Assert.Equal(hex[..18], image[..18]);
        Assert.Equal(hex[0x7FFC..0x7FFE], image[0x7FFC..0x7FFE]);
        Assert.Equal([0x00, 0x00], image[0x7FFE..]);
        Assert.All(image[18..0x7FFC], value => Assert.Equal(0, value));

        // Burnt into the EEPROM, the image blinks the LEDs and the first record of Blink unlocks the tech.
        CopyReference(Assembled, workbench =>
        {
            var rom = workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!;
            rom["content"] = Convert.ToBase64String(image);
            return workbench;
        });
        var career = _data.LoadCareer(Assembled, CoreMod.Loaded.Parts);
        var money = career.Money.Cents;
        var ran = Run(career);

        Assert.Empty(ran.OfType<Rejected>());
        Assert.True(career.RecordsOf("core.rom-full-of-instructions")[BlinkRecord] > 0);
        Assert.Contains(
            new TechUnlocked(TechId, "core.tech.assembly", new TechSucceeded("core.rom-full-of-instructions", "core.tech.rom-full-of-instructions")), ran);
        Assert.Contains(TechId, career.UnlockedTechs);
        Assert.Equal(money + 5000, career.Money.Cents);
    }

    [Fact]
    public void An_error_comes_back_with_its_key_line_and_column_and_the_image_stays()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var before = career.Editor.Bytes.ToArray();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);

        loop.Send(new SetEditorSource(1, "  .org $8000\nlda #$ff\n  sta $6002\n"));
        loop.Send(new AssembleEditorSource(2));
        loop.RunSlice();

        var answer = Assert.Single(Events(loop).OfType<SourceAssembled>());
        var error = Assert.Single(answer.Errors);
        Assert.Equal(("core.asm.error.instruction-in-column-one", 2, 1), (error.Key, error.Line, error.Column));
        Assert.Equal(before, career.Editor.Bytes.ToArray());
        Assert.True(career.IsEditorOutOfDate);
    }

    [Fact]
    public void Without_org_the_bytes_land_at_0000_outside_the_image_and_the_error_says_where()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => 42, CoreMod.Loaded.Techs);

        loop.Send(new SetEditorSource(1, "  lda #$ff\n  sta $6002\n"));
        loop.Send(new AssembleEditorSource(2));
        loop.RunSlice();

        var error = Assert.Single(Assert.Single(Events(loop).OfType<SourceAssembled>()).Errors);
        Assert.Equal((EditorAssembly.OutsideImage, 1, 3), (error.Key, error.Line, error.Column));
        Assert.Equal([TextArgument.Number("address", 0)], error.Arguments);
    }

    [Fact]
    public void Source_image_and_flag_make_the_round_trip_of_the_save()
    {
        using (var client = new FakeClient(CoreMod.Loaded, career: null, _data))
        {
            client.Send(id => new OpenCareer(id, ReferenceCareer));
            client.Send(id => new SetEditorSource(id, Blink));
            client.Send(id => new AssembleEditorSource(id));
            client.Send(id => new SetEditorSource(id, Blink + "\n  ; changed"));
            client.WaitForAllCommands(snapshot => snapshot.Career.IsEditorOutOfDate);
            Assert.Empty(client.Events.OfType<Rejected>());
        }

        // Quitting saved the career.
        var saved = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        Assert.Equal(Blink + "\n  ; changed", saved.EditorSource);
        Assert.True(saved.IsEditorOutOfDate);
        Assert.Equal([0xA9, 0xFF, 0x8D, 0x02, 0x60], saved.Editor.Bytes[..5].ToArray());
        Assert.Equal([0x00, 0x80, 0x00, 0x00], saved.Editor.Bytes[0x7FFC..].ToArray());
    }

    private static List<GameEvent> Events(LogicLoop loop)
    {
        var events = new List<GameEvent>();
        while (loop.TryTakeEvent(out var gameEvent))
            events.Add(gameEvent);
        return events;
    }

    /// <summary>
    /// Powers on with the seed 42, presses the reset from 200 to 500 ms, then runs in slices of 4 ms for 12 simulated
    /// seconds. Gives the events.
    /// </summary>
    private static List<GameEvent> Run(Career career)
    {
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        var events = new List<GameEvent>();
        long simulated = 0;
        while (simulated < 12_000 * Millisecond)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            clock.Advance(TimeSpan.FromMilliseconds(4));
            loop.RequestSnapshot();
            loop.RunSlice();
            Assert.True(loop.TryTakeSnapshot(out var snapshot));
            simulated = snapshot.SimulatedTime;
            events.AddRange(Events(loop));
        }
        return events;
    }

    /// <summary>Copies the reference build's career into the data folder under an id, its workbench changed as given.</summary>
    private void CopyReference(string careerId, Func<JsonObject, JsonObject> change)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", ReferenceCareer);
        Directory.CreateDirectory(Path.GetDirectoryName(_data.WorkbenchFile(careerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), _data.CareerFile(careerId), overwrite: true);
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        File.WriteAllText(_data.WorkbenchFile(careerId, "main"), change(workbench).ToJsonString());
    }

    /// <summary>A real clock moved by hand.</summary>
    private sealed class HandClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_ticks);

        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }
}
