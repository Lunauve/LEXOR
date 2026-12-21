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
        private readonly CodeEditorPasteHandler _codeEditorPasteHandler;

        public Form1()
        {
            InitializeComponent();

            //keep line breaks and tabs when code is pasted into the editor
            _codeEditorPasteHandler = new CodeEditorPasteHandler(component_code_editor);

            //AST for debugging
            component_box_tree.Font = new Font("Consolas", 9.75F);
            component_box_tree.WordWrap = false;
            component_error_log.ForeColor = Color.White;
            component_error_log.FullRowSelect = true;
            int typeWidth = TextRenderer.MeasureText("Runtime error", component_error_log.Font).Width + 16;
            component_error_log.Columns.Add("Type", typeWidth);
            component_error_log.Columns.Add("Message", component_error_log.ClientSize.Width - typeWidth);
        }

        private void LogError(string type, string message)
        {
            ListViewItem row = new ListViewItem(type);
            row.SubItems.Add(message);
            component_error_log.Items.Add(row);
        }

        private TaskCompletionSource<string> _pendingScan;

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
            e.SuppressKeyPress = true;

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
                component_box_tree.Text = AstPrinter.Print(program);
            }
            catch (ParseException exception)
            {
                component_box_tree.Text = "";
                component_console.Text = "";
                LogError("Parse error", exception.Message);
                return;
            }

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
