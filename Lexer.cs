// Opt into nullable reference types for this file (like Token.cs). The lexer
// hands `object? literal` values to the Token record, so this keeps the intent
// explicit without touching the older WinForms code's warnings.
#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;

namespace LEXOR
{
    // The LEXER (a.k.a. scanner / tokenizer).
    //
    // Turns raw LEXOR source text into a flat List<Token>. It is the FIRST stage
    // of the pipeline (lexer -> parser -> evaluator); it knows about characters,
    // not grammar. So it does NOT try to understand statements or the two-word
    // keyword phrases (SCRIPT AREA, START SCRIPT, END IF, REPEAT WHEN, ...): each
    // reserved word becomes its own token and the PARSER stitches the pairs back
    // together later. See CLAUDE.md "Design notes already baked in".
    //
    // The implementation is a classic hand-written single-pass scanner: a moving
    // window [_start, _current) over the source. For each token we snap _start to
    // _current, consume characters until the lexeme is complete, then emit a Token
    // whose lexeme is the source slice in that window.
    public sealed class Lexer
    {
        private readonly string _source;
        private readonly List<Token> _tokens = new List<Token>();

        private int _start = 0;   // index where the current lexeme began
        private int _current = 0; // index of the next char to look at
        private int _line = 1;    // 1-based line number, for error reporting

        // Reserved words -> their token type. Reserved words are ALL CAPS and
        // identifiers are case-sensitive, so an ORDINAL (case-sensitive) lookup is
        // exactly right: `INT` is the keyword, `int`/`Int` are plain identifiers.
        // TRUE/FALSE are deliberately NOT here — LEXOR writes booleans as the
        // string literals "TRUE"/"FALSE", so they arrive as StringLiterals.
        private static readonly Dictionary<string, TokenType> Keywords =
            new Dictionary<string, TokenType>(StringComparer.Ordinal)
            {
                { "SCRIPT", TokenType.Script },
                { "AREA", TokenType.Area },
                { "START", TokenType.Start },
                { "END", TokenType.End },
                { "DECLARE", TokenType.Declare },
                { "INT", TokenType.Int },
                { "FLOAT", TokenType.Float },
                { "CHAR", TokenType.Char },
                { "BOOL", TokenType.Bool },
                { "IF", TokenType.If },
                { "ELSE", TokenType.Else },
                { "FOR", TokenType.For },
                { "REPEAT", TokenType.Repeat },
                { "WHEN", TokenType.When },
                { "PRINT", TokenType.Print },
                { "SCAN", TokenType.Scan },
                { "AND", TokenType.And },
                { "OR", TokenType.Or },
                { "NOT", TokenType.Not },
            };

        public Lexer(string source)
        {
            // Guard against a null editor buffer; an empty program is still valid
            // and simply yields a single EndOfFile token.
            _source = source ?? string.Empty;
        }

        // Scan the whole source and return the token list. The stream always ends
        // with an explicit EndOfFile token so the parser has a sentinel to stop on
        // without bounds-checking.
        public List<Token> ScanTokens()
        {
            while (!IsAtEnd())
            {
                _start = _current;
                ScanToken();
            }

            // Terminate the last line even when the source has no trailing
            // newline, so every statement ends in EndOfLine and the parser never
            // needs an "EndOfLine OR EndOfFile" special case.
            AddEndOfLine();
            _tokens.Add(new Token(TokenType.EndOfFile, "", null, _line));
            return _tokens;
        }

        // Consume ONE token starting at _current.
        private void ScanToken()
        {
            char c = Advance();
            switch (c)
            {
                // ---- Whitespace: skip. Only '\n' advances the line counter. ----
                case ' ':
                case '\t':
                case '\r':
                    break;
                case '\n':
                    AddEndOfLine(); // tagged with the line it ends, then advance
                    _line++;
                    break;

                // ---- Single-character operators & punctuation ----
                case '+': AddToken(TokenType.Plus); break;
                case '-': AddToken(TokenType.Minus); break;
                case '*': AddToken(TokenType.Star); break;
                case '/': AddToken(TokenType.Slash); break;
                case '(': AddToken(TokenType.LeftParen); break;
                case ')': AddToken(TokenType.RightParen); break;
                case ',': AddToken(TokenType.Comma); break;
                case ':': AddToken(TokenType.Colon); break;
                case '&': AddToken(TokenType.Ampersand); break;
                case '$': AddToken(TokenType.Dollar); break;

                // ---- '%' is modulo, but '%%' starts a comment to end of line ----
                case '%':
                    if (Match('%'))
                    {
                        while (Peek() != '\n' && !IsAtEnd()) Advance();
                    }
                    else
                    {
                        AddToken(TokenType.Percent);
                    }
                    break;

                // ---- '=' (assign) vs '==' (equality) ----
                case '=':
                    AddToken(Match('=') ? TokenType.Equal : TokenType.Assign);
                    break;

                // ---- '<' / '<=' / '<>' (LEXOR spells not-equal as <>) ----
                case '<':
                    if (Match('=')) AddToken(TokenType.LessEqual);
                    else if (Match('>')) AddToken(TokenType.NotEqual);
                    else AddToken(TokenType.Less);
                    break;

                // ---- '>' / '>=' ----
                case '>':
                    AddToken(Match('=') ? TokenType.GreaterEqual : TokenType.Greater);
                    break;

                // ---- Escape code: [#] [[] []] ----
                case '[':
                    ScanEscape();
                    break;

                // ---- Numbers, identifiers/keywords, literals, or garbage ----
                // Quotes are tested here (not as `case` labels) because each
                // delimiter has several spellings: the ASCII ' and " PLUS the
                // typographic ‘ ’ “ ” that sneak in when code is copied from the
                // spec PDF or a word processor. See IsSingleQuote/IsDoubleQuote.
                default:
                    if (IsSingleQuote(c))
                    {
                        ScanChar();
                    }
                    else if (IsDoubleQuote(c))
                    {
                        ScanString();
                    }
                    else if (IsDigit(c))
                    {
                        ScanNumber();
                    }
                    else if (IsAlpha(c))
                    {
                        ScanIdentifier();
                    }
                    else
                    {
                        // An unrecognized character. Emit Unknown (rather than
                        // throwing) so the parser can report it and scanning can
                        // continue past the bad character.
                        AddToken(TokenType.Unknown);
                    }
                    break;
            }
        }

        // Escape code: the opening '[' has already been consumed. LEXOR escapes
        // wrap exactly one character in brackets — [#] -> #, [[] -> [, []] -> ].
        // The emitted token's LEXEME is the unwrapped character (per TokenType.cs);
        // Literal stays null because Escape is not one of the four literal types.
        private void ScanEscape()
        {
            if (IsAtEnd())
            {
                AddToken(TokenType.Unknown); // a lone '[' at end of input
                return;
            }

            char inner = Advance(); // the escaped character itself

            if (Peek() == ']')
            {
                Advance(); // consume the closing ']'
                _tokens.Add(new Token(TokenType.Escape, inner.ToString(), null, _line));
            }
            else
            {
                // Malformed: more than one char, or no closing bracket.
                AddToken(TokenType.Unknown);
            }
        }

        // Char literal: opening quote (' or ‘ ’) already consumed. Exactly one
        // symbol, then a closing quote. Lexeme keeps the quotes ('n'); Literal is
        // the bare char.
        private void ScanChar()
        {
            // Reject unterminated ('<EOF>, '<newline>) and empty ('') literals.
            if (IsAtEnd() || Peek() == '\n' || IsSingleQuote(Peek()))
            {
                AddToken(TokenType.Unknown);
                return;
            }

            char value = Advance();

            if (IsSingleQuote(Peek()))
            {
                Advance(); // consume the closing quote (any single-quote form)
                AddToken(TokenType.CharLiteral, value);
            }
            else
            {
                // Missing closing quote, or more than one character inside.
                AddToken(TokenType.Unknown);
            }
        }

        // String literal: opening quote (" or “ ”) already consumed. Reads until
        // the closing quote. Strings do not span lines. Lexeme keeps the quotes ("hi"); Literal
        // is the content between them.
        private void ScanString()
        {
            while (!IsDoubleQuote(Peek()) && Peek() != '\n' && !IsAtEnd())
            {
                Advance();
            }

            if (IsAtEnd() || !IsDoubleQuote(Peek()))
            {
                AddToken(TokenType.Unknown); // unterminated string
                return;
            }

            Advance(); // consume the closing '"'

            // Slice out just the inside: skip the opening quote (_start + 1) and
            // drop both quotes from the length (-2).
            string value = _source.Substring(_start + 1, _current - _start - 2);
            AddToken(TokenType.StringLiteral, value);
        }

        // Number literal. Digits, then an OPTIONAL fractional part. A '.' only
        // counts as a decimal point when a digit follows it, so "5." or "x.y"
        // never get swallowed here. FLOAT is 4 bytes in LEXOR, hence C# `float`.
        private void ScanNumber()
        {
            while (IsDigit(Peek())) Advance();

            bool isFloat = false;
            if (Peek() == '.' && IsDigit(PeekNext()))
            {
                isFloat = true;
                Advance(); // consume '.'
                while (IsDigit(Peek())) Advance();
            }

            string text = _source.Substring(_start, _current - _start);
            if (isFloat)
            {
                float f = float.Parse(text, CultureInfo.InvariantCulture);
                AddToken(TokenType.FloatLiteral, f);
            }
            else
            {
                // INT is 4 bytes. A literal too big for int (e.g. 9999999999)
                // would make int.Parse throw and crash the GUI, so it is still
                // emitted as an IntLiteral but with a null Literal; the parser
                // turns that into a proper "out of range" error with a line.
                if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int i))
                {
                    AddToken(TokenType.IntLiteral, i);
                }
                else
                {
                    AddToken(TokenType.IntLiteral, null);
                }
            }
        }

        // Identifier or reserved word. Consume a maximal run of identifier
        // characters, then decide keyword-vs-identifier with the ordinal lookup.
        private void ScanIdentifier()
        {
            while (IsAlphaNumeric(Peek())) Advance();

            string text = _source.Substring(_start, _current - _start);
            AddToken(Keywords.TryGetValue(text, out TokenType type)
                ? type
                : TokenType.Identifier);
        }

        // ---------------------------- Primitives ----------------------------

        private bool IsAtEnd() => _current >= _source.Length;

        // Consume and return the current character.
        private char Advance() => _source[_current++];

        // Consume the current character only if it matches `expected` — the
        // one-character lookahead that turns '<' into '<=' / '<>', etc.
        private bool Match(char expected)
        {
            if (IsAtEnd() || _source[_current] != expected) return false;
            _current++;
            return true;
        }

        // Look at the current / next character WITHOUT consuming. '\0' past EOF
        // is a harmless sentinel: it matches none of our real characters.
        private char Peek() => IsAtEnd() ? '\0' : _source[_current];
        private char PeekNext() =>
            (_current + 1 >= _source.Length) ? '\0' : _source[_current + 1];

        // ---------------------------- Emitters ----------------------------

        private void AddToken(TokenType type) => AddToken(type, null);

        // Emit a token whose lexeme is the current source window [_start, _current).
        // (Escape overrides this by building its own token with an unwrapped lexeme.)
        private void AddToken(TokenType type, object? literal)
        {
            string lexeme = _source.Substring(_start, _current - _start);
            _tokens.Add(new Token(type, lexeme, literal, _line));
        }

        // Emit an EndOfLine — "one statement per line" makes the line break a
        // real statement terminator, so the parser needs to see it. Like
        // EndOfFile it has an empty lexeme (no visible source text) and no
        // literal. Skipped when the stream is empty or already ends in EndOfLine:
        // leading blank lines, runs of blank lines, and comment-only lines (the
        // comment is consumed up to its '\n') all collapse, so the parser never
        // has to skip more than one EndOfLine at a time.
        private void AddEndOfLine()
        {
            if (_tokens.Count == 0) return;
            if (_tokens[_tokens.Count - 1].Type == TokenType.EndOfLine) return;

            _tokens.Add(new Token(TokenType.EndOfLine, "", null, _line));
        }

        // ---------------------------- Char classes ----------------------------

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        // A letter or underscore: the legal FIRST character of an identifier.
        private static bool IsAlpha(char c) =>
            (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';

        // Legal NON-first identifier character: letter, underscore, or digit.
        private static bool IsAlphaNumeric(char c) => IsAlpha(c) || IsDigit(c);

        // Char-literal delimiter: ASCII ' or the curly ‘ (U+2018) / ’ (U+2019).
        // Any form may open or close, so ‘n’, 'n' and even 'n’ all lex the same.
        private static bool IsSingleQuote(char c) =>
            c == '\'' || c == '‘' || c == '’';

        // String-literal delimiter: ASCII " or the curly “ (U+201C) / ” (U+201D).
        private static bool IsDoubleQuote(char c) =>
            c == '"' || c == '“' || c == '”';
    }
}
