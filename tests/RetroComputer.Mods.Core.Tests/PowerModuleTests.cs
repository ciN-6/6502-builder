using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

public sealed class PowerModuleTests
{
    /// <summary>The module's board, as the package of a module of two pins has it.</summary>
    private static readonly PaintRectangle Board = new(-100, -700, 300, 640);

    [Fact]
    public void The_power_module_is_a_module_of_two_pins_5_V_then_ground_with_a_power_channel()
    {
        var data = PowerModule.Data;

        Assert.Equal("core.power-module", data.Id);
        Assert.Equal("core.part.power-module", data.NameKey);
        Assert.Equal([("+5V", PinKind.PushPull), ("GND", PinKind.PushPull)], data.Pins.Select(pin => (pin.Name, pin.Kind)));
        Assert.Equal(new ModulePackage(2), data.Package);
        Assert.Empty(data.Controls);
        Assert.Equal([new VisualChannelData("power")], data.VisualChannels);
        Assert.IsType<PowerModuleDrawing>(data.Drawing);
        Assert.Same(data.Drawing, ((IPartClass)new PowerModulePart()).Drawing);
    }

    [Fact]
    public void It_is_a_supply_of_one_amp_carrying_three_when_shorted_named_by_a_key()
    {
        Assert.Equal(new SupplyData("core.supply.power-module", 1, 3), PowerModule.Data.Supply);
    }

    [Fact]
    public void Joined_to_another_supply_the_wrong_way_it_burns_out_after_half_a_second_its_led_off_and_its_pins_released()
    {
        var bench = new PartTestBench(seed: 1);
        var (plus, ground) = (bench.AddNet(), bench.AddNet());
        var first = bench.Place(PowerModule.Data, new PowerModule());
        var second = bench.Place(PowerModule.Data, new PowerModule());
        bench.Connect(first, PowerModule.Plus, plus);
        bench.Connect(first, PowerModule.Ground, ground);
        bench.Connect(second, PowerModule.Plus, ground);
        bench.Connect(second, PowerModule.Ground, plus);

        bench.Advance(499_999_999);
        Assert.False(bench.IsSupplyBurnt(first));
        bench.Advance(1);

        Assert.True(bench.IsSupplyBurnt(first) && bench.IsSupplyBurnt(second));
        Assert.Equal(0, bench.Visual(first, "power"));
        Assert.Equal((NetValue.Z, NetValue.Z), (bench.Read(plus), bench.Read(ground)));
    }

    [Fact]
    public void Switched_on_it_drives_its_5_V_pin_strongly_high_and_its_ground_pin_strongly_low_and_shows_its_power()
    {
        var bench = new PartTestBench(seed: 1);
        var module = bench.Place(PowerModule.Data, new PowerModule());
        var (plus, ground) = (bench.AddNet(), bench.AddNet());
        bench.Connect(module, PowerModule.Plus, plus);
        bench.Connect(module, PowerModule.Ground, ground);

        bench.Advance(1000);

        Assert.Equal((NetValue.Strong1, NetValue.Strong0), (bench.Read(plus), bench.Read(ground)));
        Assert.True(bench.VisualSum(module, "power") > 0);
    }

    [Fact]
    public void It_draws_a_board_of_components_inside_its_board_its_pins_named_above_them()
    {
        var painter = new RecordingPainter();

        PowerModule.Data.Drawing!.Draw(painter);

        var texts = painter.Calls.OfType<TextCall>().ToList();
        Assert.All(texts, text => Assert.False(text.Text.IsKey));
        Assert.Contains(texts, text => text.Text.Text == "5 V");
        Assert.Equal(
            [("+5V", 0.0), ("GND", 100.0)],
            texts.Where(text => text.Text.Text != "5 V").Select(text => (text.Text.Text, text.At.X)));
        Assert.All(texts.Where(text => text.Text.Text != "5 V"), text => Assert.InRange(text.Size, 32, 36));
        AssertInsideTheBoard(painter.Calls);
    }

    [Fact]
    public void Its_LED_glows_inside_the_board_only_while_it_is_powered()
    {
        var off = new RecordingPainter(visuals: [0]);
        PowerModule.Data.Drawing!.DrawVisuals(off);
        var on = new RecordingPainter(visuals: [1]);
        PowerModule.Data.Drawing.DrawVisuals(on);

        Assert.Empty(off.Calls);
        Assert.Contains(on.Calls.OfType<EllipseCall>(), glow => glow.Fill == PowerModuleDrawing.Glow);
        AssertInsideTheBoard(on.Calls);
    }

    private static void AssertInsideTheBoard(IEnumerable<PaintCall> calls)
    {
        foreach (var call in calls)
        {
            var (left, top, right, bottom) = call switch
            {
                LineCall line => Around(PaintRectangle.Between(line.From, line.To), line.Stroke),
                RectangleCall rectangle => Around(rectangle.Rectangle, rectangle.Stroke),
                EllipseCall e => Around(new PaintRectangle(e.Centre.X - e.RadiusX, e.Centre.Y - e.RadiusY, 2 * e.RadiusX, 2 * e.RadiusY), e.Stroke),
                PathCall path => Around(Covered(path.Path), path.Stroke),
                TextCall text => Around(new PaintRectangle(text.At.X - text.Text.Text.Length * 0.31 * text.Size, text.At.Y - 0.5 * text.Size, text.Text.Text.Length * 0.62 * text.Size, text.Size), null),
                _ => throw new InvalidOperationException(call.ToString()),
            };
            Assert.True(left >= Board.X && top >= Board.Y && right <= Board.Right && bottom <= Board.Bottom, call.ToString());
        }
    }

    private static (double Left, double Top, double Right, double Bottom) Around(PaintRectangle rectangle, PaintStroke? stroke)
    {
        var half = (stroke?.Thickness ?? 0) / 2;
        return (rectangle.X - half, rectangle.Y - half, rectangle.Right + half, rectangle.Bottom + half);
    }

    /// <summary>The rectangle around the points a path goes through; its arcs stay within their end points' chord and radius.</summary>
    private static PaintRectangle Covered(PaintPath path)
    {
        var points = path.Segments.SelectMany(segment => segment switch
        {
            MoveTo move => [move.To],
            LineTo line => [line.To],
            ArcTo arc => [arc.To],
            _ => Array.Empty<PaintPoint>(),
        }).ToList();
        return PaintRectangle.Between(
            new PaintPoint(points.Min(point => point.X), points.Min(point => point.Y)),
            new PaintPoint(points.Max(point => point.X), points.Max(point => point.Y)));
    }
}
