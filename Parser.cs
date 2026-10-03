#nullable enable

using System;
using System.Collections.Generic;

namespace LEXOR
{
    public sealed class ParseException : Exception
    {
        public Token Token { get; }

        public ParseException(Token token, string message)
            : base($"Line {token.Line}: {message}")
        {
            Token = token;
        }
    }

    public sealed class Parser
    {
        private readonly List<Token> _tokens;
        private int _current = 0; // index of the next token not yet consumed

        public Parser(List<Token> tokens)
        {
            _tokens = tokens;
        }

        // Entry point. The whole program, top to bottom:
        //   SCRIPT AREA
        //   START SCRIPT
        //     DECLARE ...
        //     <statement>
        //   END SCRIPT
        public ScriptProgram Parse()
        {
            ConsumeKeywordPair(TokenType.Script, TokenType.Area, "SCRIPT AREA");
            ConsumeEndOfLine("'SCRIPT AREA'");
            ConsumeKeywordPair(TokenType.Start, TokenType.Script, "START SCRIPT");
            ConsumeEndOfLine("'START SCRIPT'");

            var declarations = new List<DeclarationStatement>();
            while (Check(TokenType.Declare))
            {
                declarations.Add(ParseDeclaration());
            }

            var statements = new List<Statement>();
            while (!Check(TokenType.End) && !IsAtEnd())
            {
                statements.Add(ParseStatement());
            }

            ConsumeKeywordPair(TokenType.End, TokenType.Script, "END SCRIPT");
            ConsumeEndOfLine("'END SCRIPT'");

            // handle if anything comes after END SCRIPT
            if (!IsAtEnd())
            {
                throw Error(Peek(), "Unexpected code after 'END SCRIPT'.");
            }

            return new ScriptProgram(declarations, statements);
        }

        // DECLARE <type> <name>[=<expression>], <name>[=<expression>], ...
        private DeclarationStatement ParseDeclaration()
        {
            Consume(TokenType.Declare, "Expected 'DECLARE'.");

            if (!Match(TokenType.Int, TokenType.Float, TokenType.Char, TokenType.Bool))
            {
                throw Error(Peek(), "Expected a data type (INT, FLOAT, CHAR, or BOOL) after 'DECLARE'.");
            }
            Token dataType = Previous();

            var variables = new List<VariableDeclaration>();
            do
            {
                Token name = Consume(TokenType.Identifier, "Expected a variable name.");
                Expression? initializer = Match(TokenType.Assign) ? ParseExpression() : null;
                variables.Add(new VariableDeclaration(name, initializer));
            }
            while (Match(TokenType.Comma));

            ConsumeEndOfLine("declaration");
            return new DeclarationStatement(dataType, variables);
        }

        private Statement ParseStatement()
        {
            if (Check(TokenType.Declare))
            {
                throw Error(Peek(), "DECLARE must come immediately after 'START SCRIPT', before any other statement.");
            }

            if (Match(TokenType.Print))
            {
                return ParsePrintStatement();
            }

            return ParseExpressionStatement();
        }

        private Statement ParsePrintStatement()
        {
            Consume(TokenType.Colon, "Expected ':' after 'PRINT'.");
            Expression value = ParseExpression();
            ConsumeEndOfLine("PRINT statement");
            return new PrintStatement(value);
        }

        private Statement ParseExpressionStatement()
        {
            Token start = Peek();
            Expression expression = ParseExpression();

            if (expression is not AssignmentExpression)
            {
                throw Error(start, $"Expected a statement, but found '{start.Lexeme}'.");
            }

            ConsumeEndOfLine("assignment");
            return new ExpressionStatement(expression);
        }

        // ======================== Expressions ========================
        //
        // One method per precedence level, loosest first. Each level parses its
        // operands by calling the NEXT (tighter) level, so tighter operators end
        // up deeper in the tree and get evaluated first:
        //
        //   ParseAssignment      =               (right-associative)
        //   ParseConcatenation   &
        //   ParsePrimary         literals, variables, ( ), $, [escape]
        //
        // Concatenation loops (`while (Match(...))`) so that a & b & c groups
        // left to right: (a & b) & c.

        private Expression ParseExpression() => ParseAssignment();

        // Assignment is an expression so chained assignment nests naturally.
        // There is no lookahead: parse the left side as an ordinary expression,
        // and only when an `=` follows check that the left side was a plain
        // variable. Recursing (instead of looping) makes it right-associative:
        //   x = y = 4   ->   x = (y = 4)
        private Expression ParseAssignment()
        {
            Expression target = ParseConcatenation();

            if (Match(TokenType.Assign))
            {
                Token equals = Previous();
                Expression value = ParseAssignment();

                if (target is VariableExpression variable)
                {
                    return new AssignmentExpression(variable.Name, value);
                }
                throw Error(equals, "Can only assign to a variable.");
            }

            return target;
        }

        private Expression ParseConcatenation()
        {
            Expression expression = ParsePrimary();

            while (Match(TokenType.Ampersand))
            {
                Token operatorToken = Previous();
                Expression right = ParsePrimary();
                expression = new ConcatenationExpression(expression, operatorToken, right);
            }

            return expression;
        }

        // The atoms of an expression.
        private Expression ParsePrimary()
        {
            if (Match(TokenType.IntLiteral, TokenType.FloatLiteral,
                      TokenType.CharLiteral, TokenType.StringLiteral))
            {
                // The lexer leaves Literal null on an INT literal that doesn't
                // fit in 4 bytes (it can't report errors itself).
                if (Previous().Literal == null)
                {
                    throw Error(Previous(), $"INT literal {Previous().Lexeme} is out of range.");
                }
                return new LiteralExpression(Previous().Literal);
            }

            if (Match(TokenType.Identifier))
            {
                return new VariableExpression(Previous());
            }

            // `$` and escape codes are fixed text at runtime, so they are lowered
            // straight to string literals here. The lexer already unwrapped the
            // escape's brackets, so its lexeme IS the character ([#] -> "#").
            if (Match(TokenType.Dollar))
            {
                return new LiteralExpression("\n");
            }

            if (Match(TokenType.Escape))
            {
                return new LiteralExpression(Previous().Lexeme);
            }

            if (Match(TokenType.LeftParen))
            {
                Expression inner = ParseExpression();
                Consume(TokenType.RightParen, "Expected ')' after expression.");
                return new GroupingExpression(inner);
            }

            throw Error(Peek(), DescribeUnexpected(Peek()));
        }

        // Message for a token that can't start an expression. EndOfLine has no
        // printable lexeme, so it gets its own wording.
        private static string DescribeUnexpected(Token token)
        {
            if (token.Type == TokenType.EndOfLine || token.Type == TokenType.EndOfFile)
            {
                return "Expected an expression, but the line ended.";
            }
            return $"Expected an expression, but found '{token.Lexeme}'.";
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

        // consume SCRIPT AREA, START SCRIPT, END SCRIPT
        private void ConsumeKeywordPair(TokenType first, TokenType second, string phrase)
        {
            Consume(first, $"Expected '{phrase}'.");
            Consume(second, $"Expected '{phrase}'.");
        }

        // throw error
        private static ParseException Error(Token token, string message)
        {
            return new ParseException(token, message);
        }
    }
}
