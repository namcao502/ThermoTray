using LibreHardwareMonitor.Hardware;

namespace TrayTemps;

internal sealed record HardwareTemperatureReadings(
    float? Cpu,
    float? Gpu,
    float? CpuLoadPercent,
    float? GpuLoadPercent,
    float? CpuPowerWatts,
    float? GpuPowerWatts,
    float? MemoryUsedGb,
    float? MemoryTotalGb,
    IReadOnlyList<string> HardwareLines);

internal static class HardwareTemperatureReader
{
    internal static HardwareTemperatureReadings Read(Computer computer)
    {
        float? cpu = null;
        float? gpu = null;
        float? cpuLoad = null;
        float? gpuLoad = null;
        float? cpuPower = null;
        float? gpuPower = null;
        float? memoryUsedGb = null;
        float? memoryAvailableGb = null;
        var lines = new List<string>();

        foreach (var hw in computer.Hardware)
        {
            hw.Update();
            foreach (var sub in hw.SubHardware)
                sub.Update();

            AppendSensorLines(hw, lines);

            if (hw.HardwareType == HardwareType.Cpu)
            {
                cpu ??= ReadNamedSensor(hw, SensorType.Temperature, "Package") ?? ReadFirstSensor(hw, SensorType.Temperature) ?? ReadFirstSensorDeep(hw, SensorType.Temperature);
                cpuLoad ??= ReadNamedSensor(hw, SensorType.Load, "CPU Total") ?? ReadFirstSensor(hw, SensorType.Load) ?? ReadFirstSensorDeep(hw, SensorType.Load);
                cpuPower ??= ReadNamedSensor(hw, SensorType.Power, "Package") ?? ReadFirstSensor(hw, SensorType.Power) ?? ReadFirstSensorDeep(hw, SensorType.Power);
            }

            if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                gpu ??= ReadFirstSensor(hw, SensorType.Temperature) ?? ReadFirstSensorDeep(hw, SensorType.Temperature);
                gpuLoad ??= ReadFirstSensor(hw, SensorType.Load) ?? ReadFirstSensorDeep(hw, SensorType.Load);
                gpuPower ??= ReadFirstSensor(hw, SensorType.Power) ?? ReadFirstSensorDeep(hw, SensorType.Power);
            }

            if (hw.HardwareType == HardwareType.Memory)
            {
                memoryUsedGb ??= ReadNamedSensor(hw, SensorType.Data, "Memory Used");
                memoryAvailableGb ??= ReadNamedSensor(hw, SensorType.Data, "Memory Available");
            }
        }

        var memoryTotalGb = memoryUsedGb.HasValue && memoryAvailableGb.HasValue
            ? memoryUsedGb.Value + memoryAvailableGb.Value
            : (float?)null;

        return new HardwareTemperatureReadings(cpu, gpu, cpuLoad, gpuLoad, cpuPower, gpuPower, memoryUsedGb, memoryTotalGb, lines);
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

    private static float? ReadNamedSensor(IHardware hw, SensorType type, string nameContains)
    {
        foreach (var s in hw.Sensors)
            if (s.SensorType == type &&
                s.Name.Contains(nameContains, StringComparison.OrdinalIgnoreCase) &&
                s.Value.HasValue)
                return s.Value;
        return null;
    }

    private static float? ReadFirstSensor(IHardware hw, SensorType type)
    {
        foreach (var s in hw.Sensors)
            if (s.SensorType == type && s.Value.HasValue)
                return s.Value;
        return null;
    }

    private static float? ReadFirstSensorDeep(IHardware hw, SensorType type)
    {
        foreach (var sub in hw.SubHardware)
        {
            var t = ReadFirstSensor(sub, type);
            if (t.HasValue) return t;
        }
        return null;
    }
}
