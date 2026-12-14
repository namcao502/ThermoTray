//! CPU load (GetSystemTimes) and RAM (GlobalMemoryStatusEx).

use windows::Win32::Foundation::FILETIME;
use windows::Win32::System::SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX};
use windows::Win32::System::Threading::GetSystemTimes;

const GIB: f64 = 1024.0 * 1024.0 * 1024.0;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct SystemTimes {
    pub idle: u64,
    pub kernel: u64,
    pub user: u64,
}

fn filetime_to_u64(ft: FILETIME) -> u64 {
    ((ft.dwHighDateTime as u64) << 32) | ft.dwLowDateTime as u64
}

pub fn read_system_times() -> Option<SystemTimes> {
    let (mut idle, mut kernel, mut user) = (FILETIME::default(), FILETIME::default(), FILETIME::default());
    unsafe { GetSystemTimes(Some(&mut idle), Some(&mut kernel), Some(&mut user)).ok()? };
    Some(SystemTimes {
        idle: filetime_to_u64(idle),
        kernel: filetime_to_u64(kernel),
        user: filetime_to_u64(user),
    })
}

/// Kernel time already includes idle time, so busy = kernel + user - idle.
pub(crate) fn cpu_load_percent(previous: SystemTimes, current: SystemTimes) -> Option<f32> {
    let total = current.kernel.wrapping_sub(previous.kernel) + current.user.wrapping_sub(previous.user);
    if total == 0 {
        return None;
    }
    let idle = current.idle.wrapping_sub(previous.idle);
    Some(((1.0 - idle as f64 / total as f64) * 100.0).clamp(0.0, 100.0) as f32)
}

/// Returns (used_gib, total_gib), where total = used + available.
pub fn read_memory() -> Option<(f32, f32)> {
    let mut status = MEMORYSTATUSEX {
        dwLength: std::mem::size_of::<MEMORYSTATUSEX>() as u32,
        ..Default::default()
    };
    unsafe { GlobalMemoryStatusEx(&mut status).ok()? };
    let total = status.ullTotalPhys as f64 / GIB;
    let available = status.ullAvailPhys as f64 / GIB;
    Some(((total - available) as f32, total as f32))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn cpu_load_percent_from_system_times_delta() {
        let a = SystemTimes { idle: 100, kernel: 200, user: 100 };
        let b = SystemTimes { idle: 150, kernel: 300, user: 200 };
        // total delta = 100 + 100 = 200, idle delta = 50 -> 75 %
        assert_eq!(cpu_load_percent(a, b), Some(75.0));
        assert_eq!(cpu_load_percent(a, a), None);
    }
}
