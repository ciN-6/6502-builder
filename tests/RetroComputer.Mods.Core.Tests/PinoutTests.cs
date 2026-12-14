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
