namespace TempOverlay.Tests;

public class AppSettingsTests
{
    [Fact]
    public void Defaults_use_requested_temperature_thresholds()
    {
        var settings = new AppSettings();

        Assert.Equal(75, settings.GetWarningTemperatureC());
        Assert.Equal(90, settings.GetDangerTemperatureC());
    }

    [Fact]
    public void Defaults_use_two_icon_tray_mode()
    {
        var settings = new AppSettings();

        Assert.Equal(TrayIconModes.CpuAndGpu, settings.GetTrayIconMode());
    }

    [Fact]
    public void Invalid_tray_icon_mode_falls_back_to_two_icons()
    {
        var settings = new AppSettings { TrayIconMode = "nope" };

        Assert.Equal(TrayIconModes.CpuAndGpu, settings.GetTrayIconMode());
    }
}
