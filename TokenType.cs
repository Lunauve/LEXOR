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

        // I/O
        Print,          // PRINT

        // Assignment
        Assign,         // =   (chained assignment allowed: x=y=4)

        // Punctuations
        Comma,          // ,   (DECLARE lists)
        Colon,          // :   (after PRINT)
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
