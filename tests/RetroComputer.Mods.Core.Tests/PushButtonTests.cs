using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The tactile push-button on the part test bench: paired legs always joined, both sides one net while pressed.</summary>
public sealed class PushButtonTests
{
    [Fact]
    public void It_straddles_the_groove_on_four_legs_with_no_chip_and_a_push_button_control_on_its_actuator()
    {
        var data = PushButton.Data;

        Assert.Equal(("core.push-button", "core.part.push-button"), (data.Id, data.NameKey));
        Assert.Equal(new DipPackage(4, DipWidth.Narrow), data.Package);
        var press = Assert.Single(data.Controls);
        Assert.Equal(("press", ControlKind.PushButton, PushButtonDrawing.ActuatorBounds), (press.Id, press.Kind, press.Bounds!.Value));
        Assert.Equal([[1, 4], [2, 3], [1, 2]], data.Contacts.Select(contact => contact.Pins.ToArray()));
        Assert.Null(((IPartClass)new PushButtonPart()).CreateChip());
    }

    [Fact]
    public void Pressed_it_ties_RESB_to_ground_against_its_pull_up_and_released_it_lets_the_pull_up_bring_it_back()
    {
        var bench = new PartTestBench(seed: 1);
        var (vcc, gnd, resb) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Drive(vcc, NetValue.Strong1);
        bench.Drive(gnd, NetValue.Strong0);
        var resistor = bench.Place(Resistor.Data, chip: null);
        bench.Connect(resistor, 1, vcc);
        bench.Connect(resistor, 2, resb);
        var button = bench.Place(PushButton.Data, chip: null);
        bench.Connect(button, 1, resb);
        bench.Connect(button, 3, gnd);

        Assert.Equal(NetValue.Weak1, bench.Read(resb));

        bench.SetControl(button, "press", 1);
        Assert.Equal((NetValue.Strong0, NetValue.Strong1), (bench.Read(resb), bench.Read(vcc)));

        bench.SetControl(button, "press", 0);
        Assert.Equal(NetValue.Weak1, bench.Read(resb));
    }

    [Fact]
    public void Its_legs_facing_each_other_across_the_groove_are_always_joined()
    {
        var bench = new PartTestBench(seed: 1);
        var button = bench.Place(PushButton.Data, chip: null);
        var legs = new BenchNet[4];
        for (var pin = 1; pin <= 4; pin++)
        {
            legs[pin - 1] = bench.AddNet();
            bench.Connect(button, pin, legs[pin - 1]);
        }

        bench.Drive(legs[0], NetValue.Strong1);
        bench.Drive(legs[2], NetValue.Strong0);

        Assert.Equal([NetValue.Strong1, NetValue.Strong0, NetValue.Strong0, NetValue.Strong1], legs.Select(bench.Read));
    }

    [Fact]
    public void It_draws_its_actuator_sunk_while_pressed()
    {
        var released = new RecordingPainter(controls: [0]);
        PushButton.Data.Drawing!.Draw(released);
        var pressed = new RecordingPainter(controls: [1]);
        PushButton.Data.Drawing.Draw(pressed);

        Assert.NotEqual(released.Calls, pressed.Calls);
        Assert.Contains(released.Calls, call => call is RectangleCall { Rectangle: var body } && body == PushButtonDrawing.BodyBounds);
        Assert.All(pressed.Calls.OfType<EllipseCall>(), call => Assert.True(PushButtonDrawing.BodyBounds.Contains(call.Centre)));
    }
}
