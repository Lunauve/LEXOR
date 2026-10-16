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

            if (Match(TokenType.Scan))
            {
                return ParseScanStatement();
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

        // SCAN: <name>[, <name>]*   Only plain variable names, no expressions.
        // Whether each name is declared is checked when it runs, same as assignment.
        private Statement ParseScanStatement()
        {
            Token keyword = Previous();
            Consume(TokenType.Colon, "Expected ':' after 'SCAN'.");

            var variables = new List<Token>();
            do
            {
                variables.Add(Consume(TokenType.Identifier, "Expected a variable name in SCAN."));
            }
            while (Match(TokenType.Comma));

            ConsumeEndOfLine("SCAN statement");
            return new ScanStatement(keyword, variables);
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

        private Expression ParseExpression() => ParseAssignment();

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
            Expression expression = ParseOr();

            while (Match(TokenType.Ampersand))
            {
                Token operatorToken = Previous();
                Expression right = ParseOr();
                expression = new ConcatenationExpression(expression, operatorToken, right);
            }

            return expression;
        }

        // OR : the loosest logical operator, so a AND b OR c AND d parses as
        // (a AND b) OR (c AND d). Left-associative: a OR b OR c = (a OR b) OR c.
        private Expression ParseOr()
        {
            Expression expression = ParseAnd();

            while (Match(TokenType.Or))
            {
                Token operatorToken = Previous();
                Expression right = ParseAnd();
                expression = new LogicalExpression(expression, operatorToken, right);
            }

            return expression;
        }

        // AND : binds tighter than OR, looser than NOT. Left-associative.
        private Expression ParseAnd()
        {
            Expression expression = ParseNot();

            while (Match(TokenType.And))
            {
                Token operatorToken = Previous();
                Expression right = ParseNot();
                expression = new LogicalExpression(expression, operatorToken, right);
            }

            return expression;
        }

        // NOT : a prefix operator, so it is an "if" instead of a "while" loop,
        // and it calls itself so NOT NOT a works. It sits above comparison, so
        // NOT a < b means NOT (a < b): the comparison is built first, then negated.
        private Expression ParseNot()
        {
            if (Match(TokenType.Not))
            {
                Token notOperator = Previous();
                Expression operand = ParseNot();
                return new UnaryExpression(notOperator, operand);
            }

            return ParseComparison();
        }

        // > < >= <= == <> : all six share one level, looser than + and -, so
        // a + 1 < b * 2 compares the two sums. Left-associative like the others,
        // so a < b < c parses as (a < b) < c (the interpreter rejects BOOL < INT).
        private Expression ParseComparison()
        {
            Expression expression = ParseAdditive();

            while (Match(TokenType.GreaterThan, TokenType.LessThan,
                         TokenType.GreaterThanOrEqual, TokenType.LessThanOrEqual,
                         TokenType.Equal, TokenType.NotEqual))
            {
                Token operatorToken = Previous();
                Expression right = ParseAdditive();
                expression = new BinaryExpression(expression, operatorToken, right);
            }

            return expression;
        }

        // + and - : lower precedence than * / %, left-associative (a - b - c = (a - b) - c).
        private Expression ParseAdditive()
        {
            Expression expression = ParseMultiplicative();

            while (Match(TokenType.Plus, TokenType.Minus))
            {
                Token operatorToken = Previous();
                Expression right = ParseMultiplicative();
                expression = new BinaryExpression(expression, operatorToken, right);
            }

            return expression;
        }

        // * / % : bind tighter than + and -, left-associative.
        private Expression ParseMultiplicative()
        {
            Expression expression = ParseUnary();

            while (Match(TokenType.Star, TokenType.Slash, TokenType.Percent))
            {
                Token operatorToken = Previous();
                Expression right = ParseUnary();
                expression = new BinaryExpression(expression, operatorToken, right);
            }

            return expression;
        }

        private Expression ParseUnary()
        {
            if (Match(TokenType.Plus, TokenType.Minus))
            {
                Token unaryOperator = Previous();
                Expression operand = ParseUnary();
                return new UnaryExpression(unaryOperator, operand);
            }

            return ParsePrimary();
        }

        // The atoms of an expression.
        private Expression ParsePrimary()
        {
            if (Match(TokenType.IntLiteral, TokenType.FloatLiteral,
                      TokenType.CharLiteral, TokenType.StringLiteral))
            {
                // any int assignment that is bigger than 4bytes has a null Flag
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

            // ( ) restarts at the loosest level, so anything can go inside
            if (Match(TokenType.LeftParenthesis))
            {
                Expression inner = ParseExpression();
                Consume(TokenType.RightParenthesis, "Expected ')' after expression.");
                return new GroupingExpression(inner);
            }

            // dollar signifies new line
            if (Match(TokenType.Dollar))
            {
                return new LiteralExpression("\n");
            }

            // [] will escape the reserved characters (eg, [, ], (, ), etc)
            if (Match(TokenType.Escape))
            {
                return new LiteralExpression(Previous().Lexeme);
            }

            throw Error(Peek(), DescribeUnexpected(Peek()));
        }

        private static string DescribeUnexpected(Token token)
        {
            if (token.Type == TokenType.EndOfLine || token.Type == TokenType.EndOfFile)
            {
                return "Expected an expression, but the line ended.";
            }
            return $"Expected an expression, but found '{token.Lexeme}'.";
        }

        // cursor for parser
        private Token Peek() => _tokens[_current];

        private Token Previous() => _tokens[_current - 1];

        private bool IsAtEnd() => Peek().Type == TokenType.EndOfFile;

        private Token Advance()
        {
            if (!IsAtEnd()) _current++;
            return Previous();
        }

        // decision helpers
        private bool Check(TokenType type)
        {
            if (IsAtEnd()) return false;
            return Peek().Type == type;
        }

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

        private Token Consume(TokenType type, string message)
        {
            if (Check(type)) return Advance();
            throw Error(Peek(), message);
        }

        // consume line end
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
