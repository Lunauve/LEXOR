#nullable enable

namespace LEXOR
{
    public abstract record Expression;

    public sealed record LiteralExpression(object? Value) : Expression;

    public sealed record VariableExpression(Token Name) : Expression;

    public sealed record AssignmentExpression(Token Name, Expression Value) : Expression;

    public sealed record UnaryExpression(Token Operator, Expression Operand) : Expression;

    public sealed record ConcatenationExpression(Expression Left, Token Operator, Expression Right) : Expression;

    // Arithmetic (+ - * / %) and comparison (> < >= <= == <>). Keeps the
    // operator token so errors can report the line.
    public sealed record BinaryExpression(Expression Left, Token Operator, Expression Right) : Expression;

    // ( expression ). Kept as its own node so the AST tree shows the parentheses.
    public sealed record GroupingExpression(Expression Inner) : Expression;
}
