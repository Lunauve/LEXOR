#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;

namespace LEXOR
{
    public sealed class Lexer
    {
        private readonly string _source;
        private readonly List<Token> _tokens = new List<Token>();

        private int _start = 0;   // index where the current lexeme began
        private int _current = 0; // index of the next char to look at
        private int _line = 1;    // 1-based line number, for error reporting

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
                { "PRINT", TokenType.Print },
                { "SCAN", TokenType.Scan },
                { "AND", TokenType.And },
                { "OR", TokenType.Or },
                { "NOT", TokenType.Not },
            };

        public Lexer(string source)
        {
            _source = source ?? string.Empty;
        }

        public List<Token> ScanTokens()
        {
            while (!IsAtEnd())
            {
                _start = _current;
                ScanToken();
            }

            AddEndOfLine();
            _tokens.Add(new Token(TokenType.EndOfFile, "", null, _line));
            return _tokens;
        }

        private void ScanToken()
        {
            char c = Advance();
            switch (c)
            {
                case ' ':
                case '\t':
                case '\r':
                    break;
                case '\n':
                    AddEndOfLine();
                    _line++;
                    break;

                case ':': AddToken(TokenType.Colon); break;
                case '&': AddToken(TokenType.Ampersand); break;
                case ',': AddToken(TokenType.Comma); break;
                case '$': AddToken(TokenType.Dollar); break;
                // two-char operators are checked first (maximal munch), so
                // "==" is one Equal token, not two Assigns
                case '=': AddToken(Match('=') ? TokenType.Equal : TokenType.Assign); break;
                case '>': AddToken(Match('=') ? TokenType.GreaterThanOrEqual : TokenType.GreaterThan); break;
                case '<':
                    if (Match('=')) AddToken(TokenType.LessThanOrEqual);
                    else if (Match('>')) AddToken(TokenType.NotEqual);
                    else AddToken(TokenType.LessThan);
                    break;
                case '+': AddToken(TokenType.Plus); break;
                case '-': AddToken(TokenType.Minus); break;
                case '*': AddToken(TokenType.Star); break;
                case '/': AddToken(TokenType.Slash); break;
                case '(': AddToken(TokenType.LeftParenthesis); break;
                case ')': AddToken(TokenType.RightParenthesis); break;
                case '[': ScanEscape(); break;

                // %% starts a comment that runs to the end of the line;
                // a single % is the modulo operator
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
                        AddToken(TokenType.Unknown);
                    }
                    break;
            }
        }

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

        private void ScanChar()
        {
            if (IsAtEnd() || Peek() == '\n' || IsSingleQuote(Peek()))
            {
                AddToken(TokenType.Unknown);
                return;
            }

            char value = Advance();

            if (IsSingleQuote(Peek()))
            {
                Advance();
                AddToken(TokenType.CharLiteral, value);
            }
            else
            {
                AddToken(TokenType.Unknown);
            }
        }

        private void ScanString()
        {
            while (!IsDoubleQuote(Peek()) && Peek() != '\n' && !IsAtEnd())
            {
                Advance();
            }

            if (IsAtEnd() || !IsDoubleQuote(Peek()))
            {
                AddToken(TokenType.Unknown);
                return;
            }

            Advance();

            string value = _source.Substring(_start + 1, _current - _start - 2);
            AddToken(TokenType.StringLiteral, value);
        }

        private void ScanNumber()
        {
            while (IsDigit(Peek())) Advance();

            bool isFloat = false;
            if (Peek() == '.' && IsDigit(PeekNext()))
            {
                isFloat = true;
                Advance();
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

        private void ScanIdentifier()
        {
            while (IsAlphaNumeric(Peek())) Advance();

            string text = _source.Substring(_start, _current - _start);
            AddToken(Keywords.TryGetValue(text, out TokenType type)
                ? type
                : TokenType.Identifier);
        }

        private bool IsAtEnd() => _current >= _source.Length;

        private char Advance() => _source[_current++];
        private bool Match(char expected)
        {
            if (IsAtEnd() || _source[_current] != expected) return false;
            _current++;
            return true;
        }

        private char Peek() => IsAtEnd() ? '\0' : _source[_current];
        private char PeekNext() =>
            (_current + 1 >= _source.Length) ? '\0' : _source[_current + 1];


        private void AddToken(TokenType type) => AddToken(type, null);

        private void AddToken(TokenType type, object? literal)
        {
            string lexeme = _source.Substring(_start, _current - _start);
            _tokens.Add(new Token(type, lexeme, literal, _line));
        }

        private void AddEndOfLine()
        {
            if (_tokens.Count == 0) return;
            if (_tokens[_tokens.Count - 1].Type == TokenType.EndOfLine) return;

            _tokens.Add(new Token(TokenType.EndOfLine, "", null, _line));
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private static bool IsAlpha(char c) =>
            (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';

        private static bool IsAlphaNumeric(char c) => IsAlpha(c) || IsDigit(c);

        private static bool IsSingleQuote(char c) =>
            c == '\'' || c == '‘' || c == '’';

        private static bool IsDoubleQuote(char c) =>
            c == '"' || c == '“' || c == '”';
    }
}
