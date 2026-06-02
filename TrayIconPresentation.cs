namespace TempOverlay;

internal sealed record TrayIconSlot(bool Visible, string Value, Color Color, string Tooltip);

internal sealed record TrayIconPresentation(TrayIconSlot Primary, TrayIconSlot Secondary)
{
    private static readonly TrayIconSlot Hidden = new(false, "--", Color.Transparent, "");

    internal static TrayIconPresentation Resolve(AppSettings settings, float? cpu, float? gpu)
    {
        var warningColor = settings.GetWarningColor();
        var dangerColor = settings.GetDangerColor();
        var warning = settings.GetWarningTemperatureC();
        var danger = settings.GetDangerTemperatureC();

        var cpuSlot = CreateSlot(
            visible: true,
            label: "CPU",
            value: cpu,
            color: TemperatureColorScale.Resolve(settings.GetCpuColor(), cpu, warningColor, dangerColor, warning, danger));
        var gpuSlot = CreateSlot(
            visible: true,
            label: "GPU",
            value: gpu,
            color: TemperatureColorScale.Resolve(settings.GetGpuColor(), gpu, warningColor, dangerColor, warning, danger));

        return settings.GetTrayIconMode() switch
        {
            TrayIconModes.Hottest => new TrayIconPresentation(SelectHottest(cpuSlot, cpu, gpuSlot, gpu), Hidden),
            TrayIconModes.CpuOnly => new TrayIconPresentation(cpuSlot, Hidden),
            TrayIconModes.GpuOnly => new TrayIconPresentation(gpuSlot, Hidden),
            _ => new TrayIconPresentation(
                cpuSlot with { Tooltip = CombinedTooltip(cpuSlot, gpuSlot) },
                gpuSlot with { Tooltip = CombinedTooltip(cpuSlot, gpuSlot) }),
        };
    }

    private static TrayIconSlot CreateSlot(bool visible, string label, float? value, Color color)
    {
        var text = value.HasValue ? $"{value.Value:F0}" : "--";
        return new TrayIconSlot(visible, text, color, $"{label} {text} C");
    }

    private static TrayIconSlot SelectHottest(TrayIconSlot cpuSlot, float? cpu, TrayIconSlot gpuSlot, float? gpu)
    {
        if (!cpu.HasValue && gpu.HasValue)
            return gpuSlot;

        if (!gpu.HasValue && cpu.HasValue)
            return cpuSlot;

        if (cpu.HasValue && gpu.HasValue && gpu.Value > cpu.Value)
            return gpuSlot;

        return cpuSlot with { Tooltip = cpu.HasValue ? cpuSlot.Tooltip : "No readable temperature" };
    }

    private static string CombinedTooltip(TrayIconSlot cpuSlot, TrayIconSlot gpuSlot) =>
        $"CPU {cpuSlot.Value} C  |  GPU {gpuSlot.Value} C";
}
