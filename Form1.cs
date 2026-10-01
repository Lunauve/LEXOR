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
        }

        private void component_button_RUN_Click(object sender, EventArgs e)
        {
            string source = component_code_editor.Text;

            // Stage 1 of the pipeline: tokenize the editor's contents.
            Lexer lexer = new Lexer(source);
            List<Token> tokens = lexer.ScanTokens();

            // Stage 2: parse the tokens and show the resulting AST in the tree
            // pane (debugging aid). The parser stops at the first syntax error,
            // so on failure both panes show that error and nothing runs.
            ScriptProgram program;
            try
            {
                Parser parser = new Parser(tokens);
                program = parser.Parse();
                component_box_tree.Text = AstPrinter.Print(program);
            }
            catch (ParseException exception)
            {
                component_box_tree.Text = "Parse error: " + exception.Message;
                component_console.Text = "Parse error: " + exception.Message;
                return;
            }

            // Stage 3: run the program. Output is collected in a StringWriter so
            // that anything PRINTed before a runtime error still shows, followed
            // by the error itself.
            StringWriter output = new StringWriter();
            try
            {
                Interpreter interpreter = new Interpreter(output);
                interpreter.Execute(program);
            }
            catch (RuntimeException exception)
            {
                string printedSoFar = output.ToString();
                if (printedSoFar.Length > 0 && !printedSoFar.EndsWith("\n"))
                {
                    output.Write("\n"); // keep the error on its own line
                }
                output.Write("Runtime error: " + exception.Message);
            }

            component_console.Text = output.ToString();
        }
    }
}
