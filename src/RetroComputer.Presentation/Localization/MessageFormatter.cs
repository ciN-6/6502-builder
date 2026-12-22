using System.Globalization;
using System.Text;

namespace RetroComputer.Presentation.Localization;

/// <summary>
/// Formats a translated pattern with a message's arguments. The syntax is named arguments
/// (<c>{freq}</c>) and a small subset of ICU MessageFormat:
/// <c>{count, plural, =0 {…} one {# part} other {# parts}}</c> and <c>{kind, select, wire {…} other {…}}</c>; and
/// <c>{address, hex, 4}</c>, a whole number in upper-case hexadecimal with at least so many digits (<c>8002</c>), the
/// same in every language; and <c>{expected, char}</c>, a character code between quotes (<c>'H'</c>), a space as the
/// translated text of <c>core.format.character.space</c> in parentheses so that it shows, and any other code as <c>$</c> and
/// two hexadecimal digits.
/// A placeholder whose argument is missing, or that cannot be read, is written as is.
/// </summary>
internal sealed class MessageFormatter(Localizer localizer, string language, string pattern, Message message)
{
    private readonly StringBuilder _output = new();

    public string Format()
    {
        Append(0, pattern.Length, pound: null);
        return _output.ToString();
    }

    /// <summary>Appends the pattern between <paramref name="start"/> and <paramref name="end"/>.</summary>
    /// <param name="pound">The argument <c>#</c> stands for, inside a plural branch.</param>
    private void Append(int start, int end, MessageArgument? pound)
    {
        var position = start;
        while (position < end)
        {
            var c = pattern[position];
            if (c == '{' && MatchingBrace(position, end) is { } close)
            {
                Placeholder(position, close, pound);
                position = close + 1;
            }
            else
            {
                _output.Append(c == '#' && pound is not null ? Text(pound) : c.ToString());
                position++;
            }
        }
    }

    /// <summary>Appends the placeholder between the braces at <paramref name="open"/> and <paramref name="close"/>.</summary>
    private void Placeholder(int open, int close, MessageArgument? pound)
    {
        var inside = pattern.AsSpan(open + 1, close - open - 1);
        var firstComma = inside.IndexOf(',');
        var name = (firstComma < 0 ? inside : inside[..firstComma]).Trim().ToString();

        if (message.Argument(name) is not { } argument)
        {
            Verbatim(open, close);
            return;
        }

        if (firstComma < 0)
        {
            _output.Append(Text(argument));
            return;
        }

        var afterName = open + 1 + firstComma + 1;
        var secondComma = pattern.IndexOf(',', afterName, close - afterName);
        if (secondComma < 0)
        {
            if (pattern.AsSpan(afterName, close - afterName).Trim() is "char" && Character(argument) is { } character)
                _output.Append(character);
            else
                Verbatim(open, close);
            return;
        }

        var kind = pattern.AsSpan(afterName, secondComma - afterName).Trim();
        if (kind is "hex")
        {
            if (Hexadecimal(argument, pattern.AsSpan(secondComma + 1, close - secondComma - 1).Trim()) is { } hex)
                _output.Append(hex);
            else
                Verbatim(open, close);
            return;
        }

        var branches = Branches(secondComma + 1, close);
        var chosen = kind switch
        {
            "plural" => PluralBranch(branches, argument),
            "select" => SelectBranch(branches, argument),
            _ => null,
        };

        if (chosen is { } branch)
            Append(branch.Start, branch.End, kind is "plural" ? argument : pound);
        else
            Verbatim(open, close);
    }

    /// <summary>A whole number in hexadecimal with at least <paramref name="digits"/> digits; none for anything else.</summary>
    private static string? Hexadecimal(MessageArgument argument, ReadOnlySpan<char> digits)
    {
        if (argument is not NumberArgument { Value: >= 0 and <= long.MaxValue } number || number.Value != Math.Floor(number.Value)
            || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var width) || width > 16)
            return null;
        return ((long)number.Value).ToString("X" + width.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    /// <summary>A character code written so that a space shows; none for anything but a whole number from 0 to 255.</summary>
    private string? Character(MessageArgument argument)
    {
        if (argument is not NumberArgument { Value: >= 0 and <= 255 } number || number.Value != Math.Floor(number.Value))
            return null;
        var code = (int)number.Value;
        if (code == 0x20)
            return "(" + localizer["core.format.character.space"] + ")";
        return code is > 0x20 and < 0x7F ? "'" + (char)code + "'" : "$" + code.ToString("X2", CultureInfo.InvariantCulture);
    }

    private Branch? PluralBranch(List<Branch> branches, MessageArgument argument)
    {
        var (value, decimals) = argument switch
        {
            NumberArgument number => (number.Value, number.Decimals),
            QuantityArgument quantity => (quantity.Value, quantity.Decimals),
            MoneyArgument money => (money.Amount.Cents / 100.0, 2),
            _ => (double.NaN, 0),
        };

        foreach (var branch in branches)
        {
            if (branch.Selector.StartsWith('=')
                && double.TryParse(branch.Selector.AsSpan(1), NumberStyles.Float, CultureInfo.InvariantCulture, out var exact)
                && exact == value)
                return branch;
        }

        return Named(branches, PluralRules.Category(language, value, decimals));
    }

    private static Branch? SelectBranch(List<Branch> branches, MessageArgument argument) =>
        Named(branches, argument switch
        {
            RawArgument raw => raw.Text,
            KeyArgument key => key.TextKey,
            _ => PluralRules.Other,
        });

    private static Branch? Named(List<Branch> branches, string selector)
    {
        Branch? other = null;
        foreach (var branch in branches)
        {
            if (branch.Selector == selector)
                return branch;
            if (branch.Selector == PluralRules.Other)
                other = branch;
        }

        return other;
    }

    /// <summary>Reads <c>selector {pattern} selector {pattern} …</c> between two positions.</summary>
    private List<Branch> Branches(int start, int end)
    {
        var branches = new List<Branch>();
        var position = start;
        while (position < end)
        {
            var open = pattern.IndexOf('{', position, end - position);
            if (open < 0 || MatchingBrace(open, end) is not { } close)
                break;

            var selector = pattern.AsSpan(position, open - position).Trim().ToString();
            branches.Add(new Branch(selector, open + 1, close));
            position = close + 1;
        }

        return branches;
    }

    /// <summary>The position of the brace that closes the one at <paramref name="open"/>, before <paramref name="end"/>.</summary>
    private int? MatchingBrace(int open, int end)
    {
        var depth = 0;
        for (var position = open; position < end; position++)
        {
            if (pattern[position] == '{')
                depth++;
            else if (pattern[position] == '}' && --depth == 0)
                return position;
        }

        return null;
    }

    private void Verbatim(int open, int close) => _output.Append(pattern, open, close - open + 1);

    private string Text(MessageArgument argument) => argument switch
    {
        RawArgument raw => raw.Text,
        KeyArgument key => localizer[key.TextKey],
        NumberArgument number => localizer.FormatNumber(number.Value, number.Decimals),
        QuantityArgument quantity => localizer.FormatQuantity(quantity.Value, quantity.Unit, quantity.Decimals),
        MoneyArgument money => localizer.FormatMoney(money.Amount),
        MessageInMessage inner => localizer.Format(inner.Inner),
        _ => throw new NotSupportedException($"Argument kind {argument.GetType().Name}."),
    };

    private readonly record struct Branch(string Selector, int Start, int End);
}
