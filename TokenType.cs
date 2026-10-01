namespace LEXOR
{
    public enum TokenType
    {
        // ---- Literals ----
        IntLiteral,     // 5, 100, 200
        FloatLiteral,   // 3.14
        CharLiteral,    // 'n', 'c'
        StringLiteral,  // "last", "TRUE"

        // ---- Identifier ----
        Identifier,     // user-defined names; case-sensitive

        // ================= Keywords (reserved words, ALL CAPS) =================
        // Each keyword is its own type so the parser can switch on it directly.
        // The lexer looks a word up in a keyword dictionary; a miss => Identifier.

        // Program structure — note LEXOR's two-word phrases (SCRIPT AREA,
        // START SCRIPT, END IF, ...) are emitted as two separate tokens here;
        // the PARSER combines them, not the lexer.
        Script,         // SCRIPT
        Area,           // AREA
        Start,          // START
        End,            // END

        Declare,        // DECLARE

        // Data-type keywords (used in DECLARE) — distinct from the *Literal types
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

        // ============================ Operators ============================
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

        // ===================== Punctuation / symbols =====================
        Comma,          // ,   (DECLARE lists, SCAN lists, FOR header)
        Colon,          // :   (after PRINT / SCAN)
        Ampersand,      // &   (concatenator)
        Dollar,         // $   (newline / carriage return)
        Escape,          // [#] [[] []]  — escape code; lexeme holds the unwrapped char

        // ---- Special / control ----
        Unknown,
        EndOfLine,      // statement terminator ("one statement per line"); blank
                        // and comment-only lines collapse, so never two in a row
        EndOfFile,
    }
}
