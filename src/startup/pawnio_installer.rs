use crate::common::logger;
use sha2::{Digest, Sha256};
use std::os::windows::process::CommandExt;
use std::path::Path;
use std::process::Command;
use std::time::Duration;
use windows::core::{HSTRING, PCWSTR};
use windows::Win32::Foundation::CloseHandle;
use windows::Win32::System::Threading::{GetExitCodeProcess, WaitForSingleObject, INFINITE};
use windows::Win32::UI::Shell::{ShellExecuteExW, SEE_MASK_NOCLOSEPROCESS, SHELLEXECUTEINFOW};
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;

const CREATE_NO_WINDOW: u32 = 0x0800_0000;
const MAX_INSTALLER_BYTES: u64 = 64 * 1024 * 1024;

pub const PAWNIO_INSTALLER_URL: &str = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";
pub const PAWNIO_SHA256: &str = "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";
pub const PAWNIO_SIGNER_THUMBPRINT: &str = "F380DCC9F706E2756A5047B832FFE719E1BC35F5";
pub const PAWNIO_FALLBACK_URL: &str = "https://pawnio.eu/";

pub struct PawnIoInstallResult {
    pub success: bool,
    pub message: String,
    pub exit_code: Option<i32>,
}

impl PawnIoInstallResult {
    fn failed(message: impl Into<String>, exit_code: Option<i32>) -> Self {
        Self { success: false, message: message.into(), exit_code }
    }
}

pub(crate) fn sha256_matches(bytes: &[u8], expected_hex: &str) -> bool {
    let actual: String = Sha256::digest(bytes).iter().map(|b| format!("{b:02X}")).collect();
    actual.eq_ignore_ascii_case(expected_hex.trim())
}

/// 0 is success, 3010 is success with a reboot pending.
pub(crate) fn is_success_exit_code(code: i32) -> bool {
    code == 0 || code == 3010
}

/// Blocking: download, verify SHA256 and signer, run the installer. Call from a worker thread.
pub fn install_pawnio() -> PawnIoInstallResult {
    match try_install() {
        Ok(code) if is_success_exit_code(code) => {
            logger::info(&format!("PawnIO installer exited with code {code}."));
            PawnIoInstallResult { success: true, message: "PawnIO installer finished.".into(), exit_code: Some(code) }
        }
        Ok(code) => {
            logger::error(&format!("PawnIO installer exited with code {code}."));
            PawnIoInstallResult::failed(format!("PawnIO installer exited with code {code}."), Some(code))
        }
        Err(message) => {
            logger::error(&format!("PawnIO install failed: {message}"));
            PawnIoInstallResult::failed(format!("Could not install PawnIO: {message}"), None)
        }
    }
}

fn try_install() -> Result<i32, String> {
    let directory = std::env::temp_dir().join("ThermoTray");
    std::fs::create_dir_all(&directory).map_err(|e| e.to_string())?;
    let path = directory.join("PawnIO_setup.exe");

    logger::info(&format!("Downloading PawnIO installer from {PAWNIO_INSTALLER_URL}."));
    let bytes = download(PAWNIO_INSTALLER_URL)?;
    if !sha256_matches(&bytes, PAWNIO_SHA256) {
        let _ = std::fs::remove_file(&path);
        return Err("Downloaded PawnIO installer checksum did not match the expected value.".into());
    }
    std::fs::write(&path, &bytes).map_err(|e| e.to_string())?;
    logger::info("PawnIO installer checksum verified.");

    if !has_expected_signer(&path)? {
        let _ = std::fs::remove_file(&path);
        return Err("PawnIO installer signature did not match the expected signer.".into());
    }
    logger::info("Running PawnIO installer.");
    run_installer(&path)
}

fn download(url: &str) -> Result<Vec<u8>, String> {
    let agent: ureq::Agent = ureq::Agent::config_builder()
        .timeout_global(Some(Duration::from_secs(120)))
        .user_agent("ThermoTray")
        .build()
        .into();
    let mut response = agent.get(url).call().map_err(|e| e.to_string())?;
    response
        .body_mut()
        .with_config()
        .limit(MAX_INSTALLER_BYTES)
        .read_to_vec()
        .map_err(|e| e.to_string())
}

/// Get-AuthenticodeSignature prints the thumbprint only for a Valid signature, so empty output means untrusted.
fn has_expected_signer(path: &Path) -> Result<bool, String> {
    let escaped = path.to_string_lossy().replace('\'', "''");
    let script = format!(
        "$s = Get-AuthenticodeSignature -LiteralPath '{escaped}'; if ($s.Status -eq 'Valid') {{ $s.SignerCertificate.Thumbprint }}"
    );
    let output = Command::new("powershell.exe")
        .args(["-NoProfile", "-Command", &script])
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map_err(|e| format!("signature check could not run: {e}"))?;
    let thumbprint = String::from_utf8_lossy(&output.stdout);
    Ok(thumbprint.trim().eq_ignore_ascii_case(PAWNIO_SIGNER_THUMBPRINT))
}

fn run_installer(path: &Path) -> Result<i32, String> {
    let file = HSTRING::from(path.as_os_str());
    let mut info = SHELLEXECUTEINFOW {
        cbSize: std::mem::size_of::<SHELLEXECUTEINFOW>() as u32,
        fMask: SEE_MASK_NOCLOSEPROCESS,
        lpFile: PCWSTR(file.as_ptr()),
        nShow: SW_SHOWNORMAL.0,
        ..Default::default()
    };
    // SAFETY: info is fully initialised and `file` outlives the call.
    unsafe { ShellExecuteExW(&mut info) }.map_err(|e| e.to_string())?;
    let process = info.hProcess;
    if process.is_invalid() {
        return Err("PawnIO installer did not start a process.".into());
    }
    let mut code = 0u32;
    // SAFETY: process is a valid handle owned by us because of SEE_MASK_NOCLOSEPROCESS; closed exactly once.
    let result = unsafe {
        WaitForSingleObject(process, INFINITE);
        let result = GetExitCodeProcess(process, &mut code);
        let _ = CloseHandle(process);
        result
    };
    result.map_err(|e| e.to_string())?;
    Ok(code as i32)
}

#[cfg(test)]
mod tests {
    use super::*;

    // SHA-256 of the ASCII bytes "abc".
    const ABC_SHA256: &str = "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD";

    #[test]
    fn sha256_matches_is_case_insensitive() {
        assert!(sha256_matches(b"abc", ABC_SHA256));
        assert!(sha256_matches(b"abc", &ABC_SHA256.to_lowercase()));
    }

    #[test]
    fn sha256_matches_rejects_wrong_hash() {
        assert!(!sha256_matches(b"abd", ABC_SHA256));
        assert!(!sha256_matches(b"abc", PAWNIO_SHA256));
    }

    #[test]
    fn is_success_exit_code_accepts_0_and_3010() {
        assert!(is_success_exit_code(0));
        assert!(is_success_exit_code(3010));
    }

    #[test]
    fn is_success_exit_code_rejects_other_codes() {
        assert!(!is_success_exit_code(1));
        assert!(!is_success_exit_code(-1));
    }
}
