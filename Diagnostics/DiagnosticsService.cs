using System.Reflection;
using LibreHardwareMonitor.Hardware;

namespace TrayTemps;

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
            CpuTempC: readings.Cpu,
            GpuTempC: readings.Gpu,
            CpuLoadPercent: readings.CpuLoadPercent,
            GpuLoadPercent: readings.GpuLoadPercent,
            CpuPowerWatts: readings.CpuPowerWatts,
            GpuPowerWatts: readings.GpuPowerWatts,
            MemoryUsedGb: readings.MemoryUsedGb,
            MemoryTotalGb: readings.MemoryTotalGb,
            HardwareLines: readings.HardwareLines.Count > 0 ? readings.HardwareLines : ["No readable temperature sensors."]);
    }
}
