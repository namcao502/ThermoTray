using System.Diagnostics;
using LibreHardwareMonitor.Hardware;

namespace TempOverlay;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        using (var mutex = new Mutex(true, "Global\\TempOverlay_SingleInstance", out bool createdNew))
        {
            if (!createdNew) return;

            AppLogger.Info("TempOverlay started.");
            RunWithDriverCheck();
        }
    }

    private static void RunWithDriverCheck()
    {
        while (true)
        {
            var computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
            computer.Open();

            if (IsDriverInstalled(computer))
            {
                AppLogger.Info("PawnIO driver detected; starting tray app.");
                Application.Run(new TrayApp(computer));
                return;
            }

            AppLogger.Info("PawnIO driver not detected.");
            computer.Close();

            var pawnIoInstaller = new PawnIoInstaller();
            var dialogResult = DriverMissingDialog.Show(
                installPawnIo: () => pawnIoInstaller.InstallAsync(),
                openFallbackPage: OpenPawnioDownloadPage);

            if (dialogResult != DriverMissingDialogResult.Recheck)
                return;

            AppLogger.Info("Rechecking PawnIO driver after installer.");
        }
    }

    private static bool IsDriverInstalled(Computer computer)
    {
        try
        {
            foreach (var hw in computer.Hardware)
            {
                hw.Update();
                foreach (var s in hw.Sensors)
                    if (s.SensorType == SensorType.Temperature && s.Value.HasValue)
                        return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    private static void OpenPawnioDownloadPage()
    {
        Process.Start(new ProcessStartInfo(PawnIoInstaller.FallbackUrl) { UseShellExecute = true });
    }

}
