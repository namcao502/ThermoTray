namespace TempOverlay;

internal sealed record DiagnosticsSnapshot(
    string AppVersion,
    string SettingsPath,
    string LogPath,
    bool PawnIoDetected,
    IReadOnlyList<string> HardwareLines);
