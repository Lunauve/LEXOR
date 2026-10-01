using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LEXOR
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();

            // The AST pane draws its tree with box-drawing characters, which only
            // line up in a fixed-width font; no wrapping so deep nodes stay on one row.
            component_box_tree.Font = new Font("Consolas", 9.75F);
            component_box_tree.WordWrap = false;

            // The error log is a Details-view ListView, which shows nothing until
            // it has columns. Its background is black, so the text must be white.
            component_error_log.ForeColor = Color.White;
            component_error_log.FullRowSelect = true;
            component_error_log.Columns.Add("Type", 80);
            component_error_log.Columns.Add("Message", 380);
        }

        // Adds one row to the error log, e.g. ("Parse error", "Line 3: ...").
        private void LogError(string type, string message)
        {
            ListViewItem row = new ListViewItem(type);
            row.SubItems.Add(message);
            component_error_log.Items.Add(row);
        }

        private void component_button_RUN_Click(object sender, EventArgs e)
        {
            string source = component_code_editor.Text;

            // Each run starts with a clean error log.
            component_error_log.Items.Clear();

            // Stage 1 of the pipeline: tokenize the editor's contents.
            Lexer lexer = new Lexer(source);
            List<Token> tokens = lexer.ScanTokens();

            // Stage 2: parse the tokens and show the resulting AST in the tree
            // pane (debugging aid). The parser stops at the first syntax error,
            // so on failure the error goes to the error log and nothing runs.
            ScriptProgram program;
            try
            {
                Parser parser = new Parser(tokens);
                program = parser.Parse();
                component_box_tree.Text = AstPrinter.Print(program);
            }
            catch (ParseException exception)
            {
                component_box_tree.Text = "";
                component_console.Text = "";
                LogError("Parse error", exception.Message);
                return;
            }

            // Stage 3: run the program. Output is collected in a StringWriter so
            // that anything PRINTed before a runtime error still shows in the
            // console, while the error itself goes to the error log.
            StringWriter output = new StringWriter();
            try
            {
                Interpreter interpreter = new Interpreter(output);
                interpreter.Execute(program);
            }
            catch (RuntimeException exception)
            {
                LogError("Runtime error", exception.Message);
            }

            component_console.Text = output.ToString();
        }
    }
}
