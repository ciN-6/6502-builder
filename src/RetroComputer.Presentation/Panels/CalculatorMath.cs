using System.Globalization;

namespace RetroComputer.Presentation.Panels;

/// <summary>How wide the Calculator's values are.</summary>
public enum CalculatorWidth
{
    /// <summary>8 bits.</summary>
    Byte,

    /// <summary>16 bits.</summary>
    Word,
}

/// <summary>The base a value is written in.</summary>
public enum CalculatorBase
{
    Binary,
    Hex,
    Decimal,
}

/// <summary>What the Calculator computes from A and B.</summary>
public enum CalculatorOperation
{
    Add,
    Subtract,
    And,
    Or,
    Xor,
    ShiftLeft,
    ShiftRight,
    RotateLeft,
    RotateRight,
}

/// <summary>The carry, zero, negative and overflow flags a 6502 sets.</summary>
public readonly record struct CalculatorFlags(bool Carry, bool Zero, bool Negative, bool Overflow);

/// <summary>A computed value, unsigned, at the width asked, with its flags.</summary>
public readonly record struct CalculatorResult(int Value, CalculatorFlags Flags);

/// <summary>
/// The Calculator's arithmetic: conversions between binary, hex and decimal, the unsigned and the signed (two's
/// complement) reading, and each operation with the flags a 6502 would set, at 8 or 16 bits (at 16 bits, the same
/// rules apply to bit 15). Pure: it holds nothing.
/// </summary>
public static class CalculatorMath
{
    /// <summary>The bits of a width.</summary>
    public static int Bits(CalculatorWidth width) => width == CalculatorWidth.Byte ? 8 : 16;

    /// <summary>The largest unsigned value of a width.</summary>
    public static int Mask(CalculatorWidth width) => (1 << Bits(width)) - 1;

    /// <summary>The low bits of <paramref name="value"/> that fit the width.</summary>
    public static int Truncate(int value, CalculatorWidth width) => value & Mask(width);

    /// <summary>The value as the reading takes it: its two's complement meaning when signed.</summary>
    public static int Read(int value, CalculatorWidth width, bool signed)
    {
        value = Truncate(value, width);
        return signed && (value & SignBit(width)) != 0 ? value - (1 << Bits(width)) : value;
    }

    /// <summary>The value in binary, padded to the width.</summary>
    public static string ToBinary(int value, CalculatorWidth width) =>
        Convert.ToString(Truncate(value, width), 2).PadLeft(Bits(width), '0');

    /// <summary>The value in hex with its <c>$</c>, padded to the width.</summary>
    public static string ToHex(int value, CalculatorWidth width) =>
        "$" + Truncate(value, width).ToString("X" + Bits(width) / 4, CultureInfo.InvariantCulture);

    /// <summary>The value in decimal, as the reading takes it.</summary>
    public static string ToDecimal(int value, CalculatorWidth width, bool signed) =>
        Read(value, width, signed).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads text typed in a base: spaces ignored; <c>%</c> before binary, <c>$</c> or <c>0x</c> before hex allowed;
    /// decimal may carry a minus sign when the reading is signed. Fails on anything else, or a value the width
    /// (and the reading) cannot hold.
    /// </summary>
    public static bool TryParse(CalculatorBase numeralBase, string? text, CalculatorWidth width, bool signed, out int value)
    {
        value = 0;
        var digits = (text ?? "").Replace(" ", "", StringComparison.Ordinal);
        switch (numeralBase)
        {
            case CalculatorBase.Binary:
                return TryRadix(Strip(digits, "%"), 2, width, out value);
            case CalculatorBase.Hex:
                digits = Strip(Strip(digits, "$"), "0x");
                return TryRadix(digits, 16, width, out value);
            default:
                var negative = digits.StartsWith('-');
                if (negative && !signed)
                    return false;
                if (!TryRadix(negative ? digits[1..] : digits, 10, null, out var magnitude))
                    return false;
                var number = negative ? -magnitude : magnitude;
                var limit = 1 << (Bits(width) - 1);
                if (signed ? number < -limit || number >= limit : number > Mask(width))
                    return false;
                value = Truncate(number, width);
                return true;
        }
    }

    /// <summary>The result of an operation on A and B at a width, the flags a 6502 would set.</summary>
    /// <param name="carryIn">The carry a rotation shifts in; the other operations ignore it.</param>
    public static CalculatorResult Compute(CalculatorOperation operation, int a, int b, CalculatorWidth width, bool carryIn = false)
    {
        a = Truncate(a, width);
        b = Truncate(b, width);
        var sign = SignBit(width);
        var carry = false;
        var overflow = false;
        int result;
        switch (operation)
        {
            case CalculatorOperation.Add:
                var sum = a + b;
                result = Truncate(sum, width);
                carry = sum > Mask(width);
                overflow = ((a ^ result) & (b ^ result) & sign) != 0;
                break;
            case CalculatorOperation.Subtract:
                // SEC then SBC: A + not B + 1, so the carry stays set while nothing is borrowed.
                result = Truncate(a - b, width);
                carry = a >= b;
                overflow = ((a ^ b) & (a ^ result) & sign) != 0;
                break;
            case CalculatorOperation.And:
                result = a & b;
                break;
            case CalculatorOperation.Or:
                result = a | b;
                break;
            case CalculatorOperation.Xor:
                result = a ^ b;
                break;
            case CalculatorOperation.ShiftLeft:
                carry = (a & sign) != 0;
                result = Truncate(a << 1, width);
                break;
            case CalculatorOperation.ShiftRight:
                carry = (a & 1) != 0;
                result = a >> 1;
                break;
            case CalculatorOperation.RotateLeft:
                carry = (a & sign) != 0;
                result = Truncate(a << 1, width) | (carryIn ? 1 : 0);
                break;
            default:
                carry = (a & 1) != 0;
                result = (a >> 1) | (carryIn ? sign : 0);
                break;
        }

        return new CalculatorResult(result, new CalculatorFlags(carry, result == 0, (result & sign) != 0, overflow));
    }

    private static int SignBit(CalculatorWidth width) => 1 << (Bits(width) - 1);

    private static string Strip(string text, string prefix) =>
        text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? text[prefix.Length..] : text;

    private static bool TryRadix(string digits, int radix, CalculatorWidth? width, out int value)
    {
        value = 0;
        if (digits.Length == 0 || digits.Length > 20)
            return false;
        long total = 0;
        foreach (var c in digits)
        {
            var digit = c is >= '0' and <= '9' ? c - '0'
                : c is >= 'a' and <= 'f' ? c - 'a' + 10
                : c is >= 'A' and <= 'F' ? c - 'A' + 10
                : 99;
            if (digit >= radix)
                return false;
            total = total * radix + digit;
            if (total > int.MaxValue / 64)
                return false;
        }

        if (width is { } w && total > Mask(w))
            return false;
        value = (int)total;
        return true;
    }
}
