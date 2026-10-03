namespace LEXOR
{
    public enum TokenType
    {
        IntLiteral,     // 5, 100, 200
        FloatLiteral,   // 3.14
        CharLiteral,    // 'n', 'c'
        StringLiteral,  // "last", "TRUE"

        Identifier,     // user-defined names; case-sensitive

        // RESERVED WORDS
        Script,         // SCRIPT
        Area,           // AREA
        Start,          // START
        End,            // END

        Declare,        // DECLARE

        // Data-type
        Int,            // INT
        Float,          // FLOAT
        Char,           // CHAR
        Bool,           // BOOL

        // Control flow
        If,             // IF
        Else,           // ELSE
        For,            // FOR
        Repeat,         // REPEAT
        When,           // WHEN   (as in REPEAT WHEN)

        // I/O
        Print,          // PRINT
        Scan,           // SCAN

        // Logical operators in word form (operate on BOOL expressions)
        And,            // AND
        Or,             // OR
        Not,            // NOT

        // Arithmetic
        Plus,           // +
        Minus,          // -
        Star,           // *
        Slash,          // /
        Percent,        // %

        // Grouping
        LeftParen,      // (
        RightParen,     // )

        // Assignment
        Assign,         // =   (chained assignment allowed: x=y=4)

        // Comparison / relational
        Equal,          // ==
        NotEqual,       // <>
        Less,           // <
        Greater,        // >
        LessEqual,      // <=
        GreaterEqual,   // >=

        // Punctuations
        Comma,          // ,   (DECLARE lists, SCAN lists, FOR header)
        Colon,          // :   (after PRINT / SCAN)
        Ampersand,      // &   (concatenator)
        Dollar,         // $   (newline / carriage return)
        Escape,          // [#] [[] []]  — escape code; lexeme holds the unwrapped char

        // Control
        Unknown,
        EndOfLine,      // statement terminator ("one statement per line"); blank
                        // and comment-only lines collapse, so never two in a row
        EndOfFile,
    }
}
