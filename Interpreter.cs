#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LEXOR
{
    public sealed class RuntimeException : Exception
    {
        public Token Token { get; }

        public RuntimeException(Token token, string message)
            : base($"Line {token.Line}: {message}")
        {
            Token = token;
        }
    }
    public sealed class Interpreter
    {
        private sealed class Variable
        {
            public TokenType DataType { get; }
            public object? Value { get; set; }

            public Variable(TokenType dataType, object? value)
            {
                DataType = dataType;
                Value = value;
            }
        }

        private readonly TextWriter _output;

        private readonly Dictionary<string, Variable> _variables =
            new Dictionary<string, Variable>(StringComparer.Ordinal);

        public Interpreter(TextWriter output)
        {
            _output = output;
        }

        public void Execute(ScriptProgram program)
        {
            foreach (DeclarationStatement declaration in program.Declarations)
            {
                ExecuteStatement(declaration);
            }

            foreach (Statement statement in program.Statements)
            {
                ExecuteStatement(statement);
            }
        }

        private void ExecuteStatement(Statement statement)
        {
            switch (statement)
            {
                case DeclarationStatement declaration:
                    ExecuteDeclaration(declaration);
                    break;

                case ExpressionStatement expressionStatement:
                    Evaluate(expressionStatement.Expression);
                    break;

                case PrintStatement print:
                    _output.Write(Stringify(Evaluate(print.Value)));
                    break;

                default:
                    throw new InvalidOperationException($"Unhandled statement type {statement.GetType().Name}.");
            }
        }

        private void ExecuteDeclaration(DeclarationStatement declaration)
        {
            TokenType dataType = declaration.DataType.Type;

            foreach (VariableDeclaration variable in declaration.Variables)
            {
                object? value = null;
                if (variable.Initializer != null)
                {
                    value = ConvertForAssignment(dataType, Evaluate(variable.Initializer), variable.Name);
                }

                if (_variables.ContainsKey(variable.Name.Lexeme))
                {
                    throw Error(variable.Name, $"variable '{variable.Name.Lexeme}' is already declared.");
                }

                _variables[variable.Name.Lexeme] = new Variable(dataType, value);
            }
        }


        private object Evaluate(Expression expression)
        {
            switch (expression)
            {
                case LiteralExpression literal:
                    return literal.Value!;

                case VariableExpression variable:
                    return ReadVariable(variable.Name);

                case AssignmentExpression assignment:
                    return EvaluateAssignment(assignment);

                case UnaryExpression unary:
                    return EvaluateUnary(unary);

                case ConcatenationExpression concatenation:
                    return Stringify(Evaluate(concatenation.Left)) + Stringify(Evaluate(concatenation.Right));

                case BinaryExpression binary:
                    return EvaluateBinary(binary);

                case GroupingExpression grouping:
                    return Evaluate(grouping.Inner);

                default:
                    throw new InvalidOperationException($"Unhandled expression type {expression.GetType().Name}.");
            }
        }

        private object ReadVariable(Token name)
        {
            Variable variable = LookUp(name);
            if (variable.Value == null)
            {
                throw Error(name, $"variable '{name.Lexeme}' has no value yet.");
            }
            return variable.Value;
        }

        private object EvaluateAssignment(AssignmentExpression assignment)
        {
            object value = Evaluate(assignment.Value);
            Variable variable = LookUp(assignment.Name);
            object stored = ConvertForAssignment(variable.DataType, value, assignment.Name);
            variable.Value = stored;
            return stored;
        }

        // + and - work on numbers only. Negating int.MinValue doesn't fit in an INT,
        // so it's checked and reported as overflow.
        private object EvaluateUnary(UnaryExpression unary)
        {
            object operand = Evaluate(unary.Operand);
            bool isNegation = unary.Operator.Type == TokenType.Minus;

            switch (operand)
            {
                case int integer:
                    try
                    {
                        return isNegation ? checked(-integer) : integer;
                    }
                    catch (OverflowException)
                    {
                        throw Error(unary.Operator, "INT overflow.");
                    }

                case float number:
                    return isNegation ? -number : number;

                default:
                    throw Error(unary.Operator,
                        $"unary '{unary.Operator.Lexeme}' needs a number, not {DescribeType(operand)}.");
            }
        }

        // Arithmetic works on numbers only. INT op INT stays INT; if either side is
        // a FLOAT the result is FLOAT. Left side is evaluated before the right.
        private object EvaluateBinary(BinaryExpression binary)
        {
            object left = Evaluate(binary.Left);
            object right = Evaluate(binary.Right);
            Token operatorToken = binary.Operator;

            if (!IsNumber(left) || !IsNumber(right))
            {
                throw Error(operatorToken,
                    $"'{operatorToken.Lexeme}' needs two numbers, not {DescribeType(left)} and {DescribeType(right)}.");
            }

            if (left is int leftInteger && right is int rightInteger)
            {
                return IntegerArithmetic(operatorToken, leftInteger, rightInteger);
            }

            return FloatArithmetic(operatorToken, ToFloat(left), ToFloat(right));
        }

        // checked so a result past 4 bytes is an error instead of wrapping around.
        // C# / and % on ints already truncate toward zero. int.MinValue / -1 also
        // overflows, which the same catch reports.
        private object IntegerArithmetic(Token operatorToken, int left, int right)
        {
            if ((operatorToken.Type == TokenType.Slash || operatorToken.Type == TokenType.Percent) && right == 0)
            {
                throw Error(operatorToken, DivisionByZeroMessage(operatorToken));
            }

            try
            {
                switch (operatorToken.Type)
                {
                    case TokenType.Plus: return checked(left + right);
                    case TokenType.Minus: return checked(left - right);
                    case TokenType.Star: return checked(left * right);
                    case TokenType.Slash: return checked(left / right);
                    default: return checked(left % right);
                }
            }
            catch (OverflowException)
            {
                throw Error(operatorToken, "INT overflow.");
            }
        }

        // FLOAT division by zero would give Infinity/NaN in C#; LEXOR treats it as an error like INT.
        private object FloatArithmetic(Token operatorToken, float left, float right)
        {
            if ((operatorToken.Type == TokenType.Slash || operatorToken.Type == TokenType.Percent) && right == 0f)
            {
                throw Error(operatorToken, DivisionByZeroMessage(operatorToken));
            }

            switch (operatorToken.Type)
            {
                case TokenType.Plus: return left + right;
                case TokenType.Minus: return left - right;
                case TokenType.Star: return left * right;
                case TokenType.Slash: return left / right;
                default: return left % right;
            }
        }

        private static string DivisionByZeroMessage(Token operatorToken) =>
            operatorToken.Type == TokenType.Slash ? "division by zero." : "modulo by zero.";

        private static bool IsNumber(object value) => value is int || value is float;

        private static float ToFloat(object value) => value is int integer ? integer : (float)value;

        private object ConvertForAssignment(TokenType dataType, object value, Token name)
        {
            switch (dataType)
            {
                case TokenType.Int:
                    if (value is int) return value;
                    break;

                case TokenType.Float:
                    if (value is float) return value;
                    if (value is int integer) return (float)integer;
                    break;

                case TokenType.Char:
                    if (value is char) return value;
                    break;

                case TokenType.Bool:
                    if (value is bool) return value;
                    if (value is string)
                    {
                        if (TryGetBool(value, out bool boolean)) return boolean;
                        throw Error(name, $"BOOL variable '{name.Lexeme}' must be \"TRUE\" or \"FALSE\".");
                    }
                    break;
            }

            throw Error(name,
                $"cannot assign {DescribeType(value)} to {DataTypeName(dataType)} variable '{name.Lexeme}'.");
        }

        private static bool TryGetBool(object value, out bool result)
        {
            switch (value)
            {
                case bool boolean:
                    result = boolean;
                    return true;
                case "TRUE":
                    result = true;
                    return true;
                case "FALSE":
                    result = false;
                    return true;
                default:
                    result = false;
                    return false;
            }
        }

        private static string DescribeType(object value)
        {
            switch (value)
            {
                case int _: return "INT";
                case float _: return "FLOAT";
                case char _: return "CHAR";
                case bool _: return "BOOL";
                default: return "a string";
            }
        }

        private static string DataTypeName(TokenType dataType)
        {
            switch (dataType)
            {
                case TokenType.Int: return "INT";
                case TokenType.Float: return "FLOAT";
                case TokenType.Char: return "CHAR";
                default: return "BOOL";
            }
        }

        private static string Stringify(object value)
        {
            switch (value)
            {
                case bool boolean: return boolean ? "TRUE" : "FALSE";
                case float number: return number.ToString(CultureInfo.InvariantCulture);
                case int number: return number.ToString(CultureInfo.InvariantCulture);
                default: return value.ToString();
            }
        }

        // helper lokking up variable with its value
        private Variable LookUp(Token name)
        {
            if (!_variables.TryGetValue(name.Lexeme, out Variable? variable))
            {
                throw Error(name, $"variable '{name.Lexeme}' is not declared.");
            }
            return variable;
        }

        private static RuntimeException Error(Token token, string message)
        {
            return new RuntimeException(token, message);
        }
    }
}
