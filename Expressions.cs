// Nullable scoped to this file only (see CLAUDE.md conventions), so
// `object? Value` on literals is meaningful without flooding WinForms code.
#nullable enable

namespace LEXOR
{
    // ABSTRACT SYNTAX TREE — EXPRESSIONS.
    //
    // An expression is anything that produces a value when evaluated. The parser
    // builds these from the token stream; the evaluator walks them. Every node is
    // an immutable record (CLAUDE.md: "Prefer immutable records for compiler
    // data") — the tree is built once and never modified.
    //
    // Names are spelled out in full (BinaryExpression, not BinaryExpr) so each
    // node type describes itself without needing a glossary.
    //
    // Operator nodes keep the operator's whole Token rather than just its
    // TokenType: the Token carries the Line, so the evaluator can report runtime
    // errors ("cannot divide by zero on line 7") against the right source line.
    public abstract record Expression;

    // A constant value written directly in the source.
    //   5        -> Value = 5        (int)
    //   3.14     -> Value = 3.14f    (float)
    //   'n'      -> Value = 'n'      (char)
    //   "TRUE"   -> Value = "TRUE"   (string; BOOL values are written this way)
    // The parser also lowers the two PRINT-only symbols into literals, since at
    // runtime they are just fixed text:
    //   $        -> Value = "\n"     (newline / carriage return)
    //   [#]      -> Value = "#"      (escape code, brackets already unwrapped)
    public sealed record LiteralExpression(object? Value) : Expression;

    // A read of a declared variable, e.g. the `abc` in `xyz = abc * 5`.
    // Name is the Identifier token (its Lexeme is the case-sensitive name).
    public sealed record VariableExpression(Token Name) : Expression;

    // Assignment, modelled as an EXPRESSION (not a statement) so chained
    // assignment falls out naturally: `x=y=4` parses right-associatively as
    //   AssignmentExpression(x, AssignmentExpression(y, LiteralExpression(4)))
    // The inner assignment evaluates to the value it stored, which the outer
    // one then stores too.
    public sealed record AssignmentExpression(Token Name, Expression Value) : Expression;

    // A prefix operator applied to one operand:
    //   -  negative   (`* -1`)
    //   +  positive
    //   NOT logical negation (operand must be BOOL)
    public sealed record UnaryExpression(Token Operator, Expression Operand) : Expression;

    // An infix operator with two operands, covering:
    //   arithmetic  * / % + -
    //   comparison  > < >= <= == <>
    // Precedence is NOT stored here — it is already encoded in the tree's shape
    // by the parser (tighter-binding operators end up deeper in the tree).
    public sealed record BinaryExpression(Expression Left, Token Operator, Expression Right) : Expression;

    // AND / OR on BOOL operands. Kept separate from BinaryExpression because
    // logical operators have their own typing rule (both sides BOOL) and their
    // own evaluation rule (the right side may be skipped once the result is
    // known), so the evaluator handles them in a dedicated branch.
    public sealed record LogicalExpression(Expression Left, Token Operator, Expression Right) : Expression;

    // The `&` concatenator: converts both sides to text and joins them, e.g.
    //   x & t & z   ->   "4" + "TRUE" + "5"
    // Separate from BinaryExpression because it accepts operands of ANY type
    // (INT, FLOAT, CHAR, BOOL, literals) and always produces text, unlike the
    // arithmetic/comparison operators which are strictly typed.
    public sealed record ConcatenationExpression(Expression Left, Token Operator, Expression Right) : Expression;

    // A parenthesised sub-expression, e.g. `(abc * 5)`. The parentheses already
    // did their job by shaping the tree; the node is kept so the AST mirrors the
    // source faithfully (useful when printing the tree while debugging).
    public sealed record GroupingExpression(Expression Inner) : Expression;
}
