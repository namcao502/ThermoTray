//! CPU detection (CPUID), temperature and power decoding for Intel MSR and AMD Zen SMN.

use super::pawnio::PawnIoModule;
use std::time::Instant;

const INTEL_BLOB: &[u8] = include_bytes!("../../resources/pawnio/IntelMSR.bin");
const AMD_BLOB: &[u8] = include_bytes!("../../resources/pawnio/AMDFamily17.bin");

const MSR_TEMPERATURE_TARGET: u64 = 0x1A2;
const MSR_PACKAGE_THERM_STATUS: u64 = 0x1B1;
const MSR_INTEL_RAPL_UNIT: u64 = 0x606;
const MSR_INTEL_PKG_ENERGY: u64 = 0x611;
const MSR_AMD_RAPL_UNIT: u64 = 0xC001_0299;
const MSR_AMD_PKG_ENERGY: u64 = 0xC001_029B;
const SMN_THM_TCON_CUR_TMP: u64 = 0x0005_9800;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum CpuVendor {
    Intel,
    Amd,
    Other,
}

#[derive(Debug, Clone)]
pub struct CpuInfo {
    pub vendor: CpuVendor,
    pub family: u32,
    pub brand: String,
    /// CPUID leaf 6 EAX bit 6: package thermal management.
    pub package_thermal: bool,
}

impl CpuInfo {
    pub fn detect() -> CpuInfo {
        use std::arch::x86_64::__cpuid;
        let leaf0 = __cpuid(0);
        let mut vendor_bytes = Vec::with_capacity(12);
        for reg in [leaf0.ebx, leaf0.edx, leaf0.ecx] {
            vendor_bytes.extend_from_slice(&reg.to_le_bytes());
        }
        let vendor = match vendor_bytes.as_slice() {
            b"GenuineIntel" => CpuVendor::Intel,
            b"AuthenticAMD" => CpuVendor::Amd,
            _ => CpuVendor::Other,
        };
        let eax1 = __cpuid(1).eax;
        let mut family = (eax1 >> 8) & 0xF;
        if family == 0xF {
            family += (eax1 >> 20) & 0xFF;
        }
        let mut brand_bytes = Vec::with_capacity(48);
        for leaf in 0x8000_0002u32..=0x8000_0004 {
            let r = __cpuid(leaf);
            for reg in [r.eax, r.ebx, r.ecx, r.edx] {
                brand_bytes.extend_from_slice(&reg.to_le_bytes());
            }
        }
        let brand = String::from_utf8_lossy(&brand_bytes)
            .trim_matches(|c: char| c == '\0' || c.is_whitespace())
            .to_string();
        let package_thermal = leaf0.eax >= 6 && (__cpuid(6).eax >> 6) & 1 == 1;
        CpuInfo { vendor, family, brand, package_thermal }
    }

    /// The PawnIO module blob for this CPU, or None when unsupported.
    pub fn module_blob(&self) -> Option<&'static [u8]> {
        match self.vendor {
            CpuVendor::Intel => Some(INTEL_BLOB),
            CpuVendor::Amd if matches!(self.family, 0x17 | 0x19 | 0x1A) => Some(AMD_BLOB),
            _ => None,
        }
    }
}

pub(crate) fn intel_package_temp(package_therm_status: u64, temperature_target: u64) -> f32 {
    let mut tjmax = ((temperature_target >> 16) & 0xFF) as i32;
    if tjmax == 0 {
        tjmax = 100;
    }
    (tjmax - ((package_therm_status >> 16) & 0x7F) as i32) as f32
}

pub(crate) fn amd_zen_tctl_temp(thm_tcon_cur_tmp: u32) -> f32 {
    let mut temp = ((thm_tcon_cur_tmp >> 21) & 0x7FF) as f32 * 0.125;
    if (thm_tcon_cur_tmp >> 19) & 1 == 1 {
        temp -= 49.0;
    }
    temp
}

pub(crate) fn amd_tctl_offset(brand: &str) -> f32 {
    if ["1600X", "1700X", "1800X"].iter().any(|m| brand.contains(m)) {
        20.0
    } else if brand.contains("2700X") {
        10.0
    } else if brand.contains("Threadripper 19") || brand.contains("Threadripper 29") {
        27.0
    } else {
        0.0
    }
}

pub(crate) fn rapl_watts(
    previous: u32,
    current: u32,
    energy_unit_raw: u64,
    elapsed_secs: f64,
) -> Option<f32> {
    if elapsed_secs <= 0.0 {
        return None;
    }
    let unit = 1.0 / (1u64 << ((energy_unit_raw >> 8) & 0x1F)) as f64;
    let delta = current.wrapping_sub(previous) as f64;
    Some((delta * unit / elapsed_secs) as f32)
}

#[derive(Debug, Clone, Copy, Default)]
pub struct CpuReading {
    pub temp_c: Option<f32>,
    pub power_watts: Option<f32>,
}

/// Reads CPU sensors through a PawnIO module that already has its blob loaded.
pub struct CpuReader {
    pub info: CpuInfo,
    module: Option<PawnIoModule>,
    energy_unit_raw: Option<u64>,
    previous_energy: Option<(u32, Instant)>,
}

impl CpuReader {
    pub fn new(info: CpuInfo, module: Option<PawnIoModule>) -> CpuReader {
        CpuReader { info, module, energy_unit_raw: None, previous_energy: None }
    }

    pub fn read(&mut self) -> CpuReading {
        let Some(module) = self.module.as_ref() else {
            return CpuReading::default();
        };
        let (temp_c, unit_msr, energy_msr) = match self.info.vendor {
            CpuVendor::Intel => {
                let temp = if self.info.package_thermal {
                    match (
                        module.read_msr(MSR_PACKAGE_THERM_STATUS),
                        module.read_msr(MSR_TEMPERATURE_TARGET),
                    ) {
                        (Ok(status), Ok(target)) => Some(intel_package_temp(status, target)),
                        _ => None,
                    }
                } else {
                    None
                };
                (temp, MSR_INTEL_RAPL_UNIT, MSR_INTEL_PKG_ENERGY)
            }
            _ => {
                let temp = module.read_smn(SMN_THM_TCON_CUR_TMP).ok().map(|v| {
                    amd_zen_tctl_temp(v as u32) - amd_tctl_offset(&self.info.brand)
                });
                (temp, MSR_AMD_RAPL_UNIT, MSR_AMD_PKG_ENERGY)
            }
        };
        if self.energy_unit_raw.is_none() {
            self.energy_unit_raw = module.read_msr(unit_msr).ok();
        }
        let power_watts = match (self.energy_unit_raw, module.read_msr(energy_msr)) {
            (Some(unit), Ok(raw)) => {
                let now = Instant::now();
                let current = raw as u32;
                let watts = self.previous_energy.and_then(|(prev, at)| {
                    rapl_watts(prev, current, unit, now.duration_since(at).as_secs_f64())
                });
                self.previous_energy = Some((current, now));
                watts
            }
            _ => None,
        };
        CpuReading { temp_c, power_watts }
    }
}
#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn intel_package_temp_subtracts_readout_from_tjmax() {
        assert_eq!(intel_package_temp(46 << 16, 0x0064_0000), 54.0);
    }

    #[test]
    fn intel_package_temp_defaults_tjmax_to_100_when_zero() {
        assert_eq!(intel_package_temp(40 << 16, 0), 60.0);
    }

    #[test]
    fn amd_zen_tctl_temp_decodes_raw_value() {
        assert_eq!(amd_zen_tctl_temp(0x1E0 << 21), 60.0);
    }

    #[test]
    fn amd_zen_tctl_temp_subtracts_49_when_range_select_set() {
        assert_eq!(amd_zen_tctl_temp((0x1E0 << 21) | (1 << 19)), 11.0);
    }

    #[test]
    fn amd_tctl_offset_matches_known_models() {
        assert_eq!(amd_tctl_offset("AMD Ryzen 7 1700X"), 20.0);
        assert_eq!(amd_tctl_offset("AMD Ryzen 7 2700X"), 10.0);
        assert_eq!(amd_tctl_offset("AMD Ryzen 5 5600X"), 0.0);
    }

    #[test]
    fn rapl_watts_handles_counter_wraparound() {
        // delta = 0x200 ticks, unit 1/2^14 J, over 0.5 s -> 0.0625 W
        let w = rapl_watts(0xFFFF_FF00, 0x100, 14 << 8, 0.5).unwrap();
        assert!((w - 0.0625).abs() < 1e-6);
    }

    #[test]
    fn rapl_watts_returns_none_when_no_elapsed_time() {
        assert_eq!(rapl_watts(0, 100, 14 << 8, 0.0), None);
    }
}
