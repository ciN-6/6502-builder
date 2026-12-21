using RetroComputer.Presentation.Panels;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Calculator panel: the three bases follow each other, the width and the reading apply, the result shows its flags.</summary>
public sealed class CalculatorTests
{
    private readonly CalculatorViewModel _calculator = new();

    [Fact]
    public void It_starts_at_zero_8_bits_unsigned_with_the_three_bases_showing()
    {
        Assert.Equal(CalculatorWidth.Byte, _calculator.Width);
        Assert.False(_calculator.IsSigned);
        Assert.Equal("00000000", _calculator.A.Binary);
        Assert.Equal("$00", _calculator.A.Hex);
        Assert.Equal("0", _calculator.A.Decimal);
    }

    [Fact]
    public void Typing_in_hex_updates_binary_and_decimal_and_leaves_the_typed_text_alone()
    {
        _calculator.A.Hex = "fe";

        Assert.Equal("fe", _calculator.A.Hex);
        Assert.Equal("11111110", _calculator.A.Binary);
        Assert.Equal("254", _calculator.A.Decimal);
    }

    [Fact]
    public void Typing_in_binary_updates_hex_and_decimal()
    {
        _calculator.A.Binary = "1010";

        Assert.Equal("$0A", _calculator.A.Hex);
        Assert.Equal("10", _calculator.A.Decimal);
    }

    [Fact]
    public void Typing_in_decimal_updates_binary_and_hex()
    {
        _calculator.A.Decimal = "255";

        Assert.Equal("11111111", _calculator.A.Binary);
        Assert.Equal("$FF", _calculator.A.Hex);
    }

    [Fact]
    public void An_invalid_text_is_flagged_and_the_other_bases_keep_their_value()
    {
        _calculator.A.Hex = "$42";

        _calculator.A.Binary = "12";

        Assert.True(_calculator.A.BinaryInvalid);
        Assert.False(_calculator.A.HexInvalid);
        Assert.Equal("$42", _calculator.A.Hex);
        Assert.Equal("66", _calculator.A.Decimal);

        _calculator.A.Binary = "11";
        Assert.False(_calculator.A.BinaryInvalid);
        Assert.Equal("$03", _calculator.A.Hex);
    }

    [Fact]
    public void Going_from_16_to_8_bits_truncates_to_the_low_byte()
    {
        _calculator.Width = CalculatorWidth.Word;
        _calculator.A.Hex = "$1234";
        Assert.Equal("0001001000110100", _calculator.A.Binary);

        _calculator.Width = CalculatorWidth.Byte;

        Assert.Equal("$34", _calculator.A.Hex);
        Assert.Equal("52", _calculator.A.Decimal);
    }

    [Fact]
    public void A_value_too_wide_for_the_width_is_flagged()
    {
        _calculator.A.Hex = "$100";

        Assert.True(_calculator.A.HexInvalid);
    }

    [Fact]
    public void The_signed_reading_shows_254_as_minus_2()
    {
        _calculator.A.Hex = "$FE";

        _calculator.IsSigned = true;

        Assert.Equal("-2", _calculator.A.Decimal);
        _calculator.A.Decimal = "-3";
        Assert.Equal("$FD", _calculator.A.Hex);
    }

    [Fact]
    public void The_result_is_computed_at_the_width_and_shown_in_three_bases_with_its_flags()
    {
        _calculator.A.Hex = "$7F";
        _calculator.B.Hex = "$01";
        _calculator.Operation = CalculatorOperation.Add;

        Assert.Equal("$80", _calculator.Result.Hex);
        Assert.Equal("10000000", _calculator.Result.Binary);
        Assert.Equal("128", _calculator.Result.Decimal);
        Assert.False(_calculator.Carry);
        Assert.False(_calculator.Zero);
        Assert.True(_calculator.Negative);
        Assert.True(_calculator.Overflow);
    }

    [Fact]
    public void The_result_follows_A_B_the_operation_and_the_width()
    {
        _calculator.A.Hex = "$00";
        _calculator.B.Hex = "$01";
        _calculator.Operation = CalculatorOperation.Subtract;

        Assert.Equal("$FF", _calculator.Result.Hex);
        Assert.False(_calculator.Carry);
        Assert.True(_calculator.Negative);

        _calculator.Width = CalculatorWidth.Word;
        Assert.Equal("$FFFF", _calculator.Result.Hex);

        _calculator.Operation = CalculatorOperation.Xor;
        _calculator.A.Hex = "$FF00";
        _calculator.B.Hex = "$FFFF";
        Assert.Equal("$00FF", _calculator.Result.Hex);
    }

    [Fact]
    public void A_rotation_takes_the_carry_the_player_sets_in()
    {
        _calculator.A.Hex = "$40";
        _calculator.Operation = CalculatorOperation.RotateLeft;
        Assert.Equal("$80", _calculator.Result.Hex);

        _calculator.CarryIn = true;

        Assert.Equal("$81", _calculator.Result.Hex);
        Assert.False(_calculator.Carry);
    }
}
