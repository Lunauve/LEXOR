#nullable enable

using System.Collections.Generic;

namespace LEXOR
{
    public abstract record Statement;

    public sealed record DeclarationStatement(Token DataType, IReadOnlyList<VariableDeclaration> Variables) : Statement;

    public sealed record VariableDeclaration(Token Name, Expression? Initializer);

    public sealed record ExpressionStatement(Expression Expression) : Statement;

    public sealed record PrintStatement(Expression Value) : Statement;

    public sealed record ScanStatement(Token Keyword, IReadOnlyList<Token> Variables) : Statement;

    public sealed record IfStatement(
        Token Keyword,
        Expression Condition,
        IReadOnlyList<Statement> ThenBranch,
        IReadOnlyList<Statement>? ElseBranch) : Statement;

    public sealed record ForStatement(
        Token Keyword,
        Expression? Initialization,
        Expression? Condition,
        Expression? Update,
        IReadOnlyList<Statement> Body) : Statement;

    public sealed record RepeatStatement(
        Token Keyword,
        Expression Condition,
        IReadOnlyList<Statement> Body) : Statement;

    public sealed record ScriptProgram(
        IReadOnlyList<DeclarationStatement> Declarations,
        IReadOnlyList<Statement> Statements);
}
