using System.Text;

namespace RetroComputer.Presentation.Localization;

/// <summary>
/// Formats a translated pattern with a message's arguments: named arguments (<c>{freq}</c>).
/// </summary>
internal sealed class MessageFormatter(Localizer localizer, string pattern, Message message)
{
    private readonly StringBuilder _output = new();
    private int _position;

    public string Format()
    {
        while (_position < pattern.Length)
        {
            var c = pattern[_position];
            if (c == '{')
                Placeholder();
            else
            {
                _output.Append(c);
                _position++;
            }
        }

        return _output.ToString();
    }

    private void Placeholder()
    {
        var start = _position;
        var end = pattern.IndexOf('}', start);
        if (end < 0)
        {
            _output.Append(pattern, start, pattern.Length - start);
            _position = pattern.Length;
            return;
        }

        var name = pattern[(start + 1)..end].Trim();
        _position = end + 1;
        if (message.Argument(name) is { } argument)
            _output.Append(Text(argument));
        else
            _output.Append(pattern, start, end + 1 - start);
    }

    private string Text(MessageArgument argument) => argument switch
    {
        RawArgument raw => raw.Text,
        KeyArgument key => localizer[key.TextKey],
        NumberArgument number => localizer.FormatNumber(number.Value, number.Decimals),
        QuantityArgument quantity => localizer.FormatQuantity(quantity.Value, quantity.Unit, quantity.Decimals),
        _ => throw new NotSupportedException($"Argument kind {argument.GetType().Name}."),
    };
}
