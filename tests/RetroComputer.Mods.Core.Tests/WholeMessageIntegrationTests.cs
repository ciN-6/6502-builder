using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The Whole message judge reading the real 8×2 LCD, driven pin by pin: <c>Hello, </c> at the start of the first row, <c>world!</c>
/// at <c>$40</c>, the potentiometer on V0 set before or after the writing.
/// </summary>
public sealed class WholeMessageIntegrationTests
{
    private const int ReadableAngle = 40;

    private sealed class Rig : IJudgeContext
    {
        private readonly PartTestBench _bench = new(seed: 1, modelsSupplies: true);
        private readonly BenchPart _lcd, _pot;
        private readonly BenchNet _rs, _e;
        private readonly BenchNet[] _db;
        private readonly IJudge _judge = ValidationTestBench.Configure(new WholeMessageValidation(), ("message", "Hello, \nworld!")).CreateJudge();

        public Rig(int angle)
        {
            _lcd = _bench.Place(Lcd8x2.Data, new Lcd8x2());
            BenchNet Wire(int pin)
            {
                var net = _bench.AddNet();
                _bench.Connect(_lcd, pin, net);
                return net;
            }
            var (vss, vdd, v0) = (Wire(St7066U.Vss), Wire(St7066U.Vdd), Wire(St7066U.V0));
            (_rs, var rw, _e) = (Wire(St7066U.Rs), Wire(St7066U.ReadWrite), Wire(St7066U.Enable));
            _db = Enumerable.Range(0, 8).Select(bit => Wire(St7066U.Db0 + bit)).ToArray();
            _pot = _bench.Place(Potentiometer.Data, null);
            _bench.Connect(_pot, Potentiometer.EndA, vss);
            _bench.Connect(_pot, Potentiometer.Wiper, v0);
            _bench.Connect(_pot, Potentiometer.EndB, _bench.AddNet());
            _bench.SetControl(_pot, "angle", angle);
            _bench.Drive(vss, NetValue.Strong0);
            _bench.Drive(vdd, NetValue.Strong1);
            _bench.Drive(_e, NetValue.Strong0);
            _bench.Drive(rw, NetValue.Strong0);
            _bench.Advance(St7066U.PowerUpNanoseconds + 1000);
            _judge.Begin(this);
        }

        public List<string> Said { get; } = [];

        public long Now => _bench.Now;

        public ReadOnlySpan<double> Reading => _bench.Reading(_lcd);

        public NetValue Read(int pin) => NetValue.Z;

        public void StartTrial() => Said.Add("start");

        public void WorkUnit() => Said.Add("unit");

        public void Break(in Gap gap) => Said.Add($"break {gap.Key}");

        public void SetAngle(int angle)
        {
            _bench.SetControl(_pot, "angle", angle);
            _bench.Advance(1000);
            _judge.Observe(this);
        }

        public void Send(bool data, int value)
        {
            _bench.Drive(_rs, data ? NetValue.Strong1 : NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                _bench.Drive(_db[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            _bench.Drive(_e, NetValue.Strong1);
            _bench.Advance(1000);
            _bench.Drive(_e, NetValue.Strong0);
            _bench.Advance(St7066U.ClearNanoseconds + 1000);
            _judge.Observe(this);
        }

        public void WriteMessage()
        {
            Send(false, 0x38);
            Send(false, 0x0C);
            Send(false, 0x06);
            Send(false, 0x01);
            foreach (var character in "Hello, ")
                Send(true, character);
            Send(false, 0x80 | 0x40);
            foreach (var character in "world!")
                Send(true, character);
        }
    }

    [Fact]
    public void Writing_the_two_lines_on_a_readable_screen_completes_the_trial()
    {
        var rig = new Rig(ReadableAngle);

        rig.WriteMessage();

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 12)], rig.Said);
    }

    [Fact]
    public void The_contrast_set_after_the_writing_completes_the_trial_all_at_once()
    {
        var rig = new Rig(0);

        rig.WriteMessage();
        Assert.Empty(rig.Said);
        rig.SetAngle(ReadableAngle);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 12)], rig.Said);
    }

    [Fact]
    public void The_second_line_written_at_the_end_of_the_first_breaks_the_trial()
    {
        var rig = new Rig(ReadableAngle);
        rig.Send(false, 0x38);
        rig.Send(false, 0x0C);
        rig.Send(false, 0x06);
        rig.Send(false, 0x01);

        foreach (var character in "Hello, world!")
            rig.Send(true, character);

        Assert.Contains($"break {ScrollingMessageJudge.CharacterGap}", rig.Said);
    }
}
