namespace LEXOR
{
    partial class 
        Form1
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Form1));
            this.component_code_editor = new System.Windows.Forms.TextBox();
            this.component_console = new System.Windows.Forms.RichTextBox();
            this.component_error_log = new System.Windows.Forms.ListView();
            this.component_scan_text = new System.Windows.Forms.TextBox();
            this.component_button_RUN = new System.Windows.Forms.Button();
            this.component_box_tree = new System.Windows.Forms.RichTextBox();
            this.SuspendLayout();
            // 
            // component_code_editor
            // 
            this.component_code_editor.AcceptsReturn = true;
            this.component_code_editor.AcceptsTab = true;
            this.component_code_editor.Font = new System.Drawing.Font("Microsoft Sans Serif", 14.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.component_code_editor.Location = new System.Drawing.Point(17, 19);
            this.component_code_editor.Multiline = true;
            this.component_code_editor.Name = "component_code_editor";
            this.component_code_editor.ScrollBars = System.Windows.Forms.ScrollBars.Both;
            this.component_code_editor.Size = new System.Drawing.Size(394, 530);
            this.component_code_editor.TabIndex = 0;
            this.component_code_editor.WordWrap = false;
            // 
            // component_console
            // 
            this.component_console.BackColor = System.Drawing.SystemColors.WindowText;
            this.component_console.Font = new System.Drawing.Font("Microsoft Sans Serif", 14.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.component_console.ForeColor = System.Drawing.Color.White;
            this.component_console.Location = new System.Drawing.Point(423, 20);
            this.component_console.Name = "component_console";
            this.component_console.ReadOnly = true;
            this.component_console.Size = new System.Drawing.Size(898, 207);
            this.component_console.TabIndex = 1;
            this.component_console.Text = "";
            // 
            // component_error_log
            // 
            this.component_error_log.BackColor = System.Drawing.SystemColors.WindowText;
            this.component_error_log.Font = new System.Drawing.Font("Microsoft Sans Serif", 14.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.component_error_log.HideSelection = false;
            this.component_error_log.Location = new System.Drawing.Point(423, 268);
            this.component_error_log.Name = "component_error_log";
            this.component_error_log.Size = new System.Drawing.Size(898, 310);
            this.component_error_log.TabIndex = 2;
            this.component_error_log.UseCompatibleStateImageBehavior = false;
            this.component_error_log.View = System.Windows.Forms.View.Details;
            // 
            // component_scan_text
            // 
            this.component_scan_text.Enabled = false;
            this.component_scan_text.Font = new System.Drawing.Font("Microsoft Sans Serif", 14.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.component_scan_text.Location = new System.Drawing.Point(423, 233);
            this.component_scan_text.Name = "component_scan_text";
            this.component_scan_text.Size = new System.Drawing.Size(898, 29);
            this.component_scan_text.TabIndex = 3;
            this.component_scan_text.KeyDown += new System.Windows.Forms.KeyEventHandler(this.component_scan_text_KeyDown);
            // 
            // component_button_RUN
            // 
            this.component_button_RUN.Location = new System.Drawing.Point(336, 555);
            this.component_button_RUN.Name = "component_button_RUN";
            this.component_button_RUN.Size = new System.Drawing.Size(75, 23);
            this.component_button_RUN.TabIndex = 4;
            this.component_button_RUN.Text = "RUN";
            this.component_button_RUN.UseVisualStyleBackColor = true;
            this.component_button_RUN.Click += new System.EventHandler(this.component_button_RUN_Click);
            // 
            // component_box_tree
            // 
            this.component_box_tree.BackColor = System.Drawing.SystemColors.WindowText;
            this.component_box_tree.ForeColor = System.Drawing.Color.White;
            this.component_box_tree.Location = new System.Drawing.Point(17, 584);
            this.component_box_tree.Name = "component_box_tree";
            this.component_box_tree.ReadOnly = true;
            this.component_box_tree.Size = new System.Drawing.Size(880, 319);
            this.component_box_tree.TabIndex = 5;
            this.component_box_tree.Text = "";
            this.component_box_tree.Visible = false;
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1333, 583);
            this.Controls.Add(this.component_box_tree);
            this.Controls.Add(this.component_button_RUN);
            this.Controls.Add(this.component_error_log);
            this.Controls.Add(this.component_console);
            this.Controls.Add(this.component_code_editor);
            this.Controls.Add(this.component_scan_text);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Name = "Form1";
            this.Text = "LEXOR Interpreter - TAN";
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.TextBox component_code_editor;
        private System.Windows.Forms.RichTextBox component_console;
        private System.Windows.Forms.ListView component_error_log;
        private System.Windows.Forms.TextBox component_scan_text;
        private System.Windows.Forms.Button component_button_RUN;
        private System.Windows.Forms.RichTextBox component_box_tree;
    }
}

