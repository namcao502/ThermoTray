use super::color_scale::{resolve_color, Rgb};
use super::modes::TrayIconMode;
use crate::settings::AppSettings;

const CPU_COLOR: Rgb = Rgb::new(0x00, 0x71, 0xC5);
const GPU_COLOR: Rgb = Rgb::new(0x76, 0xB9, 0x00);
const WARNING_COLOR: Rgb = Rgb::new(0xFF, 0x8C, 0x00);
const WARNING_TEMPERATURE_C: f32 = 75.0;
const DANGER_TEMPERATURE_C: f32 = 90.0;
const DANGER_COLOR: Rgb = Rgb::new(0xFF, 0x28, 0x28);

#[derive(Clone, Debug, PartialEq)]
pub struct TrayIconSlot {
    pub visible: bool,
    pub value: String,
    pub color: Rgb,
    pub tooltip: String,
}

#[derive(Clone, Debug, PartialEq)]
pub struct TrayIconPresentation {
    pub primary: TrayIconSlot,
    pub secondary: TrayIconSlot,
}

fn hidden() -> TrayIconSlot {
    TrayIconSlot { visible: false, value: "--".to_string(), color: Rgb::new(0, 0, 0), tooltip: String::new() }
}

fn create_slot(label: &str, value: Option<f32>, color: Rgb) -> TrayIconSlot {
    // round() is away-from-zero like C# F0; {:.0} alone rounds ties to even.
    let text = match value {
        Some(v) => format!("{:.0}", v.round()),
        None => "--".to_string(),
    };
    TrayIconSlot { visible: true, tooltip: format!("{label} {text} \u{00B0}C"), value: text, color }
}

fn select_hottest(cpu_slot: TrayIconSlot, cpu: Option<f32>, gpu_slot: TrayIconSlot, gpu: Option<f32>) -> TrayIconSlot {
    match (cpu, gpu) {
        (None, Some(_)) => gpu_slot,
        (Some(_), None) => cpu_slot,
        (Some(c), Some(g)) if g > c => gpu_slot,
        (Some(_), _) => cpu_slot,
        (None, None) => TrayIconSlot { tooltip: "No readable temperature".to_string(), ..cpu_slot },
    }
}

impl TrayIconPresentation {
    pub fn resolve(
        settings: &AppSettings,
        cpu: Option<f32>,
        gpu: Option<f32>,
        gpu_is_package: bool,
    ) -> TrayIconPresentation {
        let warning = WARNING_TEMPERATURE_C;
        let danger = DANGER_TEMPERATURE_C;

        let cpu_color = resolve_color(CPU_COLOR, cpu, WARNING_COLOR, DANGER_COLOR, warning, danger);
        let gpu_color = resolve_color(GPU_COLOR, gpu, WARNING_COLOR, DANGER_COLOR, warning, danger);
        let cpu_slot = create_slot("CPU", cpu, cpu_color);
        let gpu_label = if gpu_is_package { "GPU (package)" } else { "GPU" };
        let gpu_slot = create_slot(gpu_label, gpu, gpu_color);

        match settings.tray_mode() {
            TrayIconMode::Hottest => TrayIconPresentation {
                primary: select_hottest(cpu_slot, cpu, gpu_slot, gpu),
                secondary: hidden(),
            },
            TrayIconMode::CpuOnly => TrayIconPresentation { primary: cpu_slot, secondary: hidden() },
            TrayIconMode::GpuOnly => TrayIconPresentation { primary: gpu_slot, secondary: hidden() },
            TrayIconMode::CpuAndGpu => {
                let tooltip = format!("CPU {} \u{00B0}C  |  {gpu_label} {} \u{00B0}C", cpu_slot.value, gpu_slot.value);
                TrayIconPresentation {
                    primary: TrayIconSlot { tooltip: tooltip.clone(), ..cpu_slot },
                    secondary: TrayIconSlot { tooltip, ..gpu_slot },
                }
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn with_mode(mode: TrayIconMode) -> AppSettings {
        AppSettings { tray_icon_mode: mode.as_str().to_string(), ..AppSettings::default() }
    }

    #[test]
    fn presentation_cpu_and_gpu_shares_combined_tooltip() {
        let p = TrayIconPresentation::resolve(&with_mode(TrayIconMode::CpuAndGpu), Some(54.0), Some(61.0), false);
        assert_eq!(p.primary.value, "54");
        assert_eq!(p.secondary.value, "61");
        assert_eq!(p.primary.tooltip, "CPU 54 \u{00B0}C  |  GPU 61 \u{00B0}C");
        assert_eq!(p.secondary.tooltip, p.primary.tooltip);
        assert!(p.secondary.visible);
    }

    #[test]
    fn presentation_hottest_picks_gpu_when_hotter() {
        let p = TrayIconPresentation::resolve(&with_mode(TrayIconMode::Hottest), Some(54.0), Some(61.0), false);
        assert_eq!(p.primary.tooltip, "GPU 61 \u{00B0}C");
        assert!(!p.secondary.visible);
    }

    #[test]
    fn presentation_hottest_without_readings_says_no_readable_temperature() {
        let p = TrayIconPresentation::resolve(&with_mode(TrayIconMode::Hottest), None, None, false);
        assert_eq!(p.primary.value, "--");
        assert_eq!(p.primary.tooltip, "No readable temperature");
    }

    #[test]
    fn presentation_cpu_only_hides_secondary() {
        let p = TrayIconPresentation::resolve(&with_mode(TrayIconMode::CpuOnly), Some(54.0), Some(61.0), false);
        assert_eq!(p.primary.tooltip, "CPU 54 \u{00B0}C");
        assert_eq!(p.secondary, hidden());
    }

    #[test]
    fn presentation_uses_default_colors() {
        let p = TrayIconPresentation::resolve(&AppSettings::default(), Some(54.0), Some(95.0), false);
        assert_eq!(p.primary.color, CPU_COLOR);
        assert_eq!(p.secondary.color, DANGER_COLOR);
    }

    #[test]
    fn presentation_labels_package_gpu() {
        let p = TrayIconPresentation::resolve(&with_mode(TrayIconMode::CpuAndGpu), Some(62.0), Some(62.0), true);
        assert_eq!(p.primary.tooltip, "CPU 62 \u{00B0}C  |  GPU (package) 62 \u{00B0}C");
        let p = TrayIconPresentation::resolve(&with_mode(TrayIconMode::GpuOnly), Some(62.0), Some(62.0), true);
        assert_eq!(p.primary.tooltip, "GPU (package) 62 \u{00B0}C");
        let p = TrayIconPresentation::resolve(&with_mode(TrayIconMode::Hottest), Some(62.0), Some(62.0), true);
        assert_eq!(p.primary.tooltip, "CPU 62 \u{00B0}C");
    }
}
