using System.Windows.Forms;

namespace TempOverlay.Tests;

public class DiagnosticsFormTests
{
    [Fact]
    public void Diagnostics_form_shows_snapshot_details()
    {
        RunOnStaThread(() =>
        {
            var snapshot = new DiagnosticsSnapshot(
                AppVersion: "1.2.3",
                SettingsPath: "settings.json",
                LogPath: "app.log",
                PawnIoDetected: true,
                HardwareLines: ["CPU: Package = 75 C", "GPU: Core = 62 C"]);

            using var form = new DiagnosticsForm(snapshot);

            var text = FindControls<TextBox>(form).Single().Text;

            Assert.Contains("1.2.3", text);
            Assert.Contains("settings.json", text);
            Assert.Contains("PawnIO: detected", text);
            Assert.Contains("CPU: Package = 75 C", text);
        });
    }

    [Fact]
    public void Diagnostics_form_exposes_pawnio_update_check_controls()
    {
        RunOnStaThread(() =>
        {
            using var form = CreateFormWithChecker("2.2.0", _ => Task.FromResult("2.2.0"));

            var button = FindButton(form, "Check for update");
            Assert.NotNull(button);
            Assert.Equal("CheckPawnIoUpdateButton", button!.Name);

            var status = FindControls<LinkLabel>(form).Single();
            Assert.Equal("PawnIoUpdateStatus", status.Name);
            Assert.Contains("2.2.0", status.Text);
        });
    }

    private static DiagnosticsForm CreateFormWithChecker(
        string pinnedTag,
        Func<CancellationToken, Task<string>> fetchLatestTagAsync)
    {
        var snapshot = new DiagnosticsSnapshot(
            AppVersion: "0.0",
            SettingsPath: "s.json",
            LogPath: "a.log",
            PawnIoDetected: true,
            HardwareLines: []);
        var checker = new PawnIoVersionChecker(pinnedTag, fetchLatestTagAsync);
        return new DiagnosticsForm(snapshot, checker);
    }

    private static Button? FindButton(Control root, string text)
    {
        foreach (Control control in root.Controls)
        {
            if (control is Button button && button.Text == text)
                return button;

            var match = FindButton(control, text);
            if (match != null)
                return match;
        }

        return null;
    }

    private static IEnumerable<T> FindControls<T>(Control root) where T : Control
    {
        foreach (Control control in root.Controls)
        {
            if (control is T match)
                yield return match;

            foreach (var childMatch in FindControls<T>(control))
                yield return childMatch;
        }
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { exception = ex; }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception != null)
            throw exception;
    }
}
