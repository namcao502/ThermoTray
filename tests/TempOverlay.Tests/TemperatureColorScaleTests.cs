using System.Drawing;

namespace TempOverlay.Tests;

public class TemperatureColorScaleTests
{
    [Fact]
    public void Resolve_returns_base_color_when_temperature_is_missing_or_below_warning()
    {
        var baseColor = Color.FromArgb(10, 20, 30);
        var warningColor = Color.FromArgb(200, 120, 0);
        var dangerColor = Color.FromArgb(255, 0, 0);

        AssertColor(baseColor, TemperatureColorScale.Resolve(baseColor, null, warningColor, dangerColor, 60, 80));
        AssertColor(baseColor, TemperatureColorScale.Resolve(baseColor, 59.9f, warningColor, dangerColor, 60, 80));
        AssertColor(baseColor, TemperatureColorScale.Resolve(baseColor, 60f, warningColor, dangerColor, 60, 80));
    }

    [Fact]
    public void Resolve_blends_from_base_to_warning_between_warning_and_danger()
    {
        var baseColor = Color.FromArgb(0, 0, 0);
        var warningColor = Color.FromArgb(100, 50, 200);
        var dangerColor = Color.FromArgb(255, 0, 0);

        var result = TemperatureColorScale.Resolve(baseColor, 70f, warningColor, dangerColor, 60, 80);

        AssertColor(Color.FromArgb(50, 25, 100), result);
    }

    [Fact]
    public void Resolve_returns_danger_color_at_and_above_danger()
    {
        var baseColor = Color.FromArgb(0, 0, 0);
        var warningColor = Color.FromArgb(100, 50, 200);
        var dangerColor = Color.FromArgb(255, 40, 40);

        AssertColor(dangerColor, TemperatureColorScale.Resolve(baseColor, 80f, warningColor, dangerColor, 60, 80));
        AssertColor(dangerColor, TemperatureColorScale.Resolve(baseColor, 100f, warningColor, dangerColor, 60, 80));
    }

    private static void AssertColor(Color expected, Color actual) =>
        Assert.Equal(expected.ToArgb(), actual.ToArgb());
}
