namespace TempOverlay.Tests;

public class TrayIconPresentationTests
{
    [Fact]
    public void Hottest_mode_uses_the_higher_available_temperature()
    {
        var settings = new AppSettings
        {
            TrayIconMode = TrayIconModes.Hottest,
            WarningTemperatureC = 75,
            DangerTemperatureC = 90,
        };

        var presentation = TrayIconPresentation.Resolve(settings, cpu: 60, gpu: 82);

        Assert.True(presentation.Primary.Visible);
        Assert.False(presentation.Secondary.Visible);
        Assert.Equal("82", presentation.Primary.Value);
        Assert.Contains("GPU", presentation.Primary.Tooltip);
    }

    [Fact]
    public void Two_icon_mode_shows_cpu_and_gpu_slots()
    {
        var settings = new AppSettings { TrayIconMode = TrayIconModes.CpuAndGpu };

        var presentation = TrayIconPresentation.Resolve(settings, cpu: 61, gpu: 72);

        Assert.True(presentation.Primary.Visible);
        Assert.True(presentation.Secondary.Visible);
        Assert.Equal("61", presentation.Primary.Value);
        Assert.Equal("72", presentation.Secondary.Value);
    }
}
