using LibreHardwareMonitor.Hardware;

namespace TempOverlay;

internal sealed record HardwareTemperatureReadings(
    float? Cpu,
    float? Gpu,
    IReadOnlyList<string> HardwareLines);

internal static class HardwareTemperatureReader
{
    internal static HardwareTemperatureReadings Read(Computer computer)
    {
        float? cpu = null;
        float? gpu = null;
        var lines = new List<string>();

        foreach (var hw in computer.Hardware)
        {
            hw.Update();
            foreach (var sub in hw.SubHardware)
                sub.Update();

            AppendSensorLines(hw, lines);

            if (hw.HardwareType == HardwareType.Cpu && cpu == null)
                cpu = ReadPackageTemp(hw) ?? ReadFirstTemp(hw) ?? ReadFirstTempDeep(hw);

            if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel && gpu == null)
                gpu = ReadFirstTemp(hw) ?? ReadFirstTempDeep(hw);
        }

        return new HardwareTemperatureReadings(cpu, gpu, lines);
    }

    private static void AppendSensorLines(IHardware hw, List<string> lines)
    {
        foreach (var sensor in hw.Sensors)
        {
            if (sensor.SensorType != SensorType.Temperature)
                continue;

            var value = sensor.Value.HasValue ? $"{sensor.Value.Value:F1} C" : "no value";
            lines.Add($"{hw.HardwareType}: {hw.Name} / {sensor.Name} = {value}");
        }

        foreach (var sub in hw.SubHardware)
            AppendSensorLines(sub, lines);
    }

    private static float? ReadPackageTemp(IHardware hw)
    {
        foreach (var s in hw.Sensors)
            if (s.SensorType == SensorType.Temperature &&
                s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) &&
                s.Value.HasValue)
                return s.Value;
        return null;
    }

    private static float? ReadFirstTemp(IHardware hw)
    {
        foreach (var s in hw.Sensors)
            if (s.SensorType == SensorType.Temperature && s.Value.HasValue)
                return s.Value;
        return null;
    }

    private static float? ReadFirstTempDeep(IHardware hw)
    {
        foreach (var sub in hw.SubHardware)
        {
            var t = ReadFirstTemp(sub);
            if (t.HasValue) return t;
        }
        return null;
    }
}
