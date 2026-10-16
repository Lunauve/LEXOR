namespace LEXOR
{
    public enum TokenType
    {
        IntLiteral,     //5, 100, 200
        FloatLiteral,   //3.14
        CharLiteral,    //'n', 'c'
        StringLiteral,  //"last", "TRUE"

        Identifier,     //user-defined names

        // RESERVED WORDS
        Script,         //SCRIPT
        Area,           //AREA
        Start,          //START
        End,            //END

        Declare,

        // Data-type
        Int,
        Float,
        Char,
        Bool,

        // I/O
        Print,
        Scan,           // SCAN: x, y   (reads comma-separated input)

        // Assignment
        Assign,         // =   (chained assignment allowed: x=y=4)

        // Arithmetic
        Plus,           // +
        Minus,          // -
        Star,           // *
        Slash,          // /
        Percent,        // %   (modulo; a double %% is a comment instead)

        // Comparison (the spec lists these under arithmetic operators)
        GreaterThan,            // >
        LessThan,               // <
        GreaterThanOrEqual,     // >=
        LessThanOrEqual,        // <=
        Equal,                  // ==  (a single = is Assign)
        NotEqual,               // <>

        // Logical (word-form reserved words, operands must be BOOL)
        And,            // AND
        Or,             // OR
        Not,            // NOT

        // Punctuations
        LeftParenthesis,    // (   (grouping)
        RightParenthesis,   // )
        Comma,          // ,   (DECLARE lists)
        Colon,          // :   (after PRINT)
        Ampersand,      // &   (concatenator)
        Dollar,         // $   (newline / carriage return)
        Escape,          //[#] [[] []]  — escape code, lexeme holds the unwrapped char

        // Control
        Unknown,
        EndOfLine,      //end of line
        EndOfFile,      //end of file
    }
}
