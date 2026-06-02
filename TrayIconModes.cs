namespace TempOverlay;

internal static class TrayIconModes
{
    internal const string CpuAndGpu = "CpuAndGpu";
    internal const string Hottest = "Hottest";
    internal const string CpuOnly = "CpuOnly";
    internal const string GpuOnly = "GpuOnly";

    internal static readonly string[] All = [CpuAndGpu, Hottest, CpuOnly, GpuOnly];

    internal static string Normalize(string? mode) =>
        All.Contains(mode, StringComparer.OrdinalIgnoreCase)
            ? All.First(value => string.Equals(value, mode, StringComparison.OrdinalIgnoreCase))
            : CpuAndGpu;

    internal static string ToDisplayName(string mode) =>
        Normalize(mode) switch
        {
            Hottest => "Hottest temperature",
            CpuOnly => "CPU only",
            GpuOnly => "GPU only",
            _ => "CPU and GPU",
        };

    internal static string FromDisplayName(string? displayName) =>
        displayName switch
        {
            "Hottest temperature" => Hottest,
            "CPU only" => CpuOnly,
            "GPU only" => GpuOnly,
            _ => CpuAndGpu,
        };
}
