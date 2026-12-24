using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The <c>pinout</c> figure of explanations: a DIP part's pins, drawn from its data, some of them highlighted.</summary>
public sealed class PinoutTests
{
    private static readonly IFigureKind Kind = Assert.Single(new CoreMod().FigureKinds);

    private static PartData? Find(string id) => id == W65C02S.Data.Id ? W65C02S.Data : id == PowerModule.Data.Id ? PowerModule.Data : null;

    private static RecordingPainter Drawn(string arguments)
    {
        var painter = new RecordingPainter();
        Kind.Read(arguments, Find).Draw(painter);
        return painter;
    }

    [Fact]
    public void Core_declares_the_pinout_figure_kind()
    {
        Assert.Equal("pinout", Kind.Name);
    }

    [Fact]
    public void A_pinout_names_every_pin_as_in_the_part_s_data_never_translated_and_numbers_it()
    {
        var texts = Drawn("core.w65c02s").Calls.OfType<TextCall>().Select(call => call.Text).ToList();

        Assert.All(texts, text => Assert.False(text.IsKey));
        foreach (var pin in W65C02S.Data.Pins)
        {
            Assert.Contains(PaintText.Raw(pin.Name), texts);
            Assert.Contains(PaintText.Raw(pin.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), texts);
        }
    }

    [Fact]
    public void Pins_run_down_the_left_side_from_pin_1_then_up_the_right_side_as_on_the_chip()
    {
        var texts = Drawn("core.w65c02s").Calls.OfType<TextCall>().ToDictionary(call => call.Text.Text, call => call.At);

        Assert.True(texts["VPB"].X < texts["RESB"].X);
        Assert.Equal(texts["VPB"].Y, texts["RESB"].Y);
        Assert.Equal(texts["A11"].Y, texts["VSS"].Y);
        Assert.True(texts["A11"].X < texts["VSS"].X);
        Assert.True(texts["VPB"].Y < texts["VSS"].Y);
    }

    [Fact]
    public void Highlighted_pins_are_drawn_in_the_highlight_colour_and_no_other_is()
    {
        var names = Drawn("core.w65c02s highlight=8,40").Calls.OfType<TextCall>()
            .Where(call => call.Colour == PinoutFigure.Highlight)
            .Select(call => call.Text.Text)
            .ToHashSet();

        Assert.Contains("VDD", names);
        Assert.Contains("RESB", names);
        Assert.DoesNotContain("VSS", names);
        Assert.DoesNotContain("PHI2", names);
    }

    private static RecordingPainter DrawnWith(string arguments, params (int Pin, PinState State)[] states)
    {
        var painter = new RecordingPainter();
        Kind.Read(arguments, Find).Draw(painter, states.ToDictionary(pair => pair.Pin, pair => pair.State));
        return painter;
    }

    private static PaintColor? ColourOf(RecordingPainter painter, string name) =>
        painter.Calls.OfType<TextCall>().Single(call => call.Text.Text == name).Colour;

    [Fact]
    public void A_part_with_two_leads_is_drawn_too_its_first_lead_left_and_its_second_right()
    {
        var painter = new RecordingPainter();
        var figure = Kind.Read("core.capacitor-100n highlight=1,2", id => id == Capacitor.Data.Id ? Capacitor.Data : null);

        figure.Draw(painter, new Dictionary<int, PinState> { [1] = PinState.Right });

        var numbers = painter.Calls.OfType<TextCall>().Where(call => call.Text.Text is "1" or "2").ToList();
        Assert.Contains(numbers, call => call.Text.Text == "1" && call.Colour == PinoutFigure.RightColour);
        Assert.Contains(numbers, call => call.Text.Text == "2" && call.Colour == PinoutFigure.Highlight);
        Assert.True(numbers.Where(call => call.Text.Text == "1").Max(call => call.At.X) < numbers.Where(call => call.Text.Text == "2").Min(call => call.At.X));
        Assert.Equal(Capacitor.Data.Id, figure.TrackedPartId);
    }

    [Fact]
    public void A_pinout_tells_which_part_and_pins_it_tracks()
    {
        var figure = Kind.Read("core.w65c02s highlight=40,8", Find);

        Assert.Equal(W65C02S.Data.Id, figure.TrackedPartId);
        Assert.Equal([8, 40], figure.TrackedPins.Order());
        Assert.Empty(Kind.Read("core.w65c02s", Find).TrackedPins);
    }

    [Fact]
    public void Highlighted_pins_are_yellow_green_or_red_by_state_lead_number_and_name_alike()
    {
        var painter = DrawnWith("core.w65c02s highlight=8,40,2", (8, PinState.Right), (40, PinState.Wrong), (2, PinState.Pending));

        Assert.Equal(PinoutFigure.RightColour, ColourOf(painter, "VDD"));
        Assert.Equal(PinoutFigure.WrongColour, ColourOf(painter, "RESB"));
        Assert.Equal(PinoutFigure.Highlight, ColourOf(painter, "RDY"));
        Assert.Equal(PinoutFigure.RightColour, ColourOf(painter, "8"));
        Assert.Equal(PinoutFigure.WrongColour, ColourOf(painter, "40"));
        var leads = painter.Calls.OfType<LineCall>().Select(line => line.Stroke.Colour).ToList();
        Assert.Contains(PinoutFigure.RightColour, leads);
        Assert.Contains(PinoutFigure.WrongColour, leads);
    }

    [Fact]
    public void A_pin_with_no_state_stays_yellow_and_a_pin_not_highlighted_keeps_its_colour_whatever_its_state()
    {
        var painter = DrawnWith("core.w65c02s highlight=40", (8, PinState.Wrong));

        Assert.Equal(PinoutFigure.Highlight, ColourOf(painter, "RESB"));
        Assert.NotEqual(PinoutFigure.WrongColour, ColourOf(painter, "VDD"));
    }

    [Fact]
    public void With_no_states_it_draws_exactly_as_it_always_did()
    {
        var plain = Drawn("core.w65c02s highlight=8,40");
        var empty = DrawnWith("core.w65c02s highlight=8,40");
        var pending = DrawnWith("core.w65c02s highlight=8,40", (8, PinState.Pending), (40, PinState.Pending));

        Assert.Equal(plain.Calls.Select(call => call.ToString()), empty.Calls.Select(call => call.ToString()));
        Assert.Equal(plain.Calls.Select(call => call.ToString()), pending.Calls.Select(call => call.ToString()));
    }

    [Fact]
    public void The_figure_covers_everything_it_draws()
    {
        var figure = Kind.Read("core.w65c02s highlight=40", Find);
        var painter = new RecordingPainter();
        figure.Draw(painter);

        var bounds = figure.Bounds.Inflate(1);
        foreach (var call in painter.Calls)
        {
            switch (call)
            {
                case LineCall line:
                    Assert.True(bounds.Contains(line.From) && bounds.Contains(line.To), line.ToString());
                    break;
                case RectangleCall rectangle:
                    Assert.True(bounds.Contains(new(rectangle.Rectangle.X, rectangle.Rectangle.Y)) && bounds.Contains(new(rectangle.Rectangle.Right, rectangle.Rectangle.Bottom)), rectangle.ToString());
                    break;
                case TextCall text:
                    Assert.True(bounds.Contains(text.At), text.ToString());
                    break;
            }
        }
    }

    [Theory]
    [InlineData("", "part")]
    [InlineData("core.nothing", "core.nothing")]
    [InlineData("core.power-module", "DIP")]
    [InlineData("core.w65c02s highlight=41", "41")]
    [InlineData("core.w65c02s highlight=0", "0")]
    [InlineData("core.w65c02s highlight=RESB", "RESB")]
    [InlineData("core.w65c02s colour=red", "colour=red")]
    public void A_pinout_of_an_unknown_part_a_part_that_is_no_DIP_an_unknown_pin_or_option_is_refused(string arguments, string named)
    {
        var error = Assert.ThrowsAny<ArgumentException>(() => Kind.Read(arguments, Find));

        Assert.Contains(named, error.Message, StringComparison.Ordinal);
    }
}
