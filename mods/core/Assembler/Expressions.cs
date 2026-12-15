namespace RetroComputer.Mods.Core.Assembler;

/// <summary>An expression of an operand, read from the source; evaluated on each pass.</summary>
internal abstract record Expression(int Column);

/// <summary>A number, or a character between quotes.</summary>
internal sealed record NumberExpression(int Column, long Value) : Expression(Column);

/// <summary>A symbol: a label or a name given a value with <c>=</c>.</summary>
internal sealed record SymbolExpression(int Column, string Name) : Expression(Column);

/// <summary>An operator before one operand: <c>-</c>, <c>~</c>, <c>!</c>, and <c>&lt;</c> or <c>&gt;</c> for the low or high byte.</summary>
internal sealed record UnaryExpression(int Column, char Operator, Expression Operand) : Expression(Column);

/// <summary>An operator between two operands: <c>+ - * / % &amp; | ^</c>, and <c>&lt;&lt;</c> or <c>&gt;&gt;</c> written <c>L</c> and <c>R</c>.</summary>
internal sealed record BinaryExpression(int Column, char Operator, Expression Left, Expression Right) : Expression(Column);

/// <summary>Why an expression has no value.</summary>
internal enum EvaluationFailure
{
    None,
    UndefinedSymbol,
    DivisionByZero,
}

/// <summary>Evaluates expressions against the symbols known so far.</summary>
internal static class Evaluator
{
    /// <summary>
    /// The value of <paramref name="expression"/>, or the failure and the expression it comes from: the first
    /// undefined symbol, or the division by zero.
    /// </summary>
    public static (long Value, EvaluationFailure Failure, Expression? Culprit) Evaluate(Expression expression, Func<string, long?> lookup)
    {
        switch (expression)
        {
            case NumberExpression number:
                return (number.Value, EvaluationFailure.None, null);

            case SymbolExpression symbol:
                return lookup(symbol.Name) is { } known ? (known, EvaluationFailure.None, null) : (0, EvaluationFailure.UndefinedSymbol, symbol);

            case UnaryExpression unary:
            {
                var operand = Evaluate(unary.Operand, lookup);
                if (operand.Failure != EvaluationFailure.None)
                    return operand;
                var value = unary.Operator switch
                {
                    '-' => -operand.Value,
                    '~' => ~operand.Value,
                    '!' => operand.Value == 0 ? 1 : 0,
                    '<' => operand.Value & 0xFF,
                    _ => (operand.Value >> 8) & 0xFF,
                };
                return (value, EvaluationFailure.None, null);
            }

            case BinaryExpression binary:
            {
                var left = Evaluate(binary.Left, lookup);
                if (left.Failure != EvaluationFailure.None)
                    return left;
                var right = Evaluate(binary.Right, lookup);
                if (right.Failure != EvaluationFailure.None)
                    return right;
                if (binary.Operator is '/' or '%' && right.Value == 0)
                    return (0, EvaluationFailure.DivisionByZero, binary);

                var value = binary.Operator switch
                {
                    '+' => left.Value + right.Value,
                    '-' => left.Value - right.Value,
                    '*' => left.Value * right.Value,
                    '/' => left.Value / right.Value,
                    '%' => left.Value % right.Value,
                    '&' => left.Value & right.Value,
                    '|' => left.Value | right.Value,
                    '^' => left.Value ^ right.Value,
                    'L' => left.Value << (int)(right.Value & 63),
                    _ => left.Value >> (int)(right.Value & 63),
                };
                return (value, EvaluationFailure.None, null);
            }

            default:
                throw new ArgumentException($"Unknown expression {expression}.", nameof(expression));
        }
    }
}
