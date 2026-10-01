// Opt into nullable reference types for this file (like Token.cs and Lexer.cs),
// scoped so the older WinForms code doesn't get flooded with warnings.
#nullable enable

using System;
using System.Collections.Generic;

namespace LEXOR
{
    // Thrown when the token stream doesn't fit the grammar. Carries the offending
    // Token so the message can name the line it happened on. The parser stops at
    // the FIRST error (no resynchronizing to collect several) — simple, and good
    // enough for a teaching interpreter whose output is a single console pane.
    public sealed class ParseException : Exception
    {
        public Token Token { get; }

        public ParseException(Token token, string message)
            : base($"Line {token.Line}: {message}")
        {
            Token = token;
        }
    }

    // The PARSER: the SECOND stage of the pipeline (lexer -> parser -> evaluator).
    //
    // Turns the lexer's flat List<Token> into a ScriptProgram AST by recursive
    // descent: one method per grammar rule, each calling the rules beneath it.
    //
    // The grammar methods never index the token list directly. They go through the
    // small set of cursor helpers below, which keeps every rule reading like the
    // grammar it implements:
    //   Check  — look at the next token without consuming it
    //   Match  — consume the next token only if it's one we want (optional parts)
    //   Consume — the next token MUST be this type, or it's a syntax error
    //
    // The cursor only ever moves forward; the parser never backtracks.
    public sealed class Parser
    {
        private readonly List<Token> _tokens;
        private int _current = 0; // index of the next token not yet consumed

        public Parser(List<Token> tokens)
        {
            _tokens = tokens;
        }

        // ======================== Cursor primitives ========================

        // The next token, not yet consumed. Safe at the end: the lexer always
        // finishes the list with EndOfFile, and Advance never moves past it.
        private Token Peek() => _tokens[_current];

        // The token most recently consumed. Used right after a successful Match to
        // recover WHICH operator matched (e.g. + vs -) for the AST node.
        private Token Previous() => _tokens[_current - 1];

        private bool IsAtEnd() => Peek().Type == TokenType.EndOfFile;

        // Consumes and returns the next token. Stops on EndOfFile rather than
        // walking off the end of the list, so Peek() always stays valid.
        private Token Advance()
        {
            if (!IsAtEnd()) _current++;
            return Previous();
        }

        // ======================== Decision helpers ========================

        // "Is the next token this type?" — looks without consuming. Always false at
        // EndOfFile. Careful: that means `while (!Check(End))` would be TRUE forever
        // at EndOfFile, so such loops must be written
        // `while (!Check(End) && !IsAtEnd())` (then Consume reports the missing END).
        private bool Check(TokenType type)
        {
            if (IsAtEnd()) return false;
            return Peek().Type == type;
        }

        // "If the next token is any of these, consume it and say yes." For
        // OPTIONAL grammar pieces and choices: the `=5` in `z=5`, the `, y` in a
        // DECLARE list, or which of `+`/`-` comes next. On a miss nothing is
        // consumed, so the caller is free to try something else.
        private bool Match(params TokenType[] types)
        {
            foreach (TokenType type in types)
            {
                if (Check(type))
                {
                    Advance();
                    return true;
                }
            }
            return false;
        }

        // "The next token MUST be this type." For REQUIRED grammar pieces, e.g. the
        // `:` after PRINT. Returns the consumed token (handy for identifiers) or
        // throws a ParseException pointing at whatever was there instead.
        private Token Consume(TokenType type, string message)
        {
            if (Check(type)) return Advance();
            throw Error(Peek(), message);
        }

        // ======================== LEXOR-specific helpers ========================

        // LEXOR is "one statement per line": every statement ends with the
        // EndOfLine token the lexer emits. Requiring it here is what rejects two
        // statements jammed on one line. Blank and comment-only lines already
        // collapse in the lexer, so there is never a run of EndOfLines to skip.
        private void ConsumeEndOfLine(string afterWhat)
        {
            Consume(TokenType.EndOfLine, $"Expected end of line after {afterWhat}.");
        }

        // The lexer emits two-word keyword phrases (SCRIPT AREA, START SCRIPT,
        // END SCRIPT, and later START IF, END FOR, ...) as TWO tokens; the parser
        // stitches them back together here. Both halves report the whole phrase
        // so the error reads "Expected START SCRIPT", not just "Expected SCRIPT".
        private void ConsumeKeywordPair(TokenType first, TokenType second, string phrase)
        {
            Consume(first, $"Expected '{phrase}'.");
            Consume(second, $"Expected '{phrase}'.");
        }

        // Builds (but doesn't throw) the exception, so call sites read
        // `throw Error(...)` and the compiler knows control flow ends there.
        private static ParseException Error(Token token, string message)
        {
            return new ParseException(token, message);
        }
    }
}
