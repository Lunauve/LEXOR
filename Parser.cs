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

            // A legal ELSE is consumed by ParseIfStatement right after its END IF,
            // so one that reaches here has no IF to belong to.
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

        // IF (<BOOL expression>)
        // START IF
        //   <statements>
        // END IF
        // [ELSE IF (<BOOL expression>) START IF ... END IF]*
        // [ELSE START IF ... END IF]
        //
        // The IF keyword has already been matched. ELSE IF is not a node of its
        // own: the rest of the chain is parsed by recursion and becomes the only
        // statement of the else branch, so any length of chain and any depth of
        // nesting fall out of the same rule.
        private Statement ParseIfStatement()
        {
            Token keyword = Previous();

            // The parentheses belong to the IF syntax itself (as the spec writes
            // it), so they are consumed here rather than parsed as a grouping.
            Consume(TokenType.LeftParenthesis, "Expected '(' after 'IF'.");
            Expression condition = ParseExpression();
            Consume(TokenType.RightParenthesis, "Expected ')' after the IF condition.");
            ConsumeEndOfLine("IF condition");

            List<Statement> thenBranch = ParseIfBlock();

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
                    elseBranch = ParseIfBlock();
                }
            }

            return new IfStatement(keyword, condition, thenBranch, elseBranch);
        }

        // START IF / <statements> / END IF. Bodies are made of ordinary
        // statements, so nested IFs come through ParseStatement. The IsAtEnd
        // check stops a missing END IF from looping forever; that case instead
        // fails at whatever END comes next (usually END SCRIPT) with
        // "Expected 'END IF'.".
        private List<Statement> ParseIfBlock()
        {
            ConsumeKeywordPair(TokenType.Start, TokenType.If, "START IF");
            ConsumeEndOfLine("'START IF'");

            var statements = new List<Statement>();
            while (!Check(TokenType.End) && !IsAtEnd())
            {
                statements.Add(ParseStatement());
            }

            ConsumeKeywordPair(TokenType.End, TokenType.If, "END IF");
            ConsumeEndOfLine("'END IF'");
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
