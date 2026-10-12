using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LEXOR
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();

            //AST for debugging
            component_box_tree.Font = new Font("Consolas", 9.75F);
            component_box_tree.WordWrap = false;
            component_error_log.ForeColor = Color.White;
            component_error_log.FullRowSelect = true;
            component_error_log.Columns.Add("Type", 80);
            component_error_log.Columns.Add("Message", 380);
        }

        private void LogError(string type, string message)
        {
            ListViewItem row = new ListViewItem(type);
            row.SubItems.Add(message);
            component_error_log.Items.Add(row);
        }

        private void component_button_RUN_Click(object sender, EventArgs e)
        {
            string source = component_code_editor.Text;
            string parsedNoError = "No error.";

            component_error_log.Items.Clear();
            component_console.Text = "".ToString();

            Lexer lexer = new Lexer(source);
            List<Token> tokens = lexer.ScanTokens();

            ScriptProgram program;
            try
            {
                Parser parser = new Parser(tokens);
                program = parser.Parse();

                //for debugging only
                //component_box_tree.Text = AstPrinter.Print(program);
            }
            catch (ParseException exception)
            {
                component_box_tree.Text = "";
                component_console.Text = "";
                LogError("Parse error", exception.Message);
                return;
            }

            StringWriter output = new StringWriter();
            try
            {
                Interpreter interpreter = new Interpreter(output);
                interpreter.Execute(program);
            }
            catch (RuntimeException exception)
            {
                component_console.Text = output.ToString();
                LogError("Runtime error", exception.Message);
                return;
            }

            component_console.Text = output.ToString();
            LogError("OK", parsedNoError);
        }
    }
}
