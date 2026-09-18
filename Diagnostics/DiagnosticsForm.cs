using System.Runtime.InteropServices;

namespace TrayTemps;

internal sealed class DiagnosticsForm : Form
{
    private const int RefreshIntervalMs = 1000;
    private const int EmGetFirstVisibleLine = 0x00CE;
    private const int EmLineScroll = 0x00B6;
    private const int ContentMargin = 16;
    private const int CardGap = 12;
    private const int CardHeaderHeight = 28;
    private const int InformationCardHeight = 236;
    private const int CloseButtonHeight = 32;

    private readonly Font _font = AppFonts.UiText(9.25f);
    private readonly Font _labelFont;
    private readonly Func<Task<DiagnosticsSnapshot?>> _refreshAsync;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly TextBox _informationBox;
    private readonly TextBox _sensorsBox;
    private bool _refreshInFlight;
    private string _lastInformationText;
    private string _lastSensorsText;

    internal DiagnosticsForm(DiagnosticsSnapshot snapshot, Func<Task<DiagnosticsSnapshot?>> refreshAsync)
    {
        _refreshAsync = refreshAsync;
        _labelFont = new Font(_font, FontStyle.Bold);

        AutoScaleMode = AutoScaleMode.Dpi;
        Font = _font;
        Text = "TrayTemps Diagnostics";
        Icon = AppIcon.Create();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 560);
        BackColor = SettingsLayout.Background;

        _lastInformationText = FormatInformation(snapshot);
        _lastSensorsText = FormatSensors(snapshot);

        var contentWidth = ClientSize.Width - ContentMargin * 2;
        var contentBottom = ClientSize.Height - ContentMargin - CloseButtonHeight - CardGap;

        var informationBounds = new Rectangle(ContentMargin, ContentMargin, contentWidth, InformationCardHeight);
        var sensorsY = informationBounds.Bottom + CardGap;
        var sensorsBounds = new Rectangle(ContentMargin, sensorsY, contentWidth, contentBottom - sensorsY);

        var informationCard = BuildCard("Information", informationBounds, _lastInformationText, out _informationBox);
        var sensorsCard = BuildCard("Sensors", sensorsBounds, _lastSensorsText, out _sensorsBox);

        var close = SettingsLayout.MakePrimaryButton(
            "Close",
            _font,
            new Rectangle(ClientSize.Width - ContentMargin - 112, ClientSize.Height - ContentMargin - CloseButtonHeight, 112, CloseButtonHeight));
        close.Click += (_, _) => Close();

        Controls.AddRange([informationCard, sensorsCard, close]);

        _refreshTimer = new System.Windows.Forms.Timer { Interval = RefreshIntervalMs };
        _refreshTimer.Tick += OnRefreshTick;
        _refreshTimer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer.Tick -= OnRefreshTick;
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
            _labelFont.Dispose();
            _font.Dispose();
        }

        base.Dispose(disposing);
    }

    private DiagnosticsCard BuildCard(string title, Rectangle bounds, string text, out TextBox textBox)
    {
        var card = new DiagnosticsCard { Bounds = bounds };

        var label = new Label
        {
            Text = title.ToUpperInvariant(),
            AutoSize = true,
            Location = new Point(14, 10),
            Font = _labelFont,
            ForeColor = SettingsLayout.Muted,
            BackColor = Color.Transparent,
        };

        textBox = new DiagnosticsTextBox
        {
            Name = $"{title}TextBox",
            Bounds = new Rectangle(12, CardHeaderHeight, Math.Max(0, bounds.Width - 24), Math.Max(0, bounds.Height - CardHeaderHeight - 8)),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = SettingsLayout.Input,
            ForeColor = SettingsLayout.Text,
            Font = _font,
            Text = text,
        };
        SetWindowTheme(textBox.Handle, "DarkMode_Explorer", null);

        card.Controls.Add(label);
        card.Controls.Add(textBox);
        return card;
    }

    private async void OnRefreshTick(object? sender, EventArgs e)
    {
        if (_refreshInFlight) return;
        _refreshInFlight = true;
        try
        {
            var snapshot = await _refreshAsync();
            if (IsDisposed || snapshot == null) return;

            var informationText = FormatInformation(snapshot);
            if (informationText != _lastInformationText)
            {
                SetTextPreservingView(_informationBox, informationText);
                _lastInformationText = informationText;
            }

            var sensorsText = FormatSensors(snapshot);
            if (sensorsText != _lastSensorsText)
            {
                SetTextPreservingView(_sensorsBox, sensorsText);
                _lastSensorsText = sensorsText;
            }
        }
        finally
        {
            _refreshInFlight = false;
        }
    }

    // Reassigning TextBox.Text resets the caret to position 0 and the scrollbar to the
    // top, so a background refresh would yank a scrolled/read-only box back to the top
    // every second. Save the first visible line + caret position, swap the text, then
    // restore both so the refresh is invisible unless the content actually scrolled past.
    private static void SetTextPreservingView(TextBox box, string text)
    {
        var selectionStart = box.SelectionStart;
        var firstVisibleLine = (int)SendMessage(box.Handle, EmGetFirstVisibleLine, IntPtr.Zero, IntPtr.Zero);

        box.Text = text;

        box.SelectionStart = Math.Min(selectionStart, box.TextLength);
        box.SelectionLength = 0;

        var newFirstVisibleLine = (int)SendMessage(box.Handle, EmGetFirstVisibleLine, IntPtr.Zero, IntPtr.Zero);
        var lineDelta = firstVisibleLine - newFirstVisibleLine;
        if (lineDelta != 0)
            SendMessage(box.Handle, EmLineScroll, IntPtr.Zero, (IntPtr)lineDelta);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string? pszSubIdList);

    private static string FormatInformation(DiagnosticsSnapshot snapshot)
    {
        var lines = new List<string>
        {
            $"Version: {snapshot.AppVersion}",
            $"PawnIO: {(snapshot.PawnIoDetected ? "detected" : "not detected")}",
            $"Settings: {snapshot.SettingsPath}",
            $"Log: {snapshot.LogPath}",
            "",
            $"CPU Temp: {FormatTemp(snapshot.CpuTempC)}",
            $"CPU Usage: {FormatPercent(snapshot.CpuLoadPercent)}",
            $"CPU Power: {FormatWatts(snapshot.CpuPowerWatts)}",
            "",
            $"GPU Temp: {FormatTemp(snapshot.GpuTempC)}",
            $"GPU Usage: {FormatPercent(snapshot.GpuLoadPercent)}",
            $"GPU Power: {FormatWatts(snapshot.GpuPowerWatts)}",
            "",
            $"RAM: {FormatRam(snapshot.MemoryUsedGb, snapshot.MemoryTotalGb)}",
        };
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatSensors(DiagnosticsSnapshot snapshot)
    {
        var lines = new List<string> { "Hardware sensors:" };
        lines.AddRange(snapshot.HardwareLines);
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatTemp(float? value) => value.HasValue ? $"{value.Value:F1} C" : "--";

    private static string FormatPercent(float? value) => value.HasValue ? $"{value.Value:F0} %" : "--";

    private static string FormatWatts(float? value) => value.HasValue ? $"{value.Value:F1} W" : "--";

    private static string FormatRam(float? usedGb, float? totalGb) =>
        usedGb.HasValue && totalGb.HasValue && totalGb.Value > 0
            ? $"{usedGb.Value:F1} / {totalGb.Value:F1} GB ({usedGb.Value / totalGb.Value * 100:F0}%)"
            : "--";
}
