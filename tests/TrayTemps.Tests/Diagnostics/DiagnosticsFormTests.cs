using System.Windows.Forms;

namespace TrayTemps.Tests;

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
