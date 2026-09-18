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
                CpuTempC: 75f,
                GpuTempC: 62f,
                CpuLoadPercent: 42f,
                GpuLoadPercent: 15f,
                CpuPowerWatts: 35.2f,
                GpuPowerWatts: 12.1f,
                MemoryUsedGb: 12.3f,
                MemoryTotalGb: 32f,
                HardwareLines: ["CPU: Package = 75 C", "GPU: Core = 62 C"]);

            using var form = new DiagnosticsForm(snapshot, refreshAsync: () => Task.FromResult<DiagnosticsSnapshot?>(null));

            var textBoxes = FindControls<TextBox>(form).ToList();
            var informationText = textBoxes.Single(tb => tb.Name == "InformationTextBox").Text;
            var sensorsText = textBoxes.Single(tb => tb.Name == "SensorsTextBox").Text;

            Assert.Contains("1.2.3", informationText);
            Assert.Contains("settings.json", informationText);
            Assert.Contains("PawnIO: detected", informationText);
            Assert.Contains("CPU Usage: 42 %", informationText);
            Assert.Contains("CPU Power: 35.2 W", informationText);
            Assert.Contains("RAM: 12.3 / 32.0 GB (38%)", informationText);
            Assert.Contains("CPU: Package = 75 C", sensorsText);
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
