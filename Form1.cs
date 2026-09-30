using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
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
        }

        private void component_button_RUN_Click(object sender, EventArgs e)
        {
            string source = component_code_editor.Text;

            // Stage 1 of the pipeline: tokenize the editor's contents. For now the
            // RUN button just DUMPS the token stream into the console pane, using
            // Token's compact ToString override so each token reads as one row.
            // (The parser and evaluator will replace this once they exist.)
            Lexer lexer = new Lexer(source);
            List<Token> tokens = lexer.ScanTokens();

            StringBuilder output = new StringBuilder();
            foreach (Token token in tokens)
            {
                output.AppendLine(token.ToString());
            }

            component_console.Text = output.ToString();
        }
    }
}
