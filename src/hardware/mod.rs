//! Hardware sensor access: CPU (PawnIO), GPU (NVML), CPU load and RAM (Win32).

pub mod cpu;
pub mod gpu;
pub mod pawnio;
pub mod system;

use cpu::{CpuInfo, CpuReader, CpuVendor};
use gpu::{resolve_gpu_temp, GpuReader};
use pawnio::PawnIoModule;
use std::collections::HashSet;
use std::sync::Mutex;
use system::SystemTimes;

#[derive(Debug, Clone, Default, PartialEq)]
pub struct HardwareReadings {
    pub cpu_temp_c: Option<f32>,
    pub gpu_temp_c: Option<f32>,
    pub gpu_temp_is_package: bool,
    pub cpu_load_percent: Option<f32>,
    pub gpu_load_percent: Option<f32>,
    pub cpu_power_watts: Option<f32>,
    pub gpu_power_watts: Option<f32>,
    pub memory_used_gb: Option<f32>,
    pub memory_total_gb: Option<f32>,
    pub hardware_lines: Vec<String>, // "Cpu: <brand> / Package = 54.0 degC"
    pub pawnio_available: bool,
}

static LOGGED: Mutex<Option<HashSet<String>>> = Mutex::new(None);

/// Logs each distinct message once to app.log.
fn log_once(message: &str) {
    let mut guard = LOGGED.lock().unwrap_or_else(|e| e.into_inner());
    if guard.get_or_insert_with(HashSet::new).insert(message.to_string()) {
        crate::common::logger::error(message);
    }
}

fn format_line(kind: &str, name: &str, sensor: &str, value: Option<f32>) -> String {
    match value {
        Some(v) => format!("{kind}: {name} / {sensor} = {v:.1} \u{00B0}C"),
        None => format!("{kind}: {name} / {sensor} = no value"),
    }
}

pub struct SensorReader {
    cpu: CpuReader,
    gpu: GpuReader,
    intel_igpu_name: Option<String>,
    pawnio_available: bool,
    previous_times: Option<SystemTimes>,
}

impl SensorReader {
    /// Never fails: each missing source yields None.
    pub fn open() -> SensorReader {
        let info = CpuInfo::detect();
        let mut pawnio_available = false;
        let mut cpu_module = None;
        match PawnIoModule::open() {
            Ok(module) => {
                pawnio_available = true;
                match info.module_blob() {
                    Some(blob) => match module.load(blob) {
                        Ok(()) => cpu_module = Some(module),
                        Err(e) => log_once(&e),
                    },
                    None => log_once("PawnIO: no module for this CPU"),
                }
            }
            Err(e) => log_once(&e),
        }
        let intel_igpu_name = if info.vendor == CpuVendor::Intel { gpu::find_intel_adapter() } else { None };
        SensorReader {
            cpu: CpuReader::new(info, cpu_module),
            gpu: GpuReader::open(),
            intel_igpu_name,
            pawnio_available,
            previous_times: system::read_system_times(),
        }
    }

    pub fn read(&mut self) -> HardwareReadings {
        let cpu = self.cpu.read();
        let gpu = self.gpu.read();
        let times = system::read_system_times();
        let cpu_load_percent = match (self.previous_times, times) {
            (Some(prev), Some(cur)) => system::cpu_load_percent(prev, cur),
            _ => None,
        };
        self.previous_times = times;
        let memory = system::read_memory();

        let sensor = if self.cpu.info.vendor == CpuVendor::Amd { "Core (Tctl/Tdie)" } else { "Package" };
        let mut hardware_lines = vec![format_line("Cpu", &self.cpu.info.brand, sensor, cpu.temp_c)];
        if let Some(name) = gpu.name.as_deref() {
            hardware_lines.push(format_line("GpuNvidia", name, "GPU Core", gpu.temp_c));
        }
        let gpu_temp = resolve_gpu_temp(gpu.temp_c, self.intel_igpu_name.is_some(), cpu.temp_c);
        if gpu_temp.is_package {
            let name = self.intel_igpu_name.as_deref().unwrap_or_default();
            hardware_lines.push(format_line("GpuIntel", name, "Package (shared with CPU)", gpu_temp.temp_c));
        }
        HardwareReadings {
            cpu_temp_c: cpu.temp_c,
            gpu_temp_c: gpu_temp.temp_c,
            gpu_temp_is_package: gpu_temp.is_package,
            cpu_load_percent,
            gpu_load_percent: gpu.load_percent,
            cpu_power_watts: cpu.power_watts,
            gpu_power_watts: gpu.power_watts,
            memory_used_gb: memory.map(|m| m.0),
            memory_total_gb: memory.map(|m| m.1),
            hardware_lines,
            pawnio_available: self.pawnio_available,
        }
    }
}
