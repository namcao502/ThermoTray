//! Nvidia GPU sensors through NVML (device 0), plus Intel iGPU detection. Missing NVML or device means no readings.

use nvml_wrapper::enum_wrappers::device::TemperatureSensor;
use nvml_wrapper::Nvml;
use windows::core::PCWSTR;
use windows::Win32::Graphics::Gdi::{EnumDisplayDevicesW, DISPLAY_DEVICEW};

/// GPU temperature after the Intel iGPU fallback; `is_package` marks a CPU package value.
#[derive(Debug, Clone, Copy, PartialEq)]
pub struct GpuTempSource {
    pub temp_c: Option<f32>,
    pub is_package: bool,
}

/// Nvidia temp always wins; an Intel iGPU shares the CPU die, so it reports the package temp.
pub fn resolve_gpu_temp(nvml_temp: Option<f32>, has_intel_igpu: bool, cpu_temp: Option<f32>) -> GpuTempSource {
    if nvml_temp.is_some() {
        return GpuTempSource { temp_c: nvml_temp, is_package: false };
    }
    if has_intel_igpu && cpu_temp.is_some() {
        return GpuTempSource { temp_c: cpu_temp, is_package: true };
    }
    GpuTempSource { temp_c: None, is_package: false }
}

/// Name of the first display adapter whose description contains "Intel", if any.
pub fn find_intel_adapter() -> Option<String> {
    for index in 0..32 {
        let mut device = DISPLAY_DEVICEW { cb: std::mem::size_of::<DISPLAY_DEVICEW>() as u32, ..Default::default() };
        // SAFETY: `device` is a valid DISPLAY_DEVICEW with cb set; a null device name enumerates adapters.
        if !unsafe { EnumDisplayDevicesW(PCWSTR::null(), index, &mut device, 0) }.as_bool() {
            break;
        }
        let end = device.DeviceString.iter().position(|&c| c == 0).unwrap_or(device.DeviceString.len());
        let name = String::from_utf16_lossy(&device.DeviceString[..end]);
        if name.to_lowercase().contains("intel") {
            return Some(name);
        }
    }
    None
}

#[derive(Debug, Clone, Default)]
pub struct GpuReading {
    pub name: Option<String>,
    pub temp_c: Option<f32>,
    pub load_percent: Option<f32>,
    pub power_watts: Option<f32>,
}

pub struct GpuReader {
    nvml: Option<Nvml>,
}

impl GpuReader {
    /// Silent on failure: most machines simply have no Nvidia GPU.
    pub fn open() -> GpuReader {
        GpuReader { nvml: Nvml::init().ok() }
    }

    pub fn read(&self) -> GpuReading {
        let Some(nvml) = self.nvml.as_ref() else {
            return GpuReading::default();
        };
        let Ok(device) = nvml.device_by_index(0) else {
            return GpuReading::default();
        };
        GpuReading {
            name: device.name().ok(),
            temp_c: device.temperature(TemperatureSensor::Gpu).ok().map(|t| t as f32),
            load_percent: device.utilization_rates().ok().map(|u| u.gpu as f32),
            power_watts: device.power_usage().ok().map(|mw| mw as f32 / 1000.0),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn nvidia_temp_wins_over_package() {
        let s = resolve_gpu_temp(Some(70.0), true, Some(62.0));
        assert_eq!(s, GpuTempSource { temp_c: Some(70.0), is_package: false });
    }

    #[test]
    fn intel_igpu_uses_package_temp() {
        let s = resolve_gpu_temp(None, true, Some(62.0));
        assert_eq!(s, GpuTempSource { temp_c: Some(62.0), is_package: true });
    }

    #[test]
    fn no_igpu_leaves_gpu_none() {
        assert_eq!(resolve_gpu_temp(None, false, Some(62.0)), GpuTempSource { temp_c: None, is_package: false });
        assert_eq!(resolve_gpu_temp(None, true, None), GpuTempSource { temp_c: None, is_package: false });
    }
}
