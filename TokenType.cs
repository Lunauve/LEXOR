namespace LEXOR
{
    public enum TokenType
    {
        IntLiteral,
        FloatLiteral,
        CharLiteral,
        StringLiteral,

        Identifier,

        // RESERVED WORDS
        Script,
        Area,
        Start,
        End,

        Declare,

        // Data-type
        Int,
        Float,
        Char,
        Bool,

        // I/O
        Print,
        Scan,

        If,
        Else,
        For,
        Repeat,
        When,

        // Assignment
        Assign,

        // Arithmetic
        Plus,
        Minus,
        Star,
        Slash,
        Percent,

        // Comparison
        GreaterThan,
        LessThan,
        GreaterThanOrEqual,
        LessThanOrEqual,
        Equal,
        NotEqual,

        // Logical
        And,
        Or,
        Not,

        // Punctuations
        LeftParenthesis,
        RightParenthesis,
        Comma,
        Colon,
        Ampersand,
        Dollar,
        Escape,

        // Control
        Unknown,
        EndOfLine,
        EndOfFile,
    }
}
