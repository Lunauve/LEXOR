// Opt this file into nullable reference types so `object? Literal` (and the
// non-null `string Lexeme`) are meaningful. Scoped to this file only, so it
// doesn't add warnings to the existing WinForms code.
#nullable enable

namespace LEXOR
{
    // A single unit of meaning produced by the lexer and consumed by the parser.
    //
    //   Type    — which category this is (see TokenType).
    //   Lexeme  — the exact source text that produced it ("==", "SCRIPT", "x").
    //   Literal — the interpreted runtime value, ONLY for literal tokens:
    //               IntLiteral    "5"      -> 5        (int)
    //               FloatLiteral  "3.14"   -> 3.14     (float)
    //               CharLiteral   "'n'"    -> 'n'      (char, quotes stripped)
    //               StringLiteral "\"hi\"" -> "hi"     (string, quotes stripped)
    //             For keywords, operators, and identifiers there is nothing to
    //             evaluate, so Literal is null.
    //   Line    — 1-based source line, used for error reporting.
    //
    // A record (not a class) because a token is immutable data: the lexer builds
    // it once and nothing ever mutates it. The positional form below makes the
    // properties init-only, so an accidental reassignment is a compile error.
    public record Token(TokenType Type, string Lexeme, object? Literal, int Line)
    {
        // Custom, compact format for dumping the token stream while debugging the
        // lexer. Overrides the record's auto-generated ToString so a
        // `foreach (var t in tokens) Console.WriteLine(t);` reads as aligned rows.
        // Null literals print as "-" instead of blank.
        public override string ToString() =>
            $"{Type,-14} '{Lexeme}' {Literal ?? "-"} (line {Line})";
    }
}
