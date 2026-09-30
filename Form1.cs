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

            component_console.Text = source;
        }
    }
}
