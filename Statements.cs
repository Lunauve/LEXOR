// Nullable scoped to this file only (see CLAUDE.md conventions), so the
// optional `Expression? Initializer` is meaningful.
#nullable enable

using System.Collections.Generic;

namespace LEXOR
{
    // ABSTRACT SYNTAX TREE — STATEMENTS AND THE PROGRAM ROOT.
    //
    // A statement is one line of LEXOR that DOES something (declares, assigns,
    // prints) rather than producing a value. LEXOR is "one statement per line",
    // so the parser produces one Statement per EndOfLine-terminated line.
    //
    // Scope: increment 1 only — declarations, assignment, and PRINT. SCAN and the
    // control-flow statements (IF / ELSE IF / ELSE, FOR, REPEAT WHEN) are added
    // in later increments.
    public abstract record Statement;

    // One `DECLARE <type> <variable>, <variable>, ...` line, e.g.
    //   DECLARE INT x, y, z=5
    // DataType is the type keyword token (Int, Float, Char, or Bool); every
    // variable on the line shares it.
    public sealed record DeclarationStatement(Token DataType, IReadOnlyList<VariableDeclaration> Variables) : Statement;

    // A single entry in a DECLARE list: `x` or `z=5`.
    // Initializer is null when no `=value` is given (`x`, `y` above).
    // Not a Statement itself — it only ever appears inside a DeclarationStatement.
    public sealed record VariableDeclaration(Token Name, Expression? Initializer);

    // A line consisting of a single expression evaluated for its side effect.
    // In increment 1 that is always an assignment (`x=y=4`, `a_1='c'`); the
    // assignment itself lives in the AssignmentExpression this wraps.
    public sealed record ExpressionStatement(Expression Expression) : Statement;

    // `PRINT: <expression>` — evaluates the expression (typically a chain of
    // ConcatenationExpressions joined by `&`) and writes it to the console pane.
    public sealed record PrintStatement(Expression Value) : Statement;

    // The root of the tree: everything between START SCRIPT and END SCRIPT.
    // Declarations are kept apart from the executable statements because the
    // grammar requires every DECLARE to come immediately after START SCRIPT —
    // the parser enforces that ordering, and this shape records it.
    //
    // Named ScriptProgram (not Program) to avoid clashing with the WinForms
    // entry-point class `Program` in Program.cs.
    public sealed record ScriptProgram(
        IReadOnlyList<DeclarationStatement> Declarations,
        IReadOnlyList<Statement> Statements);
}
