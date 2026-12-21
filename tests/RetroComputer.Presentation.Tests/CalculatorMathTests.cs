using RetroComputer.Presentation.Panels;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Calculator's arithmetic and flags, as a 6502 would set them, with no view model.</summary>
public sealed class CalculatorMathTests
{
    private static string Flags(CalculatorResult r) =>
        $"C={(r.Flags.Carry ? 1 : 0)} Z={(r.Flags.Zero ? 1 : 0)} N={(r.Flags.Negative ? 1 : 0)} V={(r.Flags.Overflow ? 1 : 0)}";

    [Theory]
    [InlineData(CalculatorOperation.Add, 0x7F, 0x01, 8, false, 0x80, "C=0 Z=0 N=1 V=1")]
    [InlineData(CalculatorOperation.Add, 0xFF, 0x01, 8, false, 0x00, "C=1 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.Add, 0x80, 0x80, 8, false, 0x00, "C=1 Z=1 N=0 V=1")]
    [InlineData(CalculatorOperation.Add, 0x01, 0x02, 8, false, 0x03, "C=0 Z=0 N=0 V=0")]
    [InlineData(CalculatorOperation.Add, 0x7FFF, 0x0001, 16, false, 0x8000, "C=0 Z=0 N=1 V=1")]
    [InlineData(CalculatorOperation.Add, 0xFFFF, 0x0001, 16, false, 0x0000, "C=1 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.Subtract, 0x80, 0x01, 8, false, 0x7F, "C=1 Z=0 N=0 V=1")]
    [InlineData(CalculatorOperation.Subtract, 0x00, 0x01, 8, false, 0xFF, "C=0 Z=0 N=1 V=0")]
    [InlineData(CalculatorOperation.Subtract, 0x05, 0x05, 8, false, 0x00, "C=1 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.Subtract, 0x05, 0x03, 8, false, 0x02, "C=1 Z=0 N=0 V=0")]
    [InlineData(CalculatorOperation.Subtract, 0x0000, 0x0001, 16, false, 0xFFFF, "C=0 Z=0 N=1 V=0")]
    [InlineData(CalculatorOperation.Subtract, 0x8000, 0x0001, 16, false, 0x7FFF, "C=1 Z=0 N=0 V=1")]
    [InlineData(CalculatorOperation.And, 0xF0, 0x3C, 8, false, 0x30, "C=0 Z=0 N=0 V=0")]
    [InlineData(CalculatorOperation.And, 0xF0, 0x0F, 8, false, 0x00, "C=0 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.Or, 0x80, 0x01, 8, false, 0x81, "C=0 Z=0 N=1 V=0")]
    [InlineData(CalculatorOperation.Xor, 0xFF, 0xFF, 8, false, 0x00, "C=0 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.ShiftLeft, 0x81, 0, 8, false, 0x02, "C=1 Z=0 N=0 V=0")]
    [InlineData(CalculatorOperation.ShiftLeft, 0x40, 0, 8, false, 0x80, "C=0 Z=0 N=1 V=0")]
    [InlineData(CalculatorOperation.ShiftLeft, 0x8000, 0, 16, false, 0x0000, "C=1 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.ShiftRight, 0x81, 0, 8, false, 0x40, "C=1 Z=0 N=0 V=0")]
    [InlineData(CalculatorOperation.ShiftRight, 0x01, 0, 8, true, 0x00, "C=1 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.RotateLeft, 0x80, 0, 8, false, 0x00, "C=1 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.RotateLeft, 0x40, 0, 8, true, 0x81, "C=0 Z=0 N=1 V=0")]
    [InlineData(CalculatorOperation.RotateRight, 0x01, 0, 8, false, 0x00, "C=1 Z=1 N=0 V=0")]
    [InlineData(CalculatorOperation.RotateRight, 0x02, 0, 8, true, 0x81, "C=0 Z=0 N=1 V=0")]
    [InlineData(CalculatorOperation.RotateRight, 0x0001, 0, 16, true, 0x8000, "C=1 Z=0 N=1 V=0")]
    public void An_operation_gives_the_value_and_the_flags_a_6502_would_set(
        CalculatorOperation operation, int a, int b, int bits, bool carryIn, int expected, string flags)
    {
        var width = bits == 8 ? CalculatorWidth.Byte : CalculatorWidth.Word;

        var result = CalculatorMath.Compute(operation, a, b, width, carryIn);

        Assert.Equal(expected, result.Value);
        Assert.Equal(flags, Flags(result));
    }

    [Fact]
    public void Truncating_to_a_byte_keeps_the_low_byte()
    {
        Assert.Equal(0x34, CalculatorMath.Truncate(0x1234, CalculatorWidth.Byte));
        Assert.Equal(0x1234, CalculatorMath.Truncate(0x1234, CalculatorWidth.Word));
        Assert.Equal(0xFFFF, CalculatorMath.Truncate(-1, CalculatorWidth.Word));
    }

    [Theory]
    [InlineData(0xFE, 8, true, -2)]
    [InlineData(0xFE, 8, false, 254)]
    [InlineData(0x7F, 8, true, 127)]
    [InlineData(0x80, 8, true, -128)]
    [InlineData(0xFFFE, 16, true, -2)]
    [InlineData(0x8000, 16, true, -32768)]
    public void A_value_reads_unsigned_or_signed_as_two_s_complement(int value, int bits, bool signed, int expected)
    {
        var width = bits == 8 ? CalculatorWidth.Byte : CalculatorWidth.Word;

        Assert.Equal(expected, CalculatorMath.Read(value, width, signed));
    }

    [Fact]
    public void A_value_is_written_in_binary_hex_and_decimal_padded_to_its_width()
    {
        Assert.Equal("10000000", CalculatorMath.ToBinary(0x80, CalculatorWidth.Byte));
        Assert.Equal("0000000010000000", CalculatorMath.ToBinary(0x80, CalculatorWidth.Word));
        Assert.Equal("$0A", CalculatorMath.ToHex(0x0A, CalculatorWidth.Byte));
        Assert.Equal("$00FE", CalculatorMath.ToHex(0xFE, CalculatorWidth.Word));
        Assert.Equal("254", CalculatorMath.ToDecimal(0xFE, CalculatorWidth.Byte, signed: false));
        Assert.Equal("-2", CalculatorMath.ToDecimal(0xFE, CalculatorWidth.Byte, signed: true));
    }

    [Theory]
    [InlineData(CalculatorBase.Binary, "1111 1110", 8, false, 0xFE)]
    [InlineData(CalculatorBase.Binary, "%101", 8, false, 5)]
    [InlineData(CalculatorBase.Hex, "$fe", 8, false, 0xFE)]
    [InlineData(CalculatorBase.Hex, "FE", 8, false, 0xFE)]
    [InlineData(CalculatorBase.Hex, "0x1234", 16, false, 0x1234)]
    [InlineData(CalculatorBase.Decimal, "254", 8, false, 0xFE)]
    [InlineData(CalculatorBase.Decimal, "-2", 8, true, 0xFE)]
    [InlineData(CalculatorBase.Decimal, "-2", 16, true, 0xFFFE)]
    [InlineData(CalculatorBase.Decimal, "127", 8, true, 0x7F)]
    public void Text_typed_in_any_base_is_read(CalculatorBase numeralBase, string text, int bits, bool signed, int expected)
    {
        var width = bits == 8 ? CalculatorWidth.Byte : CalculatorWidth.Word;

        Assert.True(CalculatorMath.TryParse(numeralBase, text, width, signed, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(CalculatorBase.Binary, "", 8, false)]
    [InlineData(CalculatorBase.Binary, "102", 8, false)]
    [InlineData(CalculatorBase.Binary, "100000000", 8, false)]
    [InlineData(CalculatorBase.Hex, "$1FF", 8, false)]
    [InlineData(CalculatorBase.Hex, "$", 8, false)]
    [InlineData(CalculatorBase.Hex, "$G1", 8, false)]
    [InlineData(CalculatorBase.Decimal, "256", 8, false)]
    [InlineData(CalculatorBase.Decimal, "-1", 8, false)]
    [InlineData(CalculatorBase.Decimal, "128", 8, true)]
    [InlineData(CalculatorBase.Decimal, "-129", 8, true)]
    [InlineData(CalculatorBase.Decimal, "12a", 8, false)]
    public void Text_that_is_no_value_of_that_base_and_width_is_refused(CalculatorBase numeralBase, string text, int bits, bool signed)
    {
        var width = bits == 8 ? CalculatorWidth.Byte : CalculatorWidth.Word;

        Assert.False(CalculatorMath.TryParse(numeralBase, text, width, signed, out _));
    }
}
