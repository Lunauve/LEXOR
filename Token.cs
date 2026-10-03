#nullable enable

namespace LEXOR
{
    public record Token(TokenType Type, string Lexeme, object? Literal, int Line)
    {
        public override string ToString() =>
            $"{Type,-14} '{Lexeme}' {Literal ?? "-"} (line {Line})";
    }
}
