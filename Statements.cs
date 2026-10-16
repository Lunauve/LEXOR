#nullable enable

using System.Collections.Generic;

namespace LEXOR
{
    public abstract record Statement;

    public sealed record DeclarationStatement(Token DataType, IReadOnlyList<VariableDeclaration> Variables) : Statement;

    public sealed record VariableDeclaration(Token Name, Expression? Initializer);

    public sealed record ExpressionStatement(Expression Expression) : Statement;

    public sealed record PrintStatement(Expression Value) : Statement;

    // SCAN: x, y   Keyword is kept so input errors can report the line.
    public sealed record ScanStatement(Token Keyword, IReadOnlyList<Token> Variables) : Statement;

    public sealed record ScriptProgram(
        IReadOnlyList<DeclarationStatement> Declarations,
        IReadOnlyList<Statement> Statements);
}
