//! Runtime FFI to PawnIOLib.dll. Loaded dynamically so the exe runs without PawnIO installed.

use std::ffi::c_void;
use std::path::PathBuf;
use windows::core::{s, PCSTR, PCWSTR};
use windows::Win32::System::LibraryLoader::{GetProcAddress, LoadLibraryW};

type Handle = *mut c_void;
type OpenFn = unsafe extern "system" fn(*mut Handle) -> i32;
type LoadFn = unsafe extern "system" fn(Handle, *const u8, usize) -> i32;
type ExecuteFn =
    unsafe extern "system" fn(Handle, PCSTR, *const u64, usize, *mut u64, usize, *mut usize) -> i32;
type CloseFn = unsafe extern "system" fn(Handle) -> i32;

/// An open PawnIO handle; call `load` once, then `execute` ioctls. Closed on drop.
pub struct PawnIoModule {
    handle: Handle,
    load_fn: LoadFn,
    execute_fn: ExecuteFn,
    close_fn: CloseFn,
}

// SAFETY: the handle is a plain device handle with no thread affinity; the owner (SensorReader)
// is moved to the sensor thread once and never shared.
unsafe impl Send for PawnIoModule {}

impl PawnIoModule {
    /// Loads the DLL and opens a handle. Fails when PawnIO or its driver is missing.
    pub fn open() -> Result<PawnIoModule, String> {
        let base = std::env::var_os("ProgramFiles").ok_or("ProgramFiles is not set")?;
        let path: PathBuf = [base.as_os_str(), "PawnIO".as_ref(), "PawnIOLib.dll".as_ref()]
            .iter()
            .collect();
        let wide: Vec<u16> = path
            .as_os_str()
            .to_string_lossy()
            .encode_utf16()
            .chain(Some(0))
            .collect();
        unsafe {
            let lib = LoadLibraryW(PCWSTR(wide.as_ptr()))
                .map_err(|e| format!("PawnIOLib.dll not loaded: {e}"))?;
            let open_fn = GetProcAddress(lib, s!("pawnio_open")).ok_or("pawnio_open missing")?;
            let load_fn = GetProcAddress(lib, s!("pawnio_load")).ok_or("pawnio_load missing")?;
            let execute_fn =
                GetProcAddress(lib, s!("pawnio_execute")).ok_or("pawnio_execute missing")?;
            let close_fn = GetProcAddress(lib, s!("pawnio_close")).ok_or("pawnio_close missing")?;
            let open_fn: OpenFn = std::mem::transmute(open_fn);
            let mut handle: Handle = std::ptr::null_mut();
            let hr = open_fn(&mut handle);
            if hr < 0 || handle.is_null() {
                return Err(format!("pawnio_open failed: 0x{hr:08X}"));
            }
            Ok(PawnIoModule {
                handle,
                load_fn: std::mem::transmute(load_fn),
                execute_fn: std::mem::transmute(execute_fn),
                close_fn: std::mem::transmute(close_fn),
            })
        }
    }

    pub fn load(&self, blob: &[u8]) -> Result<(), String> {
        let hr = unsafe { (self.load_fn)(self.handle, blob.as_ptr(), blob.len()) };
        if hr < 0 {
            return Err(format!("pawnio_load failed: 0x{hr:08X}"));
        }
        Ok(())
    }

    /// Runs an ioctl; `out_len` is the number of u64 elements expected back.
    pub fn execute(&self, name: &str, input: &[u64], out_len: usize) -> Result<Vec<u64>, String> {
        let name_c: Vec<u8> = name.bytes().chain(Some(0)).collect();
        let mut out = vec![0u64; out_len];
        let mut returned: usize = 0;
        let hr = unsafe {
            (self.execute_fn)(
                self.handle,
                PCSTR(name_c.as_ptr()),
                input.as_ptr(),
                input.len(),
                out.as_mut_ptr(),
                out.len(),
                &mut returned,
            )
        };
        if hr < 0 {
            return Err(format!("{name} failed: 0x{hr:08X}"));
        }
        out.truncate(returned.min(out_len));
        Ok(out)
    }

    pub fn read_msr(&self, msr: u64) -> Result<u64, String> {
        self.execute("ioctl_read_msr", &[msr], 1)?
            .first()
            .copied()
            .ok_or_else(|| format!("ioctl_read_msr 0x{msr:X} returned nothing"))
    }

    pub fn read_smn(&self, addr: u64) -> Result<u64, String> {
        self.execute("ioctl_read_smn", &[addr], 1)?
            .first()
            .copied()
            .ok_or_else(|| format!("ioctl_read_smn 0x{addr:X} returned nothing"))
    }
}

impl Drop for PawnIoModule {
    fn drop(&mut self) {
        unsafe {
            (self.close_fn)(self.handle);
        }
    }
}
