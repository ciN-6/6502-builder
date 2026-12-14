using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The clock module on the part test bench, its supply modelled as in the engine.</summary>
public sealed class ClockModuleTests
{
    private const long Millisecond = 1_000_000;

    [Fact]
    public void The_clock_module_is_equipment_with_three_pins_three_controls_and_two_grades()
    {
        var data = ClockModule.Data;

        Assert.Equal(("core.clock-module", "core.part.clock-module", true), (data.Id, data.NameKey, data.IsEquipment));
        Assert.Equal(
            [("GND", PinKind.Ground), ("+5V", PinKind.Power), ("CLK", PinKind.PushPull)],
            data.Pins.Select(pin => (pin.Name, pin.Kind)));
        Assert.Equal(new ModulePackage(3), data.Package);
        Assert.Equal(
            [("frequency", ControlKind.Selector), ("step-mode", ControlKind.Switch), ("step", ControlKind.PushButton)],
            data.Controls.Select(control => (control.Id, control.Kind)));
        Assert.All(data.Controls, control => Assert.NotNull(control.Bounds));
        Assert.Equal(["slow", "fast"], data.Grades.Select(grade => grade.Id));
        Assert.Equal(new GradeQuantity("frequency", 10, "Hz"), data.Grade("slow")!.Quantity("frequency"));
        Assert.Equal(new GradeQuantity("frequency", 500, "Hz"), data.Grade("fast")!.Quantity("frequency"));
        Assert.Equal([1, 2, 5, 10, 20, 50, 100, 200, 500], ClockModule.Frequencies);
    }

    [Fact]
    public void Each_grade_s_frequency_is_the_highest_its_selector_opens()
    {
        foreach (var grade in ClockModule.Data.Grades)
            Assert.Equal(grade.Quantity("frequency")!.Value, ClockModule.FrequencyAt(int.MaxValue, grade));
    }

    [Theory]
    [InlineData("fast", 0, 1)]
    [InlineData("fast", 1, 2)]
    [InlineData("fast", 2, 5)]
    [InlineData("fast", 3, 10)]
    [InlineData("fast", 6, 100)]
    [InlineData("fast", 8, 500)]
    [InlineData("slow", 3, 10)]
    public void Powered_in_run_mode_it_ticks_at_the_frequency_its_selector_shows_half_the_time_high(string grade, int position, int hertz)
    {
        var (bench, module, clk) = Powered(grade);
        bench.SetControl(module, "frequency", position);
        var period = 1_000_000_000L / hertz;

        var (rises, timeHigh) = Watch(bench, clk, 4 * period);

        Assert.Equal(4, rises);
        Assert.Equal(2 * period, timeHigh);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    public void At_the_starting_grade_a_position_above_10_Hz_still_ticks_at_10_Hz(int position)
    {
        var (bench, module, clk) = Powered("slow");
        bench.SetControl(module, "frequency", position);

        var (rises, _) = Watch(bench, clk, 1_000 * Millisecond);

        Assert.Equal(10, rises);
    }

    [Fact]
    public void In_step_mode_each_press_gives_one_clean_pulse_however_long_it_is_held()
    {
        var (bench, module, clk) = Powered("slow");
        bench.SetControl(module, "step-mode", 1);
        Assert.Equal(NetValue.Strong0, bench.Read(clk));
        var (idle, _) = Watch(bench, clk, 2_000 * Millisecond);
        Assert.Equal(0, idle);

        var rises = 0;
        for (var press = 0; press < 3; press++)
        {
            bench.SetControl(module, "step", 1);
            rises += bench.Read(clk) == NetValue.Strong1 ? 1 : 0;
            var (held, _) = Watch(bench, clk, 300 * Millisecond);
            rises += held;
            bench.SetControl(module, "step", 0);
            Assert.Equal(NetValue.Strong0, bench.Read(clk));
            var (after, _) = Watch(bench, clk, 300 * Millisecond);
            rises += after;
        }

        Assert.Equal(3, rises);
    }

    [Fact]
    public void A_pulse_lasts_its_own_length_even_when_the_button_is_let_go_at_once()
    {
        var (bench, module, clk) = Powered("slow");
        bench.SetControl(module, "step-mode", 1);

        bench.SetControl(module, "step", 1);
        bench.SetControl(module, "step", 0);
        Assert.Equal(NetValue.Strong1, bench.Read(clk));
        bench.Advance(ClockModule.PulseNanoseconds - 1);
        Assert.Equal(NetValue.Strong1, bench.Read(clk));
        bench.Advance(1);
        Assert.Equal(NetValue.Strong0, bench.Read(clk));
    }

    [Fact]
    public void In_run_mode_the_step_button_does_nothing_and_switching_to_step_stops_the_clock_low()
    {
        var (bench, module, clk) = Powered("slow");
        bench.SetControl(module, "frequency", 3);
        bench.Advance(50 * Millisecond);
        Assert.Equal(NetValue.Strong1, bench.Read(clk));

        bench.SetControl(module, "step", 1);
        bench.SetControl(module, "step", 0);
        bench.SetControl(module, "step-mode", 1);

        Assert.Equal(NetValue.Strong0, bench.Read(clk));
        Assert.Equal((0, 0L), Watch(bench, clk, 1_000 * Millisecond));
    }

    [Fact]
    public void Without_power_CLK_floats()
    {
        var bench = new PartTestBench(seed: 1, modelsSupplies: true);
        var (gnd, vcc, clk) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        var module = bench.Place(ClockModule.Data, new ClockModule(), ClockModule.Slow);
        bench.Connect(module, "GND", gnd);
        bench.Connect(module, "+5V", vcc);
        bench.Connect(module, "CLK", clk);

        bench.Advance(1_000 * Millisecond);
        Assert.Equal(NetValue.Z, bench.Read(clk));

        bench.Drive(gnd, NetValue.Strong0);
        bench.Drive(vcc, NetValue.Strong1);
        Assert.Equal(NetValue.Strong0, bench.Read(clk));

        bench.Drive(vcc, NetValue.Z);
        Assert.Equal(NetValue.Z, bench.Read(clk));
        bench.Advance(1_000 * Millisecond);
        Assert.Equal(NetValue.Z, bench.Read(clk));
    }

    [Fact]
    public void It_draws_its_controls_as_the_build_holds_them_and_the_frequency_it_runs_at()
    {
        var stepping = new RecordingPainter(controls: [8, 1, 1], grade: ClockModule.Data.Grade("slow"));
        ClockModule.Data.Drawing!.Draw(stepping);
        var running = new RecordingPainter(controls: [0, 0, 0], grade: ClockModule.Data.Grade("slow"));
        ClockModule.Data.Drawing.Draw(running);

        var frequency = Assert.Single(stepping.Calls.OfType<TextCall>(), call => call.Text.IsKey);
        Assert.Equal(PaintText.Translated("core.part.clock-module.runs-at", TextArgument.Quantity("frequency", 10, "Hz", 0)), frequency.Text);
        Assert.Equal(["GND", "+5V", "CLK"], stepping.Calls.OfType<TextCall>().Where(call => call.At.Y == -120).Select(call => call.Text.Text));
        Assert.NotEqual(stepping.Calls, running.Calls);
        Assert.All(stepping.Calls.OfType<EllipseCall>(), call => Assert.True(Inside(call.Centre)));
    }

    private static bool Inside(PaintPoint point) => ClockModule.Data.Controls.Any(control => control.Bounds!.Value.Contains(point));

    /// <summary>A clock module at a grade, on the bench, powered from its GND and +5V nets.</summary>
    private static (PartTestBench Bench, BenchPart Module, BenchNet Clk) Powered(string grade)
    {
        var bench = new PartTestBench(seed: 1, modelsSupplies: true);
        var (gnd, vcc, clk) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Drive(gnd, NetValue.Strong0);
        bench.Drive(vcc, NetValue.Strong1);
        var module = bench.Place(ClockModule.Data, new ClockModule(), grade);
        bench.Connect(module, "GND", gnd);
        bench.Connect(module, "+5V", vcc);
        bench.Connect(module, "CLK", clk);
        Assert.True(bench.IsPowered(module));
        return (bench, module, clk);
    }

    /// <summary>Advances the bench by a duration, 1 ms at a time, counting CLK's rising edges and how long it stayed high.</summary>
    private static (int Rises, long TimeHigh) Watch(PartTestBench bench, BenchNet clk, long duration)
    {
        const long step = 500_000;
        var (rises, timeHigh) = (0, 0L);
        var wasHigh = bench.Read(clk).IsHigh();
        for (var elapsed = 0L; elapsed < duration; elapsed += step)
        {
            bench.Advance(step);
            var high = bench.Read(clk).IsHigh();
            if (high && !wasHigh) rises++;
            if (high) timeHigh += step;
            wasHigh = high;
        }
        return (rises, timeHigh);
    }
}
