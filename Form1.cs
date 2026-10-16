using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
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

        // Set while a SCAN is waiting for the user to press Enter; null otherwise.
        private TaskCompletionSource<string> _pendingScan;

        // Called by the interpreter on its worker thread. Shows what has been printed
        // so far (so a PRINT prompt is visible), enables the input box, then blocks
        // that thread until component_scan_text_KeyDown hands over the line.
        private string ReadScanInput(StringWriter output)
        {
            TaskCompletionSource<string> pending = new TaskCompletionSource<string>();
            Invoke((Action)(() =>
            {
                component_console.Text = output.ToString();
                _pendingScan = pending;
                component_scan_text.Enabled = true;
                component_scan_text.Focus();
            }));
            return pending.Task.Result;
        }

        private void component_scan_text_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter || _pendingScan == null)
            {
                return;
            }
            e.SuppressKeyPress = true; // no "ding" on Enter in a single-line TextBox

            TaskCompletionSource<string> pending = _pendingScan;
            _pendingScan = null;
            string input = component_scan_text.Text;
            component_scan_text.Clear();
            component_scan_text.Enabled = false;
            pending.SetResult(input);
        }

        private async void component_button_RUN_Click(object sender, EventArgs e)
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

            // The interpreter runs off the UI thread so a SCAN can wait for input
            // while the window stays responsive. RUN is disabled until it finishes.
            // The runtime error is caught inside the worker and handed back as a value:
            // if it were thrown out of Task.Run, the Visual Studio debugger would stop
            // on it as "user-unhandled" instead of letting it reach the error log.
            StringWriter output = new StringWriter();
            component_button_RUN.Enabled = false;
            Interpreter interpreter = new Interpreter(output, () => ReadScanInput(output));
            RuntimeException runtimeError = await Task.Run(() =>
            {
                try
                {
                    interpreter.Execute(program);
                    return null;
                }
                catch (RuntimeException exception)
                {
                    return exception;
                }
            });
            component_button_RUN.Enabled = true;

            component_console.Text = output.ToString();
            if (runtimeError != null)
            {
                LogError("Runtime error", runtimeError.Message);
                return;
            }

            LogError("OK", parsedNoError);
        }
    }
}
