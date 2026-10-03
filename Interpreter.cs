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

    // The INTERPRETER: the THIRD and final stage of the pipeline
    // (lexer -> parser -> interpreter).
    //
    // Walks the ScriptProgram AST and runs it. Like AstPrinter it dispatches on
    // the record types with C# 9 `switch` pattern matching (no visitor
    // interface, by choice).
    //
    // RUNTIME VALUES are plain C# objects, one CLR type per LEXOR type:
    //   INT   -> int     (4 bytes)
    //   FLOAT -> float   (4 bytes)
    //   CHAR  -> char
    //   BOOL  -> bool    (printed as TRUE / FALSE)
    //   text  -> string  (string literals, `$`, escapes, and `&` results; no
    //                     variable can hold one, but they flow through PRINT)
    //
    // LEXOR writes BOOL values as the strings "TRUE" / "FALSE". Those strings
    // become real bools when stored in a BOOL variable.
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
        // while `a=10, b=a` works.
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
