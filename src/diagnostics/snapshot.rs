use crate::hardware::HardwareReadings;

pub struct DiagnosticsSnapshot {
    pub app_version: String,
    pub settings_path: String,
    pub log_path: String,
    pub readings: HardwareReadings,
}

const LINE_BREAK: &str = "\r\n";
const NO_VALUE: &str = "--";
const NO_SENSORS: &str = "No readable temperature sensors.";

fn format_value(value: Option<f32>, format: impl Fn(f32) -> String) -> String {
    value.map(format).unwrap_or_else(|| NO_VALUE.to_string())
}

fn format_temp(value: Option<f32>) -> String {
    format_value(value, |v| format!("{v:.1} \u{00B0}C"))
}

fn format_percent(value: Option<f32>) -> String {
    format_value(value, |v| format!("{v:.0} %"))
}

fn format_watts(value: Option<f32>) -> String {
    format_value(value, |v| format!("{v:.1} W"))
}

fn format_ram(used_gb: Option<f32>, total_gb: Option<f32>) -> String {
    match (used_gb, total_gb) {
        (Some(used), Some(total)) if total > 0.0 => {
            format!("{used:.1} / {total:.1} GB ({:.0}%)", used / total * 100.0)
        }
        _ => NO_VALUE.to_string(),
    }
}

/// Lines joined with CRLF like the C# `Environment.NewLine`.
pub fn format_information(snapshot: &DiagnosticsSnapshot) -> String {
    let r = &snapshot.readings;
    let gpu_temp_suffix = if r.gpu_temp_is_package { " (package)" } else { "" };
    let pawnio = if r.pawnio_available { "detected" } else { "not detected" };
    [
        format!("Version: {}", snapshot.app_version),
        format!("PawnIO: {pawnio}"),
        format!("Settings: {}", snapshot.settings_path),
        format!("Log: {}", snapshot.log_path),
        String::new(),
        format!("CPU Temp: {}", format_temp(r.cpu_temp_c)),
        format!("CPU Usage: {}", format_percent(r.cpu_load_percent)),
        format!("CPU Power: {}", format_watts(r.cpu_power_watts)),
        String::new(),
        format!("GPU Temp{}: {}", gpu_temp_suffix, format_temp(r.gpu_temp_c)),
        format!("GPU Usage: {}", format_percent(r.gpu_load_percent)),
        format!("GPU Power: {}", format_watts(r.gpu_power_watts)),
        String::new(),
        format!("RAM: {}", format_ram(r.memory_used_gb, r.memory_total_gb)),
    ]
    .join(LINE_BREAK)
}

pub fn format_sensors(snapshot: &DiagnosticsSnapshot) -> String {
    let mut lines = vec!["Hardware sensors:".to_string()];
    if snapshot.readings.hardware_lines.is_empty() {
        lines.push(NO_SENSORS.to_string());
    } else {
        lines.extend(snapshot.readings.hardware_lines.iter().cloned());
    }
    lines.join(LINE_BREAK)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn snapshot(readings: HardwareReadings) -> DiagnosticsSnapshot {
        DiagnosticsSnapshot {
            app_version: "2.0.0".into(),
            settings_path: "C:/S/settings.json".into(),
            log_path: "C:/S/app.log".into(),
            readings,
        }
    }

    #[test]
    fn format_information_matches_csharp_layout() {
        let readings = HardwareReadings {
            cpu_temp_c: Some(54.04),
            cpu_load_percent: Some(12.6),
            cpu_power_watts: Some(15.26),
            gpu_temp_c: Some(40.0),
            gpu_load_percent: Some(3.0),
            gpu_power_watts: Some(20.0),
            memory_used_gb: Some(8.0),
            memory_total_gb: Some(16.0),
            pawnio_available: true,
            ..HardwareReadings::default()
        };
        let expected = "Version: 2.0.0\r\nPawnIO: detected\r\nSettings: C:/S/settings.json\r\nLog: C:/S/app.log\r\n\r\n\
CPU Temp: 54.0 \u{00B0}C\r\nCPU Usage: 13 %\r\nCPU Power: 15.3 W\r\n\r\n\
GPU Temp: 40.0 \u{00B0}C\r\nGPU Usage: 3 %\r\nGPU Power: 20.0 W\r\n\r\nRAM: 8.0 / 16.0 GB (50%)";
        assert_eq!(format_information(&snapshot(readings)), expected);
    }

    #[test]
    fn format_information_shows_dashes_when_values_missing() {
        let text = format_information(&snapshot(HardwareReadings::default()));
        assert!(text.contains("PawnIO: not detected"));
        assert!(text.contains("CPU Temp: --\r\nCPU Usage: --\r\nCPU Power: --"));
        assert!(text.ends_with("RAM: --"));
    }

    #[test]
    fn format_sensors_shows_placeholder_when_no_lines() {
        let text = format_sensors(&snapshot(HardwareReadings::default()));
        assert_eq!(text, "Hardware sensors:\r\nNo readable temperature sensors.");
    }

    #[test]
    fn format_sensors_lists_each_line() {
        let readings = HardwareReadings { hardware_lines: vec!["a".into(), "b".into()], ..HardwareReadings::default() };
        assert_eq!(format_sensors(&snapshot(readings)), "Hardware sensors:\r\na\r\nb");
    }

    #[test]
    fn format_information_labels_package_gpu_temp() {
        let readings = HardwareReadings { gpu_temp_c: Some(62.0), gpu_temp_is_package: true, ..HardwareReadings::default() };
        assert!(format_information(&snapshot(readings)).contains("GPU Temp (package): 62.0 \u{00B0}C"));
    }
}
