using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Assembler;

/// <summary>
/// Reads a source in vasm's oldstyle syntax, line by line, into statements, the segments the editor colours
/// and the errors of syntax. A label starts in column 1; an instruction or a directive is indented.
/// </summary>
internal sealed class OldstyleParser
{
    private readonly InstructionSet _instructions;
    private readonly List<SourceLine> _lines = [];
    private readonly List<AssemblerError> _errors = [];
    private readonly List<SourceSegment> _segments = [];
    private int _line;

    public OldstyleParser(InstructionSet instructions) => _instructions = instructions;

    /// <summary>The lines read, one per line of the source.</summary>
    public IReadOnlyList<SourceLine> Lines => _lines;

    /// <summary>The errors of syntax, one per line at most.</summary>
    public IReadOnlyList<AssemblerError> Errors => _errors;

    /// <summary>What each piece of the source is.</summary>
    public IReadOnlyList<SourceSegment> Segments => _segments;

    public void Parse(string source)
    {
        var start = 0;
        for (_line = 1; ; _line++)
        {
            var end = source.IndexOf('\n', start);
            var text = end < 0 ? source[start..] : source[start..end];
            if (text.EndsWith('\r'))
                text = text[..^1];
            ParseLine(text);
            if (end < 0)
                break;
            start = end + 1;
        }
    }

    private void ParseLine(string text)
    {
        var commentStart = CommentStart(text);
        if (commentStart < text.Length)
            _segments.Add(new SourceSegment(_line, commentStart + 1, text.Length - commentStart, SegmentKind.Comment));
        var code = text[..commentStart];

        string? label = null;
        var labelColumn = 0;
        try
        {
            var statement = ParseCode(code, ref label, ref labelColumn);
            _lines.Add(new SourceLine(_line, label, labelColumn, statement));
        }
        catch (SyntaxError error)
        {
            _errors.Add(new AssemblerError(error.Key, _line, error.Column, error.Arguments));
            _lines.Add(new SourceLine(_line, label, labelColumn, null));
        }
    }

    private Statement? ParseCode(string code, ref string? label, ref int labelColumn)
    {
        var i = 0;
        if (code.Length > 0 && !IsBlank(code[0]))
        {
            if (IsIdentifierStart(code[0]))
            {
                var end = IdentifierEnd(code, 0);
                var name = code[..end];
                var colon = end < code.Length && code[end] == ':';
                var next = SkipBlanks(code, end);
                if (!colon && next < code.Length && code[next] == '=')
                    return ParseSymbol(code, 0, name, next);

                if (!colon && _instructions.Has(name))
                {
                    _segments.Add(new SourceSegment(_line, 1, end, SegmentKind.Mnemonic));
                    throw new SyntaxError(AssemblerErrors.InstructionInColumnOne, 1, TextArgument.Raw("mnemonic", name));
                }

                label = name;
                labelColumn = 1;
                i = colon ? end + 1 : end;
                _segments.Add(new SourceSegment(_line, 1, i, SegmentKind.Label));
            }
            else if (code[0] == '.')
            {
                var end = IdentifierEnd(code, 1);
                var name = code[..end];
                _segments.Add(new SourceSegment(_line, 1, end, SegmentKind.Directive));
                throw Directive(name) is null
                    ? new SyntaxError(AssemblerErrors.InvalidLabel, 1, TextArgument.Raw("text", name))
                    : new SyntaxError(AssemblerErrors.DirectiveInColumnOne, 1, TextArgument.Raw("directive", name));
            }
            else
            {
                var end = 0;
                while (end < code.Length && !IsBlank(code[end])) end++;
                throw new SyntaxError(AssemblerErrors.InvalidLabel, 1, TextArgument.Raw("text", code[..end]));
            }
        }

        i = SkipBlanks(code, i);
        if (i == code.Length)
            return null;

        if (code[i] == '.')
        {
            var end = IdentifierEnd(code, i + 1);
            var name = code[i..end];
            _segments.Add(new SourceSegment(_line, i + 1, end - i, SegmentKind.Directive));
            var kind = Directive(name)
                ?? throw new SyntaxError(AssemblerErrors.UnknownDirective, i + 1, TextArgument.Raw("directive", name));
            return ParseDirective(code, i + 1, kind, end);
        }

        if (!IsIdentifierStart(code[i]))
            throw new SyntaxError(AssemblerErrors.Unexpected, i + 1, TextArgument.Raw("text", code[i].ToString()));

        var wordEnd = IdentifierEnd(code, i);
        var word = code[i..wordEnd];
        if (label is null && wordEnd < code.Length && code[wordEnd] == ':')
        {
            // A label may be indented when it ends with a colon.
            label = word;
            labelColumn = i + 1;
            _segments.Add(new SourceSegment(_line, i + 1, wordEnd + 1 - i, SegmentKind.Label));
            i = SkipBlanks(code, wordEnd + 1);
            if (i == code.Length)
                return null;
            if (code[i] == '.')
                return ParseCode(new string(' ', i) + code[i..], ref label, ref labelColumn);
            if (!IsIdentifierStart(code[i]))
                throw new SyntaxError(AssemblerErrors.Unexpected, i + 1, TextArgument.Raw("text", code[i].ToString()));
            wordEnd = IdentifierEnd(code, i);
            word = code[i..wordEnd];
        }

        var afterWord = SkipBlanks(code, wordEnd);
        if (label is null && afterWord < code.Length && code[afterWord] == '=')
            return ParseSymbol(code, i, word, afterWord);

        _segments.Add(new SourceSegment(_line, i + 1, wordEnd - i, SegmentKind.Mnemonic));
        if (!_instructions.Has(word))
            throw new SyntaxError(AssemblerErrors.UnknownMnemonic, i + 1, TextArgument.Raw("mnemonic", word));

        return ParseInstruction(code, i + 1, word.ToUpperInvariant(), wordEnd);
    }

    private SymbolStatement ParseSymbol(string code, int nameIndex, string name, int equals)
    {
        _segments.Add(new SourceSegment(_line, nameIndex + 1, name.Length, SegmentKind.Label));
        _segments.Add(new SourceSegment(_line, equals + 1, 1, SegmentKind.Operand));
        var tokens = Tokenize(code, equals + 1);
        if (tokens.Count == 0)
            throw new SyntaxError(AssemblerErrors.OperandExpected, EndColumn(code));
        var value = ParseWhole(tokens, 0, tokens.Count, EndColumn(code), lowHigh: false);
        return new SymbolStatement(_line, nameIndex + 1, name, value);
    }

    private DirectiveStatement ParseDirective(string code, int column, DirectiveKind kind, int operandStart)
    {
        var tokens = Tokenize(code, operandStart);
        var endColumn = EndColumn(code);
        if (tokens.Count == 0)
            throw new SyntaxError(AssemblerErrors.OperandExpected, endColumn);

        var items = new List<DataItem>();
        var from = 0;
        foreach (var to in TopLevelCommas(tokens))
        {
            var itemEnd = to < tokens.Count ? tokens[to].Column : endColumn;
            if (from == to)
                throw new SyntaxError(AssemblerErrors.OperandExpected, itemEnd);

            if (kind is DirectiveKind.Byte or DirectiveKind.Asciiz && to - from == 1 && tokens[from].Kind == TokenKind.String)
                items.Add(new DataItem(tokens[from].Column, null, tokens[from].Text));
            else
                items.Add(new DataItem(tokens[from].Column, ParseWhole(tokens, from, to, itemEnd, lowHigh: kind != DirectiveKind.Org), null));
            from = to + 1;
        }

        if (kind == DirectiveKind.Org && items.Count > 1)
            throw new SyntaxError(AssemblerErrors.Unexpected, items[1].Column - 1, TextArgument.Raw("text", ","));

        return new DirectiveStatement(_line, column, kind, items);
    }

    private InstructionStatement ParseInstruction(string code, int column, string mnemonic, int operandStart)
    {
        var tokens = Tokenize(code, operandStart);
        var endColumn = EndColumn(code);
        var count = tokens.Count;

        if (count == 0)
            return Instruction(column, mnemonic, OperandForm.None, null, null);

        if (count == 1 && tokens[0].Kind == TokenKind.Identifier && tokens[0].Text is "a" or "A"
            && _instructions.HasMode(mnemonic, AddressingMode.Accumulator))
            return Instruction(column, mnemonic, OperandForm.Accumulator, null, null);

        if (Is(tokens[0], "#"))
            return Instruction(column, mnemonic, OperandForm.Immediate, ParseWhole(tokens, 1, count, endColumn, lowHigh: true), null);

        if (_instructions.HasMode(mnemonic, AddressingMode.ZeroPageRelative))
        {
            var commas = TopLevelCommas(tokens);
            if (commas.Count != 2)
                throw new SyntaxError(AssemblerErrors.InvalidAddressingMode, column, TextArgument.Raw("mnemonic", mnemonic.ToLowerInvariant()));
            var comma = commas[0];
            return Instruction(column, mnemonic, OperandForm.ZeroPageRelative,
                ParseWhole(tokens, 0, comma, tokens[comma].Column, lowHigh: false),
                ParseWhole(tokens, comma + 1, count, endColumn, lowHigh: false));
        }

        if (Is(tokens[0], "("))
        {
            var close = MatchingParenthesis(tokens, 0);
            if (close == count - 1)
            {
                // The whole operand is between parentheses: indirect.
                if (count >= 5 && Is(tokens[count - 3], ",") && IsRegister(tokens[count - 2], 'x'))
                    return Instruction(column, mnemonic, OperandForm.IndirectX, ParseWhole(tokens, 1, count - 3, tokens[count - 3].Column, lowHigh: false), null);
                return Instruction(column, mnemonic, OperandForm.Indirect, ParseWhole(tokens, 1, close, tokens[close].Column, lowHigh: false), null);
            }

            if (close == count - 3 && Is(tokens[count - 2], ",") && IsRegister(tokens[count - 1], 'y'))
                return Instruction(column, mnemonic, OperandForm.IndirectY, ParseWhole(tokens, 1, close, tokens[close].Column, lowHigh: false), null);
        }

        if (count >= 3 && Is(tokens[count - 2], ","))
        {
            if (IsRegister(tokens[count - 1], 'x'))
                return Instruction(column, mnemonic, OperandForm.AddressX, ParseWhole(tokens, 0, count - 2, tokens[count - 2].Column, lowHigh: false), null);
            if (IsRegister(tokens[count - 1], 'y'))
                return Instruction(column, mnemonic, OperandForm.AddressY, ParseWhole(tokens, 0, count - 2, tokens[count - 2].Column, lowHigh: false), null);
        }

        return Instruction(column, mnemonic, OperandForm.Address, ParseWhole(tokens, 0, count, endColumn, lowHigh: false), null);
    }

    private InstructionStatement Instruction(int column, string mnemonic, OperandForm form, Expression? operand, Expression? target)
    {
        var (shortMode, longMode) = Modes(mnemonic, form);
        if (shortMode is null && longMode is null)
            throw new SyntaxError(AssemblerErrors.InvalidAddressingMode, column, TextArgument.Raw("mnemonic", mnemonic.ToLowerInvariant()));
        return new InstructionStatement(_line, column, mnemonic, form, shortMode, longMode, operand, target);
    }

    private (AddressingMode? Short, AddressingMode? Long) Modes(string mnemonic, OperandForm form)
    {
        AddressingMode? Has(AddressingMode mode) => _instructions.HasMode(mnemonic, mode) ? mode : null;

        return form switch
        {
            OperandForm.None => (Has(AddressingMode.Implied) ?? Has(AddressingMode.Stack) ?? Has(AddressingMode.Accumulator), null),
            OperandForm.Accumulator => (Has(AddressingMode.Accumulator), null),
            OperandForm.Immediate => (Has(AddressingMode.Immediate), null),
            OperandForm.Address when _instructions.HasMode(mnemonic, AddressingMode.Relative) => (AddressingMode.Relative, null),
            OperandForm.Address => (Has(AddressingMode.ZeroPage), Has(AddressingMode.Absolute)),
            OperandForm.AddressX => (Has(AddressingMode.ZeroPageX), Has(AddressingMode.AbsoluteX)),
            OperandForm.AddressY => (Has(AddressingMode.ZeroPageY), Has(AddressingMode.AbsoluteY)),
            OperandForm.Indirect => (Has(AddressingMode.ZeroPageIndirect), Has(AddressingMode.AbsoluteIndirect)),
            OperandForm.IndirectX => (Has(AddressingMode.ZeroPageXIndirect), Has(AddressingMode.AbsoluteXIndirect)),
            OperandForm.IndirectY => (Has(AddressingMode.ZeroPageIndirectY), null),
            _ => (Has(AddressingMode.ZeroPageRelative), null),
        };
    }

    // Expressions, from the loosest operator to the tightest, as vasm binds them: | ^ & + - * / % << >>,
    // then the unary - ~ !. A leading < or > takes the low or high byte of the whole expression.

    private Expression ParseWhole(List<Token> tokens, int from, int to, int endColumn, bool lowHigh)
    {
        var reader = new TokenReader(tokens, from, to, endColumn);
        Expression expression;
        if (lowHigh && reader.Peek() is { Kind: TokenKind.Operator, Text: "<" or ">" } selector)
        {
            reader.Next();
            expression = new UnaryExpression(selector.Column, selector.Text[0], ParseOr(reader));
        }
        else
        {
            expression = ParseOr(reader);
        }

        if (reader.Peek() is { } extra)
            throw new SyntaxError(AssemblerErrors.Unexpected, extra.Column, TextArgument.Raw("text", extra.Text));
        return expression;
    }

    private static Expression ParseOr(TokenReader reader) => ParseBinary(reader, 0);

    private const int BinaryLevels = 6;

    private static bool AtLevel(int level, string op) => level switch
    {
        0 => op == "|",
        1 => op == "^",
        2 => op == "&",
        3 => op is "+" or "-",
        4 => op is "*" or "/" or "%",
        _ => op is "<<" or ">>",
    };

    private static Expression ParseBinary(TokenReader reader, int level)
    {
        if (level == BinaryLevels)
            return ParseUnary(reader);

        var left = ParseBinary(reader, level + 1);
        while (reader.Peek() is { Kind: TokenKind.Operator } token && AtLevel(level, token.Text))
        {
            reader.Next();
            var right = ParseBinary(reader, level + 1);
            var op = token.Text switch { "<<" => 'L', ">>" => 'R', _ => token.Text[0] };
            left = new BinaryExpression(token.Column, op, left, right);
        }
        return left;
    }

    private static Expression ParseUnary(TokenReader reader)
    {
        if (reader.Peek() is { Kind: TokenKind.Operator, Text: "-" or "~" or "!" } token)
        {
            reader.Next();
            return new UnaryExpression(token.Column, token.Text[0], ParseUnary(reader));
        }
        return ParsePrimary(reader);
    }

    private static Expression ParsePrimary(TokenReader reader)
    {
        var token = reader.Next()
            ?? throw new SyntaxError(AssemblerErrors.OperandExpected, reader.EndColumn);

        switch (token.Kind)
        {
            case TokenKind.Number:
                return new NumberExpression(token.Column, token.Value);
            case TokenKind.Identifier:
                return new SymbolExpression(token.Column, token.Text);
            case TokenKind.String:
                if (token.Text.Length != 1)
                    throw new SyntaxError(AssemblerErrors.StringAsNumber, token.Column, TextArgument.Raw("text", token.Source));
                return new NumberExpression(token.Column, token.Text[0]);
        }

        if (token.Text == "(")
        {
            var inner = ParseOr(reader);
            if (reader.Peek() is not { Text: ")" })
            {
                if (reader.Peek() is { } extra)
                    throw new SyntaxError(AssemblerErrors.Unexpected, extra.Column, TextArgument.Raw("text", extra.Text));
                throw new SyntaxError(AssemblerErrors.ParenthesisNotClosed, token.Column);
            }
            reader.Next();
            return inner;
        }

        throw new SyntaxError(AssemblerErrors.Unexpected, token.Column, TextArgument.Raw("text", token.Text));
    }

    private static int MatchingParenthesis(List<Token> tokens, int open)
    {
        var depth = 0;
        for (var i = open; i < tokens.Count; i++)
        {
            if (Is(tokens[i], "(")) depth++;
            else if (Is(tokens[i], ")") && --depth == 0) return i;
        }
        throw new SyntaxError(AssemblerErrors.ParenthesisNotClosed, tokens[open].Column);
    }

    /// <summary>The indexes of the commas outside parentheses, then the count of tokens.</summary>
    private static List<int> TopLevelCommas(List<Token> tokens)
    {
        var commas = new List<int>();
        var depth = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (Is(tokens[i], "(")) depth++;
            else if (Is(tokens[i], ")")) depth--;
            else if (depth == 0 && Is(tokens[i], ",")) commas.Add(i);
        }
        commas.Add(tokens.Count);
        return commas;
    }

    private static bool Is(Token token, string text) => token.Kind == TokenKind.Operator && token.Text == text;

    private static bool IsRegister(Token token, char register) =>
        token.Kind == TokenKind.Identifier && token.Text.Length == 1 && char.ToLowerInvariant(token.Text[0]) == register;

    // Tokens.

    private List<Token> Tokenize(string code, int start)
    {
        var tokens = new List<Token>();
        var i = start;
        while (true)
        {
            i = SkipBlanks(code, i);
            if (i >= code.Length)
                break;

            var c = code[i];
            var valueExpected = tokens.Count == 0 || tokens[^1] is { Kind: TokenKind.Operator, Text: not ")" };
            Token token;
            if (c == '$')
            {
                token = Number(code, i, i + 1, 16, IsHexDigit);
            }
            else if (c == '%' && valueExpected && i + 1 < code.Length && code[i + 1] is '0' or '1')
            {
                token = Number(code, i, i + 1, 2, digit => digit is '0' or '1');
            }
            else if (char.IsAsciiDigit(c))
            {
                token = Number(code, i, i, 10, char.IsAsciiDigit);
            }
            else if (c is '"' or '\'')
            {
                var close = code.IndexOf(c, i + 1);
                if (close < 0)
                {
                    _segments.Add(new SourceSegment(_line, i + 1, code.Length - i, SegmentKind.String));
                    throw new SyntaxError(AssemblerErrors.UnterminatedString, i + 1);
                }
                for (var k = i + 1; k < close; k++)
                {
                    if (code[k] > 127)
                    {
                        _segments.Add(new SourceSegment(_line, i + 1, close + 1 - i, SegmentKind.String));
                        throw new SyntaxError(AssemblerErrors.NotAscii, k + 1, TextArgument.Raw("character", code[k].ToString()));
                    }
                }
                token = new Token(TokenKind.String, i + 1, close + 1 - i, code[(i + 1)..close], 0, code[i..(close + 1)]);
            }
            else if (IsIdentifierStart(c))
            {
                var end = IdentifierEnd(code, i);
                token = new Token(TokenKind.Identifier, i + 1, end - i, code[i..end], 0, code[i..end]);
            }
            else if ((c is '<' or '>') && i + 1 < code.Length && code[i + 1] == c)
            {
                token = new Token(TokenKind.Operator, i + 1, 2, code.Substring(i, 2), 0, code.Substring(i, 2));
            }
            else if (c is '#' or '(' or ')' or ',' or '+' or '-' or '*' or '/' or '%' or '&' or '|' or '^' or '~' or '!' or '<' or '>')
            {
                token = new Token(TokenKind.Operator, i + 1, 1, c.ToString(), 0, c.ToString());
            }
            else
            {
                throw new SyntaxError(AssemblerErrors.Unexpected, i + 1, TextArgument.Raw("text", c.ToString()));
            }

            tokens.Add(token);
            _segments.Add(new SourceSegment(_line, token.Column, token.Length, token.Kind switch
            {
                TokenKind.Number => SegmentKind.Number,
                TokenKind.String => SegmentKind.String,
                _ => SegmentKind.Operand,
            }));
            i = token.Column - 1 + token.Length;
        }
        return tokens;
    }

    private Token Number(string code, int start, int digits, int radix, Func<char, bool> isDigit)
    {
        var end = digits;
        while (end < code.Length && (char.IsAsciiLetterOrDigit(code[end]) || code[end] == '_')) end++;
        var text = code[start..end];

        long value = 0;
        var valid = end > digits;
        for (var k = digits; valid && k < end; k++)
        {
            valid = isDigit(code[k]);
            if (valid)
            {
                value = value * radix + HexValue(code[k]);
                valid = value <= uint.MaxValue;
            }
        }

        if (!valid)
        {
            _segments.Add(new SourceSegment(_line, start + 1, end - start, SegmentKind.Number));
            throw new SyntaxError(AssemblerErrors.InvalidNumber, start + 1, TextArgument.Raw("text", text));
        }
        return new Token(TokenKind.Number, start + 1, end - start, text, value, text);
    }

    // Characters.

    private static DirectiveKind? Directive(string name) => name.ToLowerInvariant() switch
    {
        ".org" => DirectiveKind.Org,
        ".word" => DirectiveKind.Word,
        ".byte" => DirectiveKind.Byte,
        ".asciiz" => DirectiveKind.Asciiz,
        _ => null,
    };

    /// <summary>Where the comment starts: the first <c>;</c> outside a string, or the end of the line.</summary>
    private static int CommentStart(string text)
    {
        var quote = '\0';
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == ';')
            {
                return i;
            }
        }
        return text.Length;
    }

    /// <summary>The column just after the last character of the code that is not blank.</summary>
    private static int EndColumn(string code) => code.TrimEnd().Length + 1;

    private static bool IsBlank(char c) => c is ' ' or '\t';

    private static bool IsIdentifierStart(char c) => char.IsAsciiLetter(c) || c == '_';

    private static bool IsHexDigit(char c) => char.IsAsciiHexDigit(c);

    private static int HexValue(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;

    private static int IdentifierEnd(string code, int start)
    {
        var end = start;
        while (end < code.Length && (char.IsAsciiLetterOrDigit(code[end]) || code[end] == '_')) end++;
        return end;
    }

    private static int SkipBlanks(string code, int i)
    {
        while (i < code.Length && IsBlank(code[i])) i++;
        return i;
    }

    private enum TokenKind
    {
        Number,
        String,
        Identifier,
        Operator,
    }

    /// <param name="Text">The identifier, the operator, the digits as written, or a string's characters between its quotes.</param>
    /// <param name="Source">The token as written, quotes included.</param>
    private sealed record Token(TokenKind Kind, int Column, int Length, string Text, long Value, string Source);

    private sealed class TokenReader(List<Token> tokens, int from, int to, int endColumn)
    {
        private int _next = from;

        public int EndColumn => endColumn;

        public Token? Peek() => _next < to ? tokens[_next] : null;

        public Token? Next() => _next < to ? tokens[_next++] : null;
    }

    private sealed class SyntaxError(string key, int column, params TextArgument[] arguments) : Exception(key)
    {
        public string Key { get; } = key;

        public int Column { get; } = column;

        public IReadOnlyList<TextArgument> Arguments { get; } = arguments;
    }
}
