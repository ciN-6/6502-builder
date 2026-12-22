using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Mods.Core.Tests.Cpu;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The Scrolling message judge reading the real LCD that the real processor drives through the 65C22: a program writes
/// <c>Hello, world!</c>, waits and shifts the display to the left, five times; a potentiometer on V0 sets the contrast.
/// The bench runs at 100 kHz so that the waits of 250 ms and more take few cycles.
/// </summary>
public sealed class ScrollingMessageIntegrationTests
{
    private const string Program = """
          .org $8000
        reset:
          ldx #$ff
          txs
          lda #$ff
          sta $4002        ; DDRB: port B out
          lda #$e0
          sta $4003        ; DDRA: PA5-PA7 out
          lda #0
          sta $4001
          ldy #$30         ; 40 ms and more before the first instruction
        power:
          jsr delay
          dey
          bne power
          lda #$30         ; function set, 8 bits, one line
          jsr command
          lda #$0c         ; display on, no cursor
          jsr command
          lda #$06         ; entry mode, increment
          jsr command
          lda #$01         ; clear
          jsr command
          jsr delay        ; clear takes 1.52 ms
          ldx #0
        text:
          lda message,x
          beq written
          jsr character
          inx
          bne text
        written:
          ldx #5           ; five shifts
        scroll:
          jsr pause
          lda #$18         ; shift the display to the left
          jsr command
          dex
          bne scroll
        done:
          jmp done
        pause:             ; about 285 ms at 100 kHz
          ldy #$16
        again:
          jsr delay
          dey
          bne again
          rts
        command:
          sta $4000
          lda #$00
          sta $4001
          lda #$80
          sta $4001
          lda #$00
          sta $4001
          jmp delay
        character:
          sta $4000
          lda #$20
          sta $4001
          lda #$a0
          sta $4001
          lda #$20
          sta $4001
        delay:
          phx
          ldx #$ff
        wait:
          dex
          bne wait
          plx
          rts
        message:
          .byte "Hello, world!", 0
        """;

    private sealed class Rig
    {
        public Rig(string message)
        {
            Cpu = new CpuOnBench();
            var bench = Cpu.Bench;

            var via = bench.Place(W65C22.Data, new W65C22());
            for (var bit = 0; bit < 8; bit++)
                bench.Connect(via, W65C22.DataPins[bit], Cpu.Net("D" + bit));
            for (var bit = 0; bit < 4; bit++)
                bench.Connect(via, W65C22.RegisterSelectPins[bit], Cpu.Net("A" + bit));
            bench.Connect(via, W65C22.Rwb, Cpu.Net("RWB"));
            bench.Connect(via, W65C22.Phi2, Cpu.Net("PHI2"));
            bench.Connect(via, W65C22.Resb, Cpu.Net("RESB"));
            bench.Connect(via, W65C22.Cs1, Cpu.Net("A14"));
            bench.Connect(via, W65C22.Cs2b, Cpu.Net("A15"));

            Lcd = bench.Place(Lcd8x1.Data, new Lcd8x1());
            for (var bit = 0; bit < 8; bit++)
            {
                var net = bench.AddNet();
                bench.Connect(via, W65C22.PortBPins[bit], net);
                bench.Connect(Lcd, St7066U.Db0 + bit, net);
            }
            foreach (var (portBit, pin) in new[] { (5, St7066U.Rs), (6, St7066U.ReadWrite), (7, St7066U.Enable) })
            {
                var net = bench.AddNet();
                bench.Connect(via, W65C22.PortAPins[portBit], net);
                bench.Connect(Lcd, pin, net);
            }

            var ground = bench.AddNet();
            var supply = bench.AddNet();
            var v0 = bench.AddNet();
            bench.Drive(ground, NetValue.Strong0);
            bench.Drive(supply, NetValue.Strong1);
            bench.Connect(Lcd, St7066U.Vss, ground);
            bench.Connect(Lcd, St7066U.Vdd, supply);
            bench.Connect(Lcd, St7066U.V0, v0);
            Pot = bench.Place(Potentiometer.Data, null);
            bench.Connect(Pot, Potentiometer.EndA, ground);
            bench.Connect(Pot, Potentiometer.Wiper, v0);
            bench.Connect(Pot, Potentiometer.EndB, bench.AddNet());
            bench.SetControl(Pot, "angle", ReadableAngle);

            var result = W65C02S.Assembler.Assemble(Program.Replace("Hello, world!", message));
            Assert.Empty(result.Errors);
            result.Bytes.ToArray().CopyTo(Cpu.Memory, result.Origin);
            Cpu.Memory[0xFFFC] = 0x00;
            Cpu.Memory[0xFFFD] = 0x80;

            Judge = new Judge(bench, Lcd, message);
            Cpu.PowerOn();
            Cpu.Reset();
        }

        /// <summary>An angle of the potentiometer in the readable range of the contrast, on two wires.</summary>
        public const int ReadableAngle = 40;

        public CpuOnBench Cpu { get; }
        public BenchPart Lcd { get; }
        public BenchPart Pot { get; }
        public Judge Judge { get; }

        /// <summary>Runs at 100 kHz, 10 µs a cycle, until the judge has said this many things or the cycles are spent.</summary>
        public void RunUntilSaid(int count, long cycles = 600_000)
        {
            for (long cycle = 0; cycle < cycles && Judge.Said.Count < count; cycle++)
                Cycle();
        }

        /// <summary>Runs a number of cycles at 100 kHz.</summary>
        public void Run(long cycles)
        {
            for (long cycle = 0; cycle < cycles; cycle++)
                Cycle();
        }

        private void Cycle()
        {
            Cpu.Cycle();
            Cpu.Bench.Advance(10_000);
            Judge.Observe();
        }
    }

    private sealed class Judge : IJudgeContext
    {
        private readonly PartTestBench _bench;
        private readonly BenchPart _lcd;
        private readonly IJudge _judge;

        public Judge(PartTestBench bench, BenchPart lcd, string message)
        {
            _bench = bench;
            _lcd = lcd;
            _judge = ValidationTestBench.Configure(new ScrollingMessageValidation(), ("message", message)).CreateJudge();
            _judge.Begin(this);
        }

        public List<string> Said { get; } = [];

        public long Now => _bench.Now;

        public ReadOnlySpan<double> Reading => _bench.Reading(_lcd);

        public NetValue Read(int pin) => NetValue.Z;

        public void StartTrial() => Said.Add("start");

        public void WorkUnit() => Said.Add("unit");

        public void Break(in Gap gap) => Said.Add($"break {gap.Key}");

        public void Observe() => _judge.Observe(this);
    }

    [Fact]
    public void Five_shifts_of_the_display_complete_a_trial()
    {
        var rig = new Rig("Hello, world!");

        rig.RunUntilSaid(6);
        rig.Run(40_000);

        Assert.Equal(["start", "unit", "unit", "unit", "unit", "unit"], rig.Judge.Said);
    }

    [Fact]
    public void Turning_the_potentiometer_out_of_the_readable_range_breaks_the_trial_and_turning_back_does_not_resume_it()
    {
        var rig = new Rig("Hello, world!");
        rig.RunUntilSaid(4);
        Assert.Equal(["start", "unit", "unit", "unit"], rig.Judge.Said);

        rig.Cpu.Bench.SetControl(rig.Pot, "angle", 0);
        rig.Run(100);
        rig.Cpu.Bench.SetControl(rig.Pot, "angle", Rig.ReadableAngle);
        rig.Run(60_000);

        Assert.Equal(["start", "unit", "unit", "unit", $"break {ScrollingMessageJudge.UnreadableGap}"], rig.Judge.Said);
    }

    /// <summary>
    /// The LCD driven pin by pin, the judge looking after each instruction: the display shifts by instruction or by writes
    /// with S = 1, in one-line mode or two, and either way five shifts complete a trial.
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Every_way_to_shift_the_display_completes_a_trial_with_N_0_or_N_1(bool shiftOnWrite, bool twoLines)
    {
        var bench = new PartTestBench(seed: 1, modelsSupplies: true);
        var lcd = bench.Place(Lcd8x1.Data, new Lcd8x1());
        BenchNet Wire(int pin)
        {
            var net = bench.AddNet();
            bench.Connect(lcd, pin, net);
            return net;
        }
        var (vss, vdd, v0) = (Wire(St7066U.Vss), Wire(St7066U.Vdd), Wire(St7066U.V0));
        var (rs, rw, e) = (Wire(St7066U.Rs), Wire(St7066U.ReadWrite), Wire(St7066U.Enable));
        var db = Enumerable.Range(0, 8).Select(bit => Wire(St7066U.Db0 + bit)).ToArray();
        var pot = bench.Place(Potentiometer.Data, null);
        bench.Connect(pot, Potentiometer.EndA, vss);
        bench.Connect(pot, Potentiometer.Wiper, v0);
        bench.Connect(pot, Potentiometer.EndB, bench.AddNet());
        bench.SetControl(pot, "angle", Rig.ReadableAngle);
        bench.Drive(vss, NetValue.Strong0);
        bench.Drive(vdd, NetValue.Strong1);
        bench.Drive(e, NetValue.Strong0);
        bench.Drive(rw, NetValue.Strong0);
        bench.Advance(St7066U.PowerUpNanoseconds + 1000);
        var judge = new Judge(bench, lcd, "Hello, world!");

        void Send(bool data, int value)
        {
            bench.Drive(rs, data ? NetValue.Strong1 : NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                bench.Drive(db[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            bench.Drive(e, NetValue.Strong1);
            bench.Advance(1000);
            bench.Drive(e, NetValue.Strong0);
            bench.Advance(St7066U.ClearNanoseconds + 1000);
            judge.Observe();
        }

        Send(false, twoLines ? 0x38 : 0x30);
        Send(false, 0x0C);
        Send(false, 0x06);
        Send(false, 0x01);
        foreach (var character in "Hello, world!")
            Send(true, character);
        bench.Advance(300_000_000);
        Send(false, 0x80 + 13);
        if (shiftOnWrite)
            Send(false, 0x07);
        for (var shift = 0; shift < 5; shift++)
        {
            bench.Advance(300_000_000);
            Send(shiftOnWrite, shiftOnWrite ? ' ' : 0x18);
        }

        Assert.Equal(["start", "unit", "unit", "unit", "unit", "unit"], judge.Said);
    }
}
