using System.Diagnostics;

namespace TempOverlay;

internal sealed class DiagnosticsForm : Form
{
    private static readonly Color CBg = Color.FromArgb(18, 18, 18);
    private static readonly Color CText = Color.FromArgb(232, 232, 232);
    private static readonly Color CInput = Color.FromArgb(32, 32, 32);
    private static readonly Color CAccent = Color.FromArgb(0, 120, 255);

    private readonly Font _font = AppFonts.UiText(9.25f);
    private readonly PawnIoVersionChecker _versionChecker;
    private readonly Button _checkButton;
    private readonly LinkLabel _updateStatus;

    internal DiagnosticsForm(DiagnosticsSnapshot snapshot)
        : this(snapshot, new PawnIoVersionChecker())
    {
    }

    internal DiagnosticsForm(DiagnosticsSnapshot snapshot, PawnIoVersionChecker versionChecker)
    {
        _versionChecker = versionChecker;

        AutoScaleMode = AutoScaleMode.Dpi;
        Font = _font;
        Text = "TempOverlay Diagnostics";
        Icon = AppIcon.Create();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 420);
        BackColor = CBg;

        var output = new TextBox
        {
            Bounds = new Rectangle(16, 16, 488, 304),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = CInput,
            ForeColor = CText,
            Font = _font,
            Text = Format(snapshot),
        };

        _checkButton = new Button
        {
            Name = "CheckPawnIoUpdateButton",
            Text = "Check for update",
            Bounds = new Rectangle(16, 332, 144, 30),
            FlatStyle = FlatStyle.Flat,
            ForeColor = CText,
            BackColor = CInput,
            Cursor = Cursors.Hand,
            UseCompatibleTextRendering = false,
        };
        _checkButton.FlatAppearance.BorderColor = SettingsLayout.Border;
        _checkButton.FlatAppearance.BorderSize = 1;
        _checkButton.FlatAppearance.MouseOverBackColor = SettingsLayout.InputHover;
        _checkButton.Click += async (_, _) => await RunCheckAsync();

        _updateStatus = new LinkLabel
        {
            Name = "PawnIoUpdateStatus",
            Bounds = new Rectangle(172, 332, 332, 30),
            Text = $"Pinned: {_versionChecker.PinnedTag}",
            ForeColor = SettingsLayout.Muted,
            LinkColor = CAccent,
            ActiveLinkColor = CAccent,
            VisitedLinkColor = CAccent,
            BackColor = CBg,
            Font = _font,
            TextAlign = ContentAlignment.MiddleLeft,
            LinkArea = new LinkArea(0, 0),
            UseCompatibleTextRendering = false,
            AutoEllipsis = true,
        };
        _updateStatus.LinkClicked += UpdateStatus_LinkClicked;

        var close = new Button
        {
            Text = "Close",
            Bounds = new Rectangle(392, 374, 112, 32),
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            BackColor = CAccent,
            Cursor = Cursors.Hand,
        };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Close();

        Controls.AddRange([output, _checkButton, _updateStatus, close]);
    }

    private async Task RunCheckAsync()
    {
        _checkButton.Enabled = false;
        var originalText = _checkButton.Text;
        _checkButton.Text = "Checking...";
        _updateStatus.Links.Clear();
        _updateStatus.LinkArea = new LinkArea(0, 0);
        _updateStatus.Text = "Contacting github.com...";
        _updateStatus.ForeColor = SettingsLayout.Muted;

        var result = await _versionChecker.CheckAsync();

        if (IsDisposed) return;

        switch (result)
        {
            case PawnIoCheckResult.UpToDate up:
                _updateStatus.Text = $"Up to date ({up.Tag})";
                _updateStatus.ForeColor = CText;
                break;
            case PawnIoCheckResult.NewerAvailable newer:
                const string linkText = "open release page";
                var text = $"{newer.LatestTag} available - {linkText}";
                _updateStatus.Text = text;
                var linkStart = text.IndexOf(linkText, StringComparison.Ordinal);
                if (linkStart >= 0)
                    _updateStatus.Links.Add(linkStart, linkText.Length, newer.ReleaseUrl);
                _updateStatus.ForeColor = CText;
                break;
            case PawnIoCheckResult.Failed failed:
                _updateStatus.Text = $"Check failed: {failed.Message}";
                _updateStatus.ForeColor = SettingsLayout.Error;
                break;
        }

        _checkButton.Enabled = true;
        _checkButton.Text = originalText;
    }

    private static void UpdateStatus_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        if (e.Link?.LinkData is not string url || string.IsNullOrWhiteSpace(url))
            return;

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Failed to open release page: {ex.Message}");
        }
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
