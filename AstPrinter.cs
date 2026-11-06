#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace LEXOR
{
    // DEBUG AID: renders a ScriptProgram AST as an indented text tree, e.g.
    //
    //   ScriptProgram
    //   ├── Declarations
    //   │   └── DeclarationStatement INT
    //   │       ├── x
    //   │       └── z
    //   │           └── Literal 5 (Int32)
    //   └── Statements
    //       └── PrintStatement
    //           └── Concatenation &
    //               ├── Variable x
    //               └── Literal "\n" (String)
    //
    // It walks the tree with C# 9 `switch` pattern matching on the record types,
    // the same technique the evaluator will use (no visitor interface, by choice),
    // so it doubles as a check that every node type is handled.
    //
    // Not part of the language pipeline — Form1 shows its output in
    // component_box_tree so the parser's output can be inspected by eye.
    public static class AstPrinter
    {
        public static string Print(ScriptProgram program)
        {
            StringBuilder output = new StringBuilder();
            output.AppendLine("ScriptProgram");

            WriteChildren(output, "", new List<Action<string, bool>>
            {
                (indent, isLast) => WriteGroup(output, indent, isLast, "Declarations", program.Declarations, WriteStatement),
                (indent, isLast) => WriteGroup(output, indent, isLast, "Statements", program.Statements, WriteStatement),
            });

            return output.ToString();
        }

        // ---- Tree layout helpers ----------------------------------------------

        // Writes one row: the connector for this child, then its label. Returns
        // the indent that THIS node's own children must use — a vertical bar
        // continues the line down when more siblings follow, blank space when not.
        private static string WriteLine(StringBuilder output, string indent, bool isLast, string label)
        {
            output.Append(indent);
            output.Append(isLast ? "└── " : "├── ");
            output.AppendLine(label);
            return indent + (isLast ? "    " : "│   ");
        }

        // Runs each child writer, telling it whether it is the final sibling so
        // it can pick the right connector.
        private static void WriteChildren(StringBuilder output, string indent, List<Action<string, bool>> children)
        {
            for (int index = 0; index < children.Count; index++)
            {
                children[index](indent, index == children.Count - 1);
            }
        }

        // A labelled list of nodes (Declarations, Statements). An empty list is
        // shown as "(none)" so it's clear the parser produced nothing there.
        private static void WriteGroup<TNode>(
            StringBuilder output, string indent, bool isLast, string label,
            IReadOnlyList<TNode> nodes, Action<StringBuilder, string, bool, TNode> writeNode)
        {
            string childIndent = WriteLine(output, indent, isLast, label);
            if (nodes.Count == 0)
            {
                WriteLine(output, childIndent, true, "(none)");
                return;
            }

            for (int index = 0; index < nodes.Count; index++)
            {
                writeNode(output, childIndent, index == nodes.Count - 1, nodes[index]);
            }
        }

        // ---- Statements --------------------------------------------------------

        private static void WriteStatement(StringBuilder output, string indent, bool isLast, Statement statement)
        {
            switch (statement)
            {
                case DeclarationStatement declaration:
                {
                    string childIndent = WriteLine(output, indent, isLast,
                        $"DeclarationStatement {declaration.DataType.Lexeme}");
                    for (int index = 0; index < declaration.Variables.Count; index++)
                    {
                        VariableDeclaration variable = declaration.Variables[index];
                        bool variableIsLast = index == declaration.Variables.Count - 1;
                        string variableIndent = WriteLine(output, childIndent, variableIsLast, variable.Name.Lexeme);
                        if (variable.Initializer != null)
                        {
                            WriteExpression(output, variableIndent, true, variable.Initializer);
                        }
                    }
                    break;
                }

                case ExpressionStatement expressionStatement:
                {
                    string childIndent = WriteLine(output, indent, isLast, "ExpressionStatement");
                    WriteExpression(output, childIndent, true, expressionStatement.Expression);
                    break;
                }

                case PrintStatement print:
                {
                    string childIndent = WriteLine(output, indent, isLast, "PrintStatement");
                    WriteExpression(output, childIndent, true, print.Value);
                    break;
                }

                case ScanStatement scan:
                {
                    string childIndent = WriteLine(output, indent, isLast, "ScanStatement");
                    for (int index = 0; index < scan.Variables.Count; index++)
                    {
                        WriteLine(output, childIndent, index == scan.Variables.Count - 1, scan.Variables[index].Lexeme);
                    }
                    break;
                }

                case IfStatement ifStatement:
                {
                    string childIndent = WriteLine(output, indent, isLast, "IfStatement");
                    string conditionIndent = WriteLine(output, childIndent, false, "Condition");
                    WriteExpression(output, conditionIndent, true, ifStatement.Condition);
                    WriteGroup(output, childIndent, ifStatement.ElseBranch == null, "Then", ifStatement.ThenBranch, WriteStatement);
                    if (ifStatement.ElseBranch != null)
                    {
                        WriteGroup(output, childIndent, true, "Else", ifStatement.ElseBranch, WriteStatement);
                    }
                    break;
                }

                case ForStatement forStatement:
                {
                    string childIndent = WriteLine(output, indent, isLast, "ForStatement");
                    WriteOptionalPart(output, childIndent, "Initialization", forStatement.Initialization);
                    WriteOptionalPart(output, childIndent, "Condition", forStatement.Condition);
                    WriteOptionalPart(output, childIndent, "Update", forStatement.Update);
                    WriteGroup(output, childIndent, true, "Body", forStatement.Body, WriteStatement);
                    break;
                }

                case RepeatStatement repeat:
                {
                    string childIndent = WriteLine(output, indent, isLast, "RepeatStatement");
                    string conditionIndent = WriteLine(output, childIndent, false, "Condition");
                    WriteExpression(output, conditionIndent, true, repeat.Condition);
                    WriteGroup(output, childIndent, true, "Body", repeat.Body, WriteStatement);
                    break;
                }

                default:
                    WriteLine(output, indent, isLast, $"<unknown statement {statement.GetType().Name}>");
                    break;
            }
        }

        // A FOR header part that may be left empty.
        private static void WriteOptionalPart(StringBuilder output, string indent, string label, Expression? part)
        {
            if (part == null)
            {
                WriteLine(output, indent, false, $"{label} (empty)");
                return;
            }

            string partIndent = WriteLine(output, indent, false, label);
            WriteExpression(output, partIndent, true, part);
        }

        // ---- Expressions -------------------------------------------------------

        private static void WriteExpression(StringBuilder output, string indent, bool isLast, Expression expression)
        {
            switch (expression)
            {
                case LiteralExpression literal:
                    WriteLine(output, indent, isLast, $"Literal {FormatValue(literal.Value)}");
                    break;

                case VariableExpression variable:
                    WriteLine(output, indent, isLast, $"Variable {variable.Name.Lexeme}");
                    break;

                case AssignmentExpression assignment:
                {
                    string childIndent = WriteLine(output, indent, isLast, $"Assignment {assignment.Name.Lexeme} =");
                    WriteExpression(output, childIndent, true, assignment.Value);
                    break;
                }

                case UnaryExpression unary:
                {
                    string childIndent = WriteLine(output, indent, isLast, $"Unary {unary.Operator.Lexeme}");
                    WriteExpression(output, childIndent, true, unary.Operand);
                    break;
                }

                case ConcatenationExpression concatenation:
                {
                    string childIndent = WriteLine(output, indent, isLast, $"Concatenation {concatenation.Operator.Lexeme}");
                    WriteExpression(output, childIndent, false, concatenation.Left);
                    WriteExpression(output, childIndent, true, concatenation.Right);
                    break;
                }

                case BinaryExpression binary:
                {
                    string childIndent = WriteLine(output, indent, isLast, $"Binary {binary.Operator.Lexeme}");
                    WriteExpression(output, childIndent, false, binary.Left);
                    WriteExpression(output, childIndent, true, binary.Right);
                    break;
                }

                case LogicalExpression logical:
                {
                    string childIndent = WriteLine(output, indent, isLast, $"Logical {logical.Operator.Lexeme}");
                    WriteExpression(output, childIndent, false, logical.Left);
                    WriteExpression(output, childIndent, true, logical.Right);
                    break;
                }

                case GroupingExpression grouping:
                {
                    string childIndent = WriteLine(output, indent, isLast, "Grouping ( )");
                    WriteExpression(output, childIndent, true, grouping.Inner);
                    break;
                }

                default:
                    WriteLine(output, indent, isLast, $"<unknown expression {expression.GetType().Name}>");
                    break;
            }
        }

        // Shows a literal's value together with its runtime type, so INT 5,
        // FLOAT 5.0, CHAR '5', and STRING "5" are distinguishable in the tree.
        // Newlines and other control characters are made visible.
        private static string FormatValue(object? value)
        {
            switch (value)
            {
                case null:
                    return "null";
                case string text:
                    return $"\"{MakeVisible(text)}\" (String)";
                case char character:
                    return $"'{MakeVisible(character.ToString())}' (Char)";
                default:
                    return $"{value} ({value.GetType().Name})";
            }
        }

        private static string MakeVisible(string text)
        {
            return text.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        }
    }
}
