namespace TrayTemps;

internal sealed class DiagnosticsForm : Form
{
    private readonly Font _font = AppFonts.UiText(9.25f);

    internal DiagnosticsForm(DiagnosticsSnapshot snapshot)
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = _font;
        Text = "TrayTemps Diagnostics";
        Icon = AppIcon.Create();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 420);
        BackColor = SettingsLayout.Background;

        var output = new TextBox
        {
            Bounds = new Rectangle(16, 16, 488, 344),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = SettingsLayout.Input,
            ForeColor = SettingsLayout.Text,
            Font = _font,
            Text = Format(snapshot),
        };

        var close = new Button
        {
            Text = "Close",
            Bounds = new Rectangle(392, 374, 112, 32),
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            BackColor = SettingsLayout.Accent,
            Cursor = Cursors.Hand,
        };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Close();

        Controls.AddRange([output, close]);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _font.Dispose();

        base.Dispose(disposing);
    }

    private static string Format(DiagnosticsSnapshot snapshot)
    {
        var lines = new List<string>
        {
            $"Version: {snapshot.AppVersion}",
            $"PawnIO: {(snapshot.PawnIoDetected ? "detected" : "not detected")}",
            $"Settings: {snapshot.SettingsPath}",
            $"Log: {snapshot.LogPath}",
            "",
            "Hardware sensors:",
        };
        lines.AddRange(snapshot.HardwareLines);
        return string.Join(Environment.NewLine, lines);
    }
}
