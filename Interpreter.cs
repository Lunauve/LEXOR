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

        private readonly Func<string>? _readInput;

        private readonly Dictionary<string, Variable> _variables =
            new Dictionary<string, Variable>(StringComparer.Ordinal);

        public Interpreter(TextWriter output, Func<string>? readInput = null)
        {
            _output = output;
            _readInput = readInput;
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

                case ScanStatement scan:
                    ExecuteScan(scan);
                    break;

                case IfStatement ifStatement:
                    ExecuteIf(ifStatement);
                    break;

                case ForStatement forStatement:
                    ExecuteFor(forStatement);
                    break;

                case RepeatStatement repeat:
                    ExecuteRepeat(repeat);
                    break;

                default:
                    throw new InvalidOperationException($"Unhandled statement type {statement.GetType().Name}.");
            }
        }

        // A loop that never ends would leave RUN disabled forever. Past this many
        // passes it is reported as an error. Kept small on purpose for a class
        // project; raise it if the instructor asks.
        private const int MaximumLoopPasses = 1_000;

        private void ExecuteIf(IfStatement ifStatement)
        {
            bool condition = EvaluateCondition(ifStatement.Keyword, ifStatement.Condition);
            IReadOnlyList<Statement>? branch = condition ? ifStatement.ThenBranch : ifStatement.ElseBranch;
            if (branch != null)
            {
                ExecuteBlock(branch);
            }
        }

        // The initialization runs once; then the condition is checked before
        // every pass and the update runs after every pass. An empty part is
        // skipped, and an empty condition counts as TRUE.
        private void ExecuteFor(ForStatement forStatement)
        {
            if (forStatement.Initialization != null)
            {
                Evaluate(forStatement.Initialization);
            }

            int passes = 0;
            while (forStatement.Condition == null
                || EvaluateCondition(forStatement.Keyword, forStatement.Condition))
            {
                CountPass(forStatement.Keyword, ref passes);
                ExecuteBlock(forStatement.Body);
                if (forStatement.Update != null)
                {
                    Evaluate(forStatement.Update);
                }
            }
        }

        // A while loop: the condition is checked before every pass, so a body
        // whose condition starts false never runs.
        private void ExecuteRepeat(RepeatStatement repeat)
        {
            int passes = 0;
            while (EvaluateCondition(repeat.Keyword, repeat.Condition))
            {
                CountPass(repeat.Keyword, ref passes);
                ExecuteBlock(repeat.Body);
            }
        }

        private void CountPass(Token keyword, ref int passes)
        {
            passes++;
            if (passes > MaximumLoopPasses)
            {
                throw Error(keyword,
                    $"'{keyword.Lexeme}' loop ran more than {MaximumLoopPasses} times; it may never end.");
            }
        }

        // IF, FOR and REPEAT WHEN all need a BOOL condition. A "TRUE"/"FALSE"
        // string counts, the same as for AND/OR/NOT.
        private bool EvaluateCondition(Token keyword, Expression conditionExpression)
        {
            object value = Evaluate(conditionExpression);
            if (!TryGetBool(value, out bool condition))
            {
                throw Error(keyword, $"'{keyword.Lexeme}' needs a BOOL condition, not {DescribeType(value)}.");
            }

            return condition;
        }

        private void ExecuteBlock(IReadOnlyList<Statement> statements)
        {
            foreach (Statement statement in statements)
            {
                ExecuteStatement(statement);
            }
        }

        private void ExecuteScan(ScanStatement scan)
        {
            var variables = new List<Variable>();
            foreach (Token name in scan.Variables)
            {
                variables.Add(LookUp(name));
            }

            if (_readInput == null)
            {
                throw Error(scan.Keyword, "no input is available for SCAN.");
            }

            string[] pieces = _readInput().Split(',');
            int expected = scan.Variables.Count;
            if (pieces.Length != expected)
            {
                throw Error(scan.Keyword,
                    $"SCAN expected {expected} value{(expected == 1 ? "" : "s")} but got {pieces.Length}.");
            }

            var values = new object[expected];
            for (int index = 0; index < expected; index++)
            {
                values[index] = ParseInput(pieces[index].Trim(), variables[index].DataType, scan.Variables[index]);
            }

            for (int index = 0; index < expected; index++)
            {
                variables[index].Value = values[index];
            }
        }

        private static object ParseInput(string text, TokenType dataType, Token name)
        {
            switch (dataType)
            {
                case TokenType.Int:
                    if (int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int integer))
                    {
                        return integer;
                    }
                    break;

                case TokenType.Float:
                    if (float.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                            CultureInfo.InvariantCulture, out float number))
                    {
                        return number;
                    }
                    break;

                case TokenType.Char:
                    if (text.Length == 1)
                    {
                        return text[0];
                    }
                    break;

                default:
                    if (text == "TRUE") return true;
                    if (text == "FALSE") return false;
                    break;
            }

            throw Error(name, $"input '{text}' is not a valid {DataTypeName(dataType)} for '{name.Lexeme}'.");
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

                case LogicalExpression logical:
                    return EvaluateLogical(logical);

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

        private object EvaluateUnary(UnaryExpression unary)
        {
            object operand = Evaluate(unary.Operand);

            if (unary.Operator.Type == TokenType.Not)
            {
                return EvaluateNot(unary.Operator, operand);
            }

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

        private static object EvaluateNot(Token notOperator, object operand)
        {
            if (!TryGetBool(operand, out bool value))
            {
                throw Error(notOperator, $"'{notOperator.Lexeme}' needs a BOOL operand.");
            }
            return !value;
        }

        private object EvaluateLogical(LogicalExpression logical)
        {
            Token operatorToken = logical.Operator;

            if (!TryGetBool(Evaluate(logical.Left), out bool left))
            {
                throw LogicalOperandError(operatorToken);
            }

            bool isAnd = operatorToken.Type == TokenType.And;
            if (isAnd && !left) return false;
            if (!isAnd && left) return true;

            if (!TryGetBool(Evaluate(logical.Right), out bool right))
            {
                throw LogicalOperandError(operatorToken);
            }
            return right;
        }

        private static RuntimeException LogicalOperandError(Token operatorToken) =>
            Error(operatorToken, $"'{operatorToken.Lexeme}' needs BOOL operands.");

        private object EvaluateBinary(BinaryExpression binary)
        {
            object left = Evaluate(binary.Left);
            object right = Evaluate(binary.Right);
            Token operatorToken = binary.Operator;

            if (IsComparison(operatorToken.Type))
            {
                return Compare(operatorToken, left, right);
            }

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
                    case TokenType.Percent: return checked(left % right);
                    default: throw UnsupportedOperator(operatorToken);
                }
            }
            catch (OverflowException)
            {
                throw Error(operatorToken, "INT overflow.");
            }
        }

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
                case TokenType.Percent: return left % right;
                default: throw UnsupportedOperator(operatorToken);
            }
        }

        private static bool IsComparison(TokenType type) =>
            type == TokenType.GreaterThan || type == TokenType.LessThan ||
            type == TokenType.GreaterThanOrEqual || type == TokenType.LessThanOrEqual ||
            type == TokenType.Equal || type == TokenType.NotEqual;

        private static bool IsEquality(TokenType type) =>
            type == TokenType.Equal || type == TokenType.NotEqual;

        private object Compare(Token operatorToken, object left, object right)
        {
            if (left is int leftInteger && right is int rightInteger)
            {
                return ApplyComparison(operatorToken, leftInteger.CompareTo(rightInteger));
            }

            if (IsNumber(left) && IsNumber(right))
            {
                return ApplyComparison(operatorToken, ToFloat(left).CompareTo(ToFloat(right)));
            }

            if (left is char leftCharacter && right is char rightCharacter)
            {
                return ApplyComparison(operatorToken, leftCharacter.CompareTo(rightCharacter));
            }

            bool sameKind = (left is bool && right is bool) || (left is string && right is string);
            if (sameKind)
            {
                if (!IsEquality(operatorToken.Type))
                {
                    throw Error(operatorToken,
                        $"'{operatorToken.Lexeme}' cannot order {(left is bool ? "BOOL" : "text")} values; only == and <> work on them.");
                }
                return ApplyComparison(operatorToken, left.Equals(right) ? 0 : 1);
            }

            throw Error(operatorToken,
                $"cannot compare {DescribeType(left)} with {DescribeType(right)}.");
        }

        private static bool ApplyComparison(Token operatorToken, int order)
        {
            switch (operatorToken.Type)
            {
                case TokenType.GreaterThan: return order > 0;
                case TokenType.LessThan: return order < 0;
                case TokenType.GreaterThanOrEqual: return order >= 0;
                case TokenType.LessThanOrEqual: return order <= 0;
                case TokenType.Equal: return order == 0;
                case TokenType.NotEqual: return order != 0;
                default: throw UnsupportedOperator(operatorToken);
            }
        }

        private static RuntimeException UnsupportedOperator(Token operatorToken) =>
            Error(operatorToken, $"operator '{operatorToken.Lexeme}' is not supported yet.");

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
