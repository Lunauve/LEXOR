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
        private int _current = 0;

        public Parser(List<Token> tokens)
        {
            _tokens = tokens;
        }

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

            if (!IsAtEnd())
            {
                throw Error(Peek(), "Unexpected code after 'END SCRIPT'.");
            }

            return new ScriptProgram(declarations, statements);
        }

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

            if (Match(TokenType.If))
            {
                return ParseIfStatement();
            }

            if (Match(TokenType.For))
            {
                return ParseForStatement();
            }

            if (Match(TokenType.Repeat))
            {
                return ParseRepeatStatement();
            }

            if (Check(TokenType.Else))
            {
                throw Error(Peek(), "'ELSE' without a matching 'IF'.");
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

        private Statement ParseIfStatement()
        {
            Token keyword = Previous();

            Consume(TokenType.LeftParenthesis, "Expected '(' after 'IF'.");
            Expression condition = ParseExpression();
            Consume(TokenType.RightParenthesis, "Expected ')' after the IF condition.");
            ConsumeEndOfLine("IF condition");

            List<Statement> thenBranch = ParseBlock(TokenType.If, "IF");

            List<Statement>? elseBranch = null;
            if (Match(TokenType.Else))
            {
                if (Match(TokenType.If))
                {
                    elseBranch = new List<Statement> { ParseIfStatement() };
                }
                else
                {
                    ConsumeEndOfLine("'ELSE'");
                    elseBranch = ParseBlock(TokenType.If, "IF");
                }
            }

            return new IfStatement(keyword, condition, thenBranch, elseBranch);
        }

        // FOR (<initialization>, <BOOL expression>, <update>)
        // START FOR
        //   <statements>
        // END FOR
        //
        // Any of the three parts may be left empty, like C's for (;;): FOR (,,)
        // loops until the pass limit. When present, initialization and update
        // must be assignments, e.g. FOR (i=1, i<=5, i=i+1). Commas end each
        // part because the expression grammar has no comma operator.
        private Statement ParseForStatement()
        {
            Token keyword = Previous();

            Consume(TokenType.LeftParenthesis, "Expected '(' after 'FOR'.");
            Expression? initialization = Check(TokenType.Comma) ? null : ParseForAssignment("initialization");
            Consume(TokenType.Comma, "Expected ',' after the FOR initialization.");
            Expression? condition = Check(TokenType.Comma) ? null : ParseExpression();
            Consume(TokenType.Comma, "Expected ',' after the FOR condition.");
            Expression? update = Check(TokenType.RightParenthesis) ? null : ParseForAssignment("update");
            Consume(TokenType.RightParenthesis, "Expected ')' after the FOR update.");
            ConsumeEndOfLine("FOR header");

            List<Statement> body = ParseBlock(TokenType.For, "FOR");
            return new ForStatement(keyword, initialization, condition, update, body);
        }

        private Expression ParseForAssignment(string part)
        {
            Token start = Peek();
            Expression expression = ParseExpression();
            if (expression is not AssignmentExpression)
            {
                throw Error(start, $"The FOR {part} must be an assignment.");
            }

            return expression;
        }

        // REPEAT WHEN (<BOOL expression>)
        // START REPEAT
        //   <statements>
        // END REPEAT
        //
        // REPEAT WHEN is two tokens; REPEAT has been matched, WHEN is required.
        private Statement ParseRepeatStatement()
        {
            Token keyword = Previous();

            Consume(TokenType.When, "Expected 'WHEN' after 'REPEAT'.");
            Consume(TokenType.LeftParenthesis, "Expected '(' after 'REPEAT WHEN'.");
            Expression condition = ParseExpression();
            Consume(TokenType.RightParenthesis, "Expected ')' after the REPEAT WHEN condition.");
            ConsumeEndOfLine("REPEAT WHEN condition");

            List<Statement> body = ParseBlock(TokenType.Repeat, "REPEAT");
            return new RepeatStatement(keyword, condition, body);
        }

        // START <kind> / <statements> / END <kind>, shared by IF, FOR and REPEAT.
        // Bodies are ordinary statements, so any block nests inside any other.
        // The IsAtEnd check stops a missing END from looping forever.
        private List<Statement> ParseBlock(TokenType kind, string name)
        {
            ConsumeKeywordPair(TokenType.Start, kind, $"START {name}");
            ConsumeEndOfLine($"'START {name}'");

            var statements = new List<Statement>();
            while (!Check(TokenType.End) && !IsAtEnd())
            {
                statements.Add(ParseStatement());
            }

            ConsumeKeywordPair(TokenType.End, kind, $"END {name}");
            ConsumeEndOfLine($"'END {name}'");
            return statements;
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

        private Expression ParsePrimary()
        {
            if (Match(TokenType.IntLiteral, TokenType.FloatLiteral,
                      TokenType.CharLiteral, TokenType.StringLiteral))
            {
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

            if (Match(TokenType.LeftParenthesis))
            {
                Expression inner = ParseExpression();
                Consume(TokenType.RightParenthesis, "Expected ')' after expression.");
                return new GroupingExpression(inner);
            }

            if (Match(TokenType.Dollar))
            {
                return new LiteralExpression("\n");
            }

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

        private Token Peek() => _tokens[_current];

        private Token Previous() => _tokens[_current - 1];

        private bool IsAtEnd() => Peek().Type == TokenType.EndOfFile;

        private Token Advance()
        {
            if (!IsAtEnd()) _current++;
            return Previous();
        }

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

        private void ConsumeEndOfLine(string afterWhat)
        {
            Consume(TokenType.EndOfLine, $"Expected end of line after {afterWhat}.");
        }

        private void ConsumeKeywordPair(TokenType first, TokenType second, string phrase)
        {
            Consume(first, $"Expected '{phrase}'.");
            Consume(second, $"Expected '{phrase}'.");
        }

        private static ParseException Error(Token token, string message)
        {
            return new ParseException(token, message);
        }
    }
}
