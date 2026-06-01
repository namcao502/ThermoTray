namespace TempOverlay;

public static class TemperatureColorScale
{
    public static Color Resolve(
        Color baseColor,
        float? temperatureC,
        Color warningColor,
        Color dangerColor,
        float warningThresholdC,
        float dangerThresholdC)
    {
        if (dangerThresholdC <= warningThresholdC)
            dangerThresholdC = warningThresholdC + 1f;

        if (!temperatureC.HasValue || temperatureC.Value <= warningThresholdC)
            return baseColor;

        if (temperatureC.Value >= dangerThresholdC)
            return dangerColor;

        float t = (temperatureC.Value - warningThresholdC) / (dangerThresholdC - warningThresholdC);
        return Lerp(baseColor, warningColor, t);
    }

    private static Color Lerp(Color a, Color b, float t) =>
        Color.FromArgb(
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
}
