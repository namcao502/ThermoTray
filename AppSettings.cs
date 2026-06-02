using System.Text.Json;

namespace TempOverlay;

public class AppSettings
{
    public const string DefaultCpuColor = "#0071C5";
    public const string DefaultGpuColor = "#76B900";
    public const string DefaultWarningColor = "#FF8C00";
    public const string DefaultDangerColor = "#FF2828";
    public const int DefaultWarningTemperatureC = 75;
    public const int DefaultDangerTemperatureC = 90;

    public string CpuColor { get; set; } = DefaultCpuColor;
    public string GpuColor { get; set; } = DefaultGpuColor;
    public string WarningColor { get; set; } = DefaultWarningColor;
    public string DangerColor { get; set; } = DefaultDangerColor;
    public int WarningTemperatureC { get; set; } = DefaultWarningTemperatureC;
    public int DangerTemperatureC { get; set; } = DefaultDangerTemperatureC;
    public string TrayIconMode { get; set; } = TrayIconModes.CpuAndGpu;
    public bool? StartWithWindows { get; set; } = null;

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsPath))
            {
                var json = File.ReadAllText(AppPaths.SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error($"AppSettings.Load failed: {ex.Message}");
        }
        return new AppSettings();
    }

    public void Save()
    {
        var dir = Path.GetDirectoryName(AppPaths.SettingsPath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(AppPaths.SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        AppLogger.Info("Settings saved.");
    }

    public Color GetCpuColor() => ParseColor(CpuColor, Color.FromArgb(0, 113, 197));
    public Color GetGpuColor() => ParseColor(GpuColor, Color.FromArgb(118, 185, 0));
    public Color GetWarningColor() => ParseColor(WarningColor, Color.FromArgb(255, 140, 0));
    public Color GetDangerColor() => ParseColor(DangerColor, Color.FromArgb(255, 40, 40));
    public int GetWarningTemperatureC() => Math.Clamp(WarningTemperatureC, 0, 149);
    public int GetDangerTemperatureC() => Math.Clamp(DangerTemperatureC, GetWarningTemperatureC() + 1, 150);
    public string GetTrayIconMode() => TrayIconModes.Normalize(TrayIconMode);

    public void ResetColors()
    {
        CpuColor = DefaultCpuColor;
        GpuColor = DefaultGpuColor;
        WarningColor = DefaultWarningColor;
        DangerColor = DefaultDangerColor;
    }

    public void ResetTemperatures()
    {
        WarningTemperatureC = DefaultWarningTemperatureC;
        DangerTemperatureC = DefaultDangerTemperatureC;
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try { return ColorTranslator.FromHtml(hex); }
        catch { return fallback; }
    }
}
