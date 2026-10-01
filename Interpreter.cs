// Nullable scoped to this file only (see CLAUDE.md conventions), so runtime
// values typed `object?` (null = "declared but never given a value") are
// meaningful without flooding the WinForms code with warnings.
#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LEXOR
{
    // Thrown when a program that PARSED fine does something illegal while it
    // runs: an undeclared variable, a type mismatch, division by zero, INT
    // overflow. Like ParseException it carries a Token so the message names the
    // source line, and it stops the program at the first error.
    public sealed class RuntimeException : Exception
    {
        public Token Token { get; }

        public RuntimeException(Token token, string message)
            : base($"Line {token.Line}: {message}")
        {
            Token = token;
        }
    }

    // The INTERPRETER: the THIRD and final stage of the pipeline
    // (lexer -> parser -> interpreter).
    //
    // Walks the ScriptProgram AST and runs it. Like AstPrinter it dispatches on
    // the record types with C# 9 `switch` pattern matching (no visitor
    // interface, by choice).
    //
    // RUNTIME VALUES are plain C# objects, one CLR type per LEXOR type:
    //   INT   -> int     (4 bytes, overflow is an error, not a silent wrap)
    //   FLOAT -> float   (4 bytes)
    //   CHAR  -> char
    //   BOOL  -> bool    (printed as TRUE / FALSE)
    //   text  -> string  (string literals, `$`, escapes, and `&` results; no
    //                     variable can hold one, but they flow through PRINT)
    //
    // LEXOR writes BOOL values as the strings "TRUE" / "FALSE". Those strings
    // become real bools when stored in a BOOL variable, and are also accepted
    // anywhere a BOOL is expected (AND / OR / NOT, == against a BOOL).
    //
    // Output goes to a TextWriter rather than straight to the GUI, so the
    // interpreter knows nothing about WinForms and anything printed before a
    // runtime error is already written when the error is thrown.
    public sealed class Interpreter
    {
        // A declared variable: its fixed type (the Int/Float/Char/Bool keyword
        // token type from its DECLARE) and its current value. Value is null until
        // the variable is first given one. A class, not a record, because unlike
        // the AST this is runtime state that changes on every assignment.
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

        // Every variable in the program, by case-sensitive name. LEXOR has a
        // single flat scope: all declarations sit at the top of the script.
        private readonly Dictionary<string, Variable> _variables =
            new Dictionary<string, Variable>(StringComparer.Ordinal);

        public Interpreter(TextWriter output)
        {
            _output = output;
        }

        // Entry point. Runs the declarations in order, then the statements in
        // order. Throws RuntimeException at the first runtime error; whatever was
        // printed up to that point has already gone to the output writer.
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

        // ======================== Statements ========================

        private void ExecuteStatement(Statement statement)
        {
            switch (statement)
            {
                case DeclarationStatement declaration:
                    ExecuteDeclaration(declaration);
                    break;

                case ExpressionStatement expressionStatement:
                    // Always an assignment (the parser rejects anything else); the
                    // value it produces is only needed inside chains, so drop it.
                    Evaluate(expressionStatement.Expression);
                    break;

                case PrintStatement print:
                    // PRINT adds no newline of its own; only `$` breaks a line.
                    _output.Write(Stringify(Evaluate(print.Value)));
                    break;

                default:
                    throw new InvalidOperationException($"Unhandled statement type {statement.GetType().Name}.");
            }
        }

        // DECLARE <type> a, b=<expr>, ...
        // Names are created left to right. Each initializer is evaluated BEFORE
        // its own name exists, so `a=b, b=1` fails ('b' is not declared yet)
        // while `a=10, b=a*2` works.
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

        // ======================== Expressions ========================

        private object Evaluate(Expression expression)
        {
            switch (expression)
            {
                case LiteralExpression literal:
                    // The parser only builds literals from literal tokens, `$`, and
                    // escapes, so Value is never null.
                    return literal.Value!;

                case VariableExpression variable:
                    return ReadVariable(variable.Name);

                case AssignmentExpression assignment:
                    return EvaluateAssignment(assignment);

                case GroupingExpression grouping:
                    return Evaluate(grouping.Inner);

                case UnaryExpression unary:
                    return EvaluateUnary(unary);

                case BinaryExpression binary:
                    return EvaluateBinary(binary);

                case LogicalExpression logical:
                    return EvaluateLogical(logical);

                case ConcatenationExpression concatenation:
                    return Stringify(Evaluate(concatenation.Left)) + Stringify(Evaluate(concatenation.Right));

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

        // Stores the value and returns what was STORED (after conversion), so in
        // `x = y = 4` the outer assignment receives y's value. The right side is
        // evaluated first, so in `x = c = 'a'` the CHAR assignment to c succeeds
        // before the INT assignment to x fails.
        private object EvaluateAssignment(AssignmentExpression assignment)
        {
            object value = Evaluate(assignment.Value);
            Variable variable = LookUp(assignment.Name);
            object stored = ConvertForAssignment(variable.DataType, value, assignment.Name);
            variable.Value = stored;
            return stored;
        }

        // Unary - and + (numbers only) and NOT (BOOL only).
        private object EvaluateUnary(UnaryExpression unary)
        {
            object operand = Evaluate(unary.Operand);
            Token operatorToken = unary.Operator;

            switch (operatorToken.Type)
            {
                case TokenType.Not:
                    if (!TryGetBool(operand, out bool boolean))
                    {
                        throw Error(operatorToken, "'NOT' needs a BOOL operand.");
                    }
                    return !boolean;

                case TokenType.Minus:
                    if (operand is int negatedInteger)
                    {
                        // checked: -(-2147483648) does not fit in 4 bytes.
                        return CheckedInteger(operatorToken, () => checked(-negatedInteger));
                    }
                    if (operand is float negatedFloat)
                    {
                        return -negatedFloat;
                    }
                    throw Error(operatorToken, "unary '-' needs a number.");

                case TokenType.Plus:
                    if (operand is int || operand is float)
                    {
                        return operand;
                    }
                    throw Error(operatorToken, "unary '+' needs a number.");

                default:
                    throw new InvalidOperationException($"Unhandled unary operator {operatorToken.Type}.");
            }
        }

        // Arithmetic (* / % + -) and comparison (> < >= <= == <>).
        private object EvaluateBinary(BinaryExpression binary)
        {
            object left = Evaluate(binary.Left);
            object right = Evaluate(binary.Right);
            Token operatorToken = binary.Operator;

            switch (operatorToken.Type)
            {
                case TokenType.Plus:
                case TokenType.Minus:
                case TokenType.Star:
                case TokenType.Slash:
                case TokenType.Percent:
                    return EvaluateArithmetic(operatorToken, left, right);

                default:
                    return EvaluateComparison(operatorToken, left, right);
            }
        }

        // Strongly typed arithmetic: both sides must be numbers.
        //   INT op INT     -> INT   (/ truncates toward zero, overflow is an error)
        //   FLOAT involved -> FLOAT (the INT side is widened)
        // Dividing by zero is an error for both, even though C# floats would
        // quietly give Infinity.
        private object EvaluateArithmetic(Token operatorToken, object left, object right)
        {
            if (!IsNumber(left) || !IsNumber(right))
            {
                throw Error(operatorToken,
                    $"'{operatorToken.Lexeme}' needs numbers, but got {DescribeType(left)} and {DescribeType(right)}.");
            }

            bool isDivision = operatorToken.Type == TokenType.Slash || operatorToken.Type == TokenType.Percent;

            if (left is int leftInteger && right is int rightInteger)
            {
                if (isDivision && rightInteger == 0)
                {
                    throw Error(operatorToken, "division by zero.");
                }

                return CheckedInteger(operatorToken, () =>
                {
                    switch (operatorToken.Type)
                    {
                        case TokenType.Plus: return checked(leftInteger + rightInteger);
                        case TokenType.Minus: return checked(leftInteger - rightInteger);
                        case TokenType.Star: return checked(leftInteger * rightInteger);
                        case TokenType.Slash: return checked(leftInteger / rightInteger);
                        default: return checked(leftInteger % rightInteger);
                    }
                });
            }

            float leftFloat = ToFloat(left);
            float rightFloat = ToFloat(right);

            if (isDivision && rightFloat == 0f)
            {
                throw Error(operatorToken, "division by zero.");
            }

            switch (operatorToken.Type)
            {
                case TokenType.Plus: return leftFloat + rightFloat;
                case TokenType.Minus: return leftFloat - rightFloat;
                case TokenType.Star: return leftFloat * rightFloat;
                case TokenType.Slash: return leftFloat / rightFloat;
                default: return leftFloat % rightFloat;
            }
        }

        // Which pairs of values can be compared:
        //   number vs number  all six operators (INT is widened if FLOAT is involved)
        //   CHAR vs CHAR      all six, by character code ('Z' < 'a')
        //   BOOL vs BOOL      == and <> only (a "TRUE"/"FALSE" string counts as BOOL)
        //   text vs text      == and <> only
        // Anything else (CHAR vs INT, BOOL vs number, ...) is a type error.
        private object EvaluateComparison(Token operatorToken, object left, object right)
        {
            if (IsNumber(left) && IsNumber(right))
            {
                int order = left is int leftInteger && right is int rightInteger
                    ? leftInteger.CompareTo(rightInteger)
                    : ToFloat(left).CompareTo(ToFloat(right));
                return ApplyOrdering(operatorToken, order);
            }

            if (left is char leftCharacter && right is char rightCharacter)
            {
                return ApplyOrdering(operatorToken, leftCharacter.CompareTo(rightCharacter));
            }

            bool isEquality = operatorToken.Type == TokenType.Equal || operatorToken.Type == TokenType.NotEqual;

            if ((left is bool || right is bool) &&
                TryGetBool(left, out bool leftBool) && TryGetBool(right, out bool rightBool))
            {
                if (!isEquality)
                {
                    throw Error(operatorToken, $"'{operatorToken.Lexeme}' cannot compare BOOL values.");
                }
                return ApplyOrdering(operatorToken, leftBool == rightBool ? 0 : 1);
            }

            if (left is string leftText && right is string rightText)
            {
                if (!isEquality)
                {
                    throw Error(operatorToken, $"'{operatorToken.Lexeme}' cannot compare text values.");
                }
                return ApplyOrdering(operatorToken, string.CompareOrdinal(leftText, rightText));
            }

            throw Error(operatorToken,
                $"'{operatorToken.Lexeme}' cannot compare {DescribeType(left)} and {DescribeType(right)}.");
        }

        // Turns a CompareTo-style result (negative / zero / positive) into the
        // answer for one relational operator.
        private static bool ApplyOrdering(Token operatorToken, int order)
        {
            switch (operatorToken.Type)
            {
                case TokenType.Greater: return order > 0;
                case TokenType.Less: return order < 0;
                case TokenType.GreaterEqual: return order >= 0;
                case TokenType.LessEqual: return order <= 0;
                case TokenType.Equal: return order == 0;
                case TokenType.NotEqual: return order != 0;
                default: throw new InvalidOperationException($"Unhandled comparison operator {operatorToken.Type}.");
            }
        }

        // AND / OR on BOOL operands. Short-circuits: when the left side already
        // decides the answer (FALSE AND ..., TRUE OR ...) the right side is not
        // evaluated at all.
        private object EvaluateLogical(LogicalExpression logical)
        {
            Token operatorToken = logical.Operator;
            string needsBool = $"'{operatorToken.Lexeme}' needs BOOL operands.";

            if (!TryGetBool(Evaluate(logical.Left), out bool left))
            {
                throw Error(operatorToken, needsBool);
            }

            bool isOr = operatorToken.Type == TokenType.Or;
            if (isOr && left) return true;
            if (!isOr && !left) return false;

            if (!TryGetBool(Evaluate(logical.Right), out bool right))
            {
                throw Error(operatorToken, needsBool);
            }
            return right;
        }

        // ======================== Types and conversion ========================

        // Checks a value against a variable's declared type before it is stored,
        // and converts it where LEXOR allows:
        //   INT   <- INT only (a FLOAT is NOT silently truncated)
        //   FLOAT <- FLOAT, or INT (widened)
        //   CHAR  <- CHAR only
        //   BOOL  <- BOOL, or exactly the string "TRUE" / "FALSE" (case-sensitive)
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

        // A BOOL, or one of the two strings LEXOR uses to write a BOOL literal.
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

        private static bool IsNumber(object value) => value is int || value is float;

        private static float ToFloat(object value) => value is int integer ? integer : (float)value;

        // Runs INT arithmetic in a checked context and turns a C# overflow into a
        // LEXOR error, since INT is exactly 4 bytes and wrapping would hide bugs.
        private static object CheckedInteger(Token operatorToken, Func<int> operation)
        {
            try
            {
                return operation();
            }
            catch (OverflowException)
            {
                throw Error(operatorToken, "INT overflow.");
            }
        }

        // How a value's type is named in error messages: the LEXOR type name, or
        // "a string" for text (LEXOR has no string type to name).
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

        // The text form of a value, used by PRINT and `&`. Numbers use the
        // invariant culture so a FLOAT always prints with '.', whatever the
        // machine's regional settings (3.5, not 3,5). A whole-valued FLOAT
        // prints without a decimal part (3.0 -> "3"), C#'s default.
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

        // ======================== Helpers ========================

        private Variable LookUp(Token name)
        {
            if (!_variables.TryGetValue(name.Lexeme, out Variable? variable))
            {
                throw Error(name, $"variable '{name.Lexeme}' is not declared.");
            }
            return variable;
        }

        // Builds (but doesn't throw) the exception, so call sites read
        // `throw Error(...)`, matching Parser.Error.
        private static RuntimeException Error(Token token, string message)
        {
            return new RuntimeException(token, message);
        }
    }
}
