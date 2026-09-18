namespace TrayTemps;

internal sealed record DiagnosticsSnapshot(
    string AppVersion,
    string SettingsPath,
    string LogPath,
    bool PawnIoDetected,
    float? CpuTempC,
    float? GpuTempC,
    float? CpuLoadPercent,
    float? GpuLoadPercent,
    float? CpuPowerWatts,
    float? GpuPowerWatts,
    float? MemoryUsedGb,
    float? MemoryTotalGb,
    IReadOnlyList<string> HardwareLines);
