using System;
using System.Windows.Forms;

namespace LEXOR
{
    // Fixes pasting into the code editor. A multiline TextBox is a Win32 EDIT
    // control, which only breaks a line on "\r\n". Code copied from an editor, a
    // browser or the spec PDF usually uses bare "\n" (or "\r"), so a pasted block
    // collapsed into one line and its indentation ran together.
    //
    // This listens to the TextBox's window messages and catches every paste
    // (Ctrl+V, Shift+Insert, right-click Paste — they all arrive as WM_PASTE),
    // then inserts the text with every line ending turned into "\r\n". Tabs are
    // kept as they are.
    //
    // It is a NativeWindow attached from Form1.cs instead of a TextBox subclass
    // on purpose: the WinForms designer then only sees a plain TextBox in
    // Form1.Designer.cs and never has to load a custom control type.
    public class CodeEditorPasteHandler : NativeWindow
    {
        private const int WM_PASTE = 0x0302;

        private readonly TextBox _editor;

        public CodeEditorPasteHandler(TextBox editor)
        {
            _editor = editor;
            // The window handle can be created late or re-created, so follow it.
            _editor.HandleCreated += OnHandleCreated;
            _editor.HandleDestroyed += OnHandleDestroyed;
            if (_editor.IsHandleCreated)
            {
                AssignHandle(_editor.Handle);
            }
        }

        private void OnHandleCreated(object sender, EventArgs e)
        {
            AssignHandle(_editor.Handle);
        }

        private void OnHandleDestroyed(object sender, EventArgs e)
        {
            ReleaseHandle();
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WM_PASTE && !_editor.ReadOnly && Clipboard.ContainsText())
            {
                // SelectedText replaces the selection (or inserts at the caret)
                // and keeps the paste undoable with Ctrl+Z.
                _editor.SelectedText = NormalizeLineEndings(Clipboard.GetText());
                return;
            }
            base.WndProc(ref message);
        }

        private static string NormalizeLineEndings(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        }
    }
}
