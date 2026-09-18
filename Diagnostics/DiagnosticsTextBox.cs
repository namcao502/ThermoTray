using System.Runtime.InteropServices;

namespace TrayTemps;

// A read-only TextBox that suppresses the blinking text caret. ReadOnly only blocks
// edits -- the underlying Win32 edit control still creates and shows a caret on focus,
// which looks like an invitation to type in a box that only supports select/copy.
internal sealed class DiagnosticsTextBox : TextBox
{
    private const int WmSetFocus = 0x0007;

    [DllImport("user32.dll")]
    private static extern bool HideCaret(IntPtr hWnd);

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WmSetFocus)
            HideCaret(Handle);
    }
}
