using System.Reflection;
using LibreHardwareMonitor.Hardware;

namespace TempOverlay;

internal static class DiagnosticsService
{
    internal static DiagnosticsSnapshot Capture(Computer computer)
    {
        var readings = HardwareTemperatureReader.Read(computer);
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";

        return new DiagnosticsSnapshot(
            AppVersion: version,
            SettingsPath: AppPaths.SettingsPath,
            LogPath: AppPaths.LogPath,
            PawnIoDetected: readings.Cpu.HasValue || readings.Gpu.HasValue || readings.HardwareLines.Count > 0,
            HardwareLines: readings.HardwareLines.Count > 0 ? readings.HardwareLines : ["No readable temperature sensors."]);
    }
}
